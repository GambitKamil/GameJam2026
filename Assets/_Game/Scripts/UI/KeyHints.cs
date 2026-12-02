using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

// The one look for every on-screen hint in the game: each "KEY  action" becomes its own plate, laid out in a
// centred line low on the screen (a readable tutorial strip), the key drawn as a keycap, warm text on dark glass.
// Callers keep their plain strings ("E - Eat bread    Q - Take bread to throw", "Ctrl   Push quietly     E   Let go",
// "Locked. The keys hang beyond the bars.") and call Draw from OnGUI; the text is split into rows here.
public static class KeyHints
{
    public enum Tone { Normal, Warning }

    private sealed class Row
    {
        public string hold;          // "Hold" before the caps
        public string[] keys;        // keycaps
        public string[] joins;       // "/" or "+" between caps
        public string action;        // text after the caps, or the whole line when there are no keys
    }

    private static readonly Regex Spaces = new Regex(@"\s{2,}");
    private static readonly HashSet<string> KeyWords = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase)
    {
        "E", "Q", "R", "F", "A", "D", "W", "S", "Ctrl", "Shift", "Space", "Esc", "Tab", "Enter", "LMB", "RMB",
        "Hold", "Run", "/", "+"
    };

    private static readonly Dictionary<string, List<Row>> parsed = new Dictionary<string, List<Row>>();
    private static readonly Dictionary<string, float> firstSeen = new Dictionary<string, float>();
    private static readonly Dictionary<string, float> lastSeen = new Dictionary<string, float>();
    private static readonly GUIContent content = new GUIContent();
    private static Texture2D glass, cap;
    private static GUIStyle plate, keycap, keyLabel, action, small;
    private static int frame = -1;
    private static float usedHeight;
    // Texts already stacked in this GUI pass: seeing one again means a new repaint pass has begun.
    private static readonly HashSet<string> drawnThisPass = new HashSet<string>();

    private static readonly Color Text = new Color(0.93f, 0.90f, 0.82f);
    private static readonly Color Dim = new Color(0.70f, 0.69f, 0.65f);
    private static readonly Color WarningText = new Color(1f, 0.66f, 0.48f);
    private static readonly Color Plate = new Color(0.02f, 0.025f, 0.03f, 0.88f);
    private static readonly Color CapFill = new Color(0.24f, 0.23f, 0.21f, 0.97f);

    // The game shows no captions at all (no "Swipe to throw", no "E - Open door"): the player finds every
    // interaction by trying, and the controls live in the menu's Controls page. Flip to bring the hints back.
    public static bool Enabled = false;

    public static void Draw(string text, Tone tone = Tone.Normal)
    {
        if (!Enabled || string.IsNullOrEmpty(text) || Event.current.type != EventType.Repaint) return;
        Setup();
        if (frame != Time.frameCount || drawnThisPass.Contains(text))
        {
            frame = Time.frameCount;
            usedHeight = 0f;
            drawnThisPass.Clear();
        }
        drawnThisPass.Add(text);

        float now = Time.unscaledTime;
        if (!firstSeen.TryGetValue(text, out float since) || now - lastSeen[text] > 0.25f)
            firstSeen[text] = since = now;
        lastSeen[text] = now;
        float alpha = Mathf.SmoothStep(0f, 1f, (now - since) / 0.18f);
        float rise = (1f - alpha) * 6f;

        // Large enough to read as a tutorial line, centred low on the screen where the eye already is.
        float s = Mathf.Clamp(Screen.height / 900f, 0.85f, 1.8f);
        keyLabel.fontSize = Mathf.RoundToInt(16f * s);
        action.fontSize = Mathf.RoundToInt(18f * s);
        small.fontSize = Mathf.RoundToInt(14f * s);
        capHeight = 26f * s;
        float rowHeight = 36f * s, gap = 10f * s, lineGap = 8f * s, pad = 13f * s;
        float bottom = 56f * s, maxLine = Screen.width * 0.9f;

        List<Row> rows = Rows(text);
        Color textColor = tone == Tone.Warning ? WarningText : Text;
        Color previous = GUI.color;

        // Lay the plates side by side, wrapping into more lines when they do not fit; lines stack upwards.
        var lines = new List<List<int>>();
        var widths = new List<float>();
        float lineWidth = 0f;
        for (int i = 0; i < rows.Count; i++)
        {
            float w = pad * 2f + RowWidth(rows[i], s);
            if (lines.Count == 0 || lineWidth + gap + w > maxLine)
            {
                lines.Add(new List<int>());
                widths.Add(0f);
                lineWidth = -gap;
            }
            lineWidth += gap + w;
            lines[lines.Count - 1].Add(i);
            widths[lines.Count - 1] = lineWidth;
        }
        for (int l = lines.Count - 1; l >= 0; l--)
        {
            float y = Screen.height - bottom - usedHeight - rowHeight + rise;
            usedHeight += rowHeight + lineGap;
            float x0 = (Screen.width - widths[l]) * 0.5f;
            foreach (int i in lines[l])
            {
                Row row = rows[i];
                float width = pad * 2f + RowWidth(row, s);
                var rect = new Rect(x0, y, width, rowHeight);
                x0 += width + gap;
                DrawRow(row, rect, s, pad, textColor, alpha);
            }
        }
        GUI.color = previous;
    }

    private static float capHeight = 26f;

    private static void DrawRow(Row row, Rect rect, float s, float pad, Color textColor, float alpha)
    {
        GUI.color = new Color(Plate.r, Plate.g, Plate.b, Plate.a * alpha);
        plate.Draw(rect, false, false, false, false);
        // A thin warm edge along the bottom, like a lamp catching the glass.
        GUI.color = new Color(textColor.r, textColor.g, textColor.b, 0.5f * alpha);
        GUI.DrawTexture(new Rect(rect.x + 6f * s, rect.yMax - 2f * s, rect.width - 12f * s, 2f * s), Texture2D.whiteTexture);

        float x = rect.x + pad;
        float capY = rect.y + (rect.height - capHeight) * 0.5f;
        if (row.hold != null)
            x = Label(row.hold, small, x, rect, Dim, alpha) + 5f * s;
        if (row.keys != null)
        {
            for (int k = 0; k < row.keys.Length; k++)
            {
                float w = Mathf.Max(capHeight, Width(row.keys[k], keyLabel) + 14f * s);
                var capRect = new Rect(x, capY, w, capHeight);
                GUI.color = new Color(CapFill.r, CapFill.g, CapFill.b, CapFill.a * alpha);
                keycap.Draw(capRect, false, false, false, false);
                GUI.color = new Color(textColor.r, textColor.g, textColor.b, 0.8f * alpha);
                keycap.Draw(capRect, true, false, false, false);
                GUI.color = new Color(textColor.r, textColor.g, textColor.b, alpha);
                GUI.Label(capRect, row.keys[k], keyLabel);
                x += w;
                if (k < row.joins.Length)
                    x = Label(row.joins[k], small, x + 4f * s, rect, Dim, alpha) + 4f * s;
            }
            x += 10f * s;
        }
        Label(row.action, action, x, rect, textColor, alpha);
    }

    private static float Label(string text, GUIStyle style, float x, Rect row, Color color, float alpha)
    {
        if (string.IsNullOrEmpty(text)) return x;
        float w = Width(text, style);
        GUI.color = new Color(color.r, color.g, color.b, alpha);
        GUI.Label(new Rect(x, row.y, w + 2f, row.height), text, style);
        return x + w;
    }

    private static float Width(string text, GUIStyle style)
    {
        content.text = text;
        return style.CalcSize(content).x;
    }

    private static float RowWidth(Row row, float s)
    {
        float w = 0f;
        if (row.hold != null) w += Width(row.hold, small) + 5f * s;
        if (row.keys != null)
        {
            for (int k = 0; k < row.keys.Length; k++)
            {
                w += Mathf.Max(capHeight, Width(row.keys[k], keyLabel) + 14f * s);
                if (k < row.joins.Length) w += Width(row.joins[k], small) + 8f * s;
            }
            w += 10f * s;
        }
        return w + Width(row.action ?? string.Empty, action);
    }

    // ---------------------------------------------------------------- parsing

    private static List<Row> Rows(string text)
    {
        if (parsed.TryGetValue(text, out List<Row> rows)) return rows;
        rows = new List<Row>();
        var tokens = new List<string>();
        foreach (string line in text.Split('\n'))
            foreach (string t in Spaces.Split(line.Trim()))
                if (t.Length > 0 && t != "/") tokens.Add(t.Trim());

        for (int i = 0; i < tokens.Count; i++)
        {
            string t = tokens[i];
            int dash = t.IndexOf(" - ", System.StringComparison.Ordinal);
            if (dash > 0 && IsKeys(t.Substring(0, dash)))
                rows.Add(Pair(t.Substring(0, dash), t.Substring(dash + 3)));
            else if (IsKeys(t) && i + 1 < tokens.Count && !IsKeys(tokens[i + 1]))
                rows.Add(Pair(t, tokens[++i]));
            else if (rows.Count > 0 && Regex.IsMatch(t, @"^\d+\s*%$"))
                rows[rows.Count - 1].action += "   " + t;
            else
                rows.Add(new Row { action = t });
        }
        if (parsed.Count > 200) parsed.Clear();
        parsed[text] = rows;
        return rows;
    }

    private static bool IsKeys(string text)
    {
        if (text.Length == 0 || text.Length > 18) return false;
        foreach (string word in text.Split(' '))
            if (word.Length > 0 && !KeyWords.Contains(word)) return false;
        return true;
    }

    private static Row Pair(string keys, string act)
    {
        var row = new Row { action = act.Trim() };
        var caps = new List<string>();
        var joins = new List<string>();
        foreach (string word in keys.Split(' '))
        {
            if (word.Length == 0) continue;
            if (word.Equals("Hold", System.StringComparison.OrdinalIgnoreCase)) { row.hold = "Hold"; continue; }
            if (word == "/" || word == "+") { joins.Add(word); continue; }
            caps.Add(word.Length > 1 && word.ToUpperInvariant() == word ? Title(word) : word);
        }
        row.keys = caps.ToArray();
        // Keep one joiner between each pair of caps.
        while (joins.Count < caps.Count - 1) joins.Add("+");
        row.joins = joins.GetRange(0, Mathf.Max(0, caps.Count - 1)).ToArray();
        return row;
    }

    private static string Title(string word) =>
        word == "LMB" || word == "RMB" ? word : char.ToUpperInvariant(word[0]) + word.Substring(1).ToLowerInvariant();

    // ---------------------------------------------------------------- look

    private static void Setup()
    {
        if (plate != null) return;
        glass = Rounded(16, 5f, filled: true);
        cap = Rounded(16, 4f, filled: false);
        plate = new GUIStyle { normal = { background = glass }, border = new RectOffset(6, 6, 6, 6) };
        // Keycap: the filled shape on its normal state, the outline on its hover state.
        keycap = new GUIStyle
        {
            normal = { background = Rounded(16, 4f, filled: true) },
            hover = { background = cap },
            border = new RectOffset(5, 5, 5, 5)
        };
        keyLabel = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, padding = new RectOffset() };
        keyLabel.normal.textColor = Color.white;
        action = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, padding = new RectOffset(), wordWrap = false };
        action.normal.textColor = Color.white;
        small = new GUIStyle(action);
    }

    // A white rounded rectangle (filled, or a 1 px outline) for 9-slice drawing; tinted with GUI.color.
    private static Texture2D Rounded(int size, float radius, bool filled)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
            float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
            float inside = Mathf.Clamp01(radius - d + 0.5f);
            float a = filled ? inside : inside * Mathf.Clamp01(d - (radius - 1.5f) + 0.5f);
            if (!filled && (x == 0 || y == 0 || x == size - 1 || y == size - 1)) a = Mathf.Max(a, inside);
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }
}
