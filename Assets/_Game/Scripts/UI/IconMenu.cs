using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// The landscape menu kit shared by the main menu and the pause menu: a row of round icon buttons along the
// top left, the big ESCAPE title over the corridor backdrop, and the Controls page (touch gestures on a
// phone, keys on a computer). Everything is built in code, sizes are in the canvas' reference units.
public static class IconMenu
{
    public enum Icon { Play, Controls, Settings, Exit, Back }

    public static readonly Color Lettering = MenuStyle.Lettering;
    public static readonly Color Warm = new Color(1f, 0.80f, 0.48f);   // hover / selected, the amber of the art bible
    private static readonly Color Plate = new Color(0.07f, 0.065f, 0.06f, 0.78f);

    private static readonly Dictionary<Icon, Sprite> icons = new Dictionary<Icon, Sprite>();
    private static Sprite disc, ring, trail;
    private static Font font;

    public static Font Font => font != null ? font : font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

    // A full-screen rect that follows Screen.safeArea (the notch and the home bar on an iPhone in landscape).
    public static RectTransform SafeArea(RectTransform parent)
    {
        var rect = Rect("Safe Area", parent);
        Stretch(rect);
        rect.gameObject.AddComponent<SafeAreaFit>();
        return rect;
    }

    // The row of round buttons along the top left. Returns the row; add buttons with Add.
    public static RectTransform TopRow(RectTransform safeArea, float unit)
    {
        var row = Rect("Icon Row", safeArea);
        row.anchorMin = row.anchorMax = row.pivot = new Vector2(0f, 1f);
        row.anchoredPosition = new Vector2(48f * unit, -40f * unit);
        row.sizeDelta = new Vector2(900f * unit, 150f * unit);
        var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 46f * unit;
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlWidth = layout.childControlHeight = false;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        return row;
    }

    public static Button Add(RectTransform row, Icon icon, string caption, float unit, UnityAction onClick = null)
    {
        float size = 118f * unit;
        var holder = Rect(caption, row);
        holder.sizeDelta = new Vector2(size + 40f * unit, size + 44f * unit);

        var face = Rect("Face", holder);
        face.anchorMin = face.anchorMax = new Vector2(0.5f, 1f);
        face.pivot = new Vector2(0.5f, 1f);
        face.sizeDelta = new Vector2(size, size);
        var plate = face.gameObject.AddComponent<Image>();
        plate.sprite = Disc();
        plate.color = Plate;
        var edge = Child(face, "Ring", Ring(), size, Lettering);
        var glyph = Child(face, "Icon", IconSprite(icon), size * 0.6f, Lettering);

        var label = Rect("Caption", holder).gameObject.AddComponent<Text>();
        label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        label.rectTransform.pivot = new Vector2(0.5f, 0f);
        label.rectTransform.sizeDelta = new Vector2(220f * unit, 36f * unit);
        label.font = Font;
        label.fontSize = Mathf.RoundToInt(24f * unit);
        label.alignment = TextAnchor.LowerCenter;
        label.text = caption.ToUpperInvariant();
        label.color = Lettering;
        label.raycastTarget = false;

        var button = holder.gameObject.AddComponent<Button>();
        button.targetGraphic = plate;
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.Horizontal };
        if (onClick != null) button.onClick.AddListener(onClick);
        var hover = holder.gameObject.AddComponent<IconButtonHover>();
        hover.Bind(face, new Graphic[] { edge, glyph, label });
        return button;
    }

    // ESCAPE, big and raised, a little above the middle of the screen.
    public static Text Title(RectTransform parent, float unit, string text = "Escape")
    {
        var label = Rect("Escape Title", parent).gameObject.AddComponent<Text>();
        label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        label.rectTransform.anchoredPosition = new Vector2(0f, 30f * unit);
        label.rectTransform.sizeDelta = new Vector2(1600f * unit, 260f * unit);
        label.font = Font;
        label.fontSize = Mathf.RoundToInt(190f * unit);
        label.alignment = TextAnchor.MiddleCenter;
        label.text = text.ToUpperInvariant();
        label.raycastTarget = false;
        // Each legacy Shadow doubles the text mesh: past ~6 layers a big title exceeds 65k vertices and vanishes.
        MenuStyle.Emboss(label, 5);
        return label;
    }

    // The Controls page: one row of cards. On a phone each card draws its gesture (a fingertip with a trail);
    // on a computer it shows the keys.
    public static RectTransform ControlsPage(RectTransform parent, float unit, bool phone)
    {
        var page = Rect("Controls Page", parent);
        page.anchorMin = page.anchorMax = new Vector2(0.5f, 0.5f);
        page.anchoredPosition = new Vector2(0f, -30f * unit);
        page.sizeDelta = new Vector2(1700f * unit, 520f * unit);
        var layout = page.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.spacing = 30f * unit;
        layout.childControlWidth = layout.childControlHeight = false;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;

        if (phone)
        {
            Card(page, unit, "Hold left or right\nto walk", c => { Finger(c, unit, new Vector2(-70, 40), new Vector2(1, 0)); Finger(c, unit, new Vector2(70, -40), new Vector2(-1, 0)); });
            Card(page, unit, "Swipe up\nto jump", c => Finger(c, unit, new Vector2(20, 50), new Vector2(-0.45f, -1f)));
            Card(page, unit, "Swipe down\nto crouch", c => Finger(c, unit, new Vector2(-20, -50), new Vector2(0.45f, 1f)));
            Card(page, unit, "Tap a thing\nto use it", c => Finger(c, unit, Vector2.zero, Vector2.zero));
            Card(page, unit, "Touch the top\nfor pause", c => { Finger(c, unit, new Vector2(0, 70), Vector2.zero); Bar(c, unit, new Vector2(0, 112), 220f); });
        }
        else
        {
            Card(page, unit, "Walk", c => Keys(c, unit, "A", "D"));
            Card(page, unit, "Run", c => Keys(c, unit, "Shift"));
            Card(page, unit, "Jump", c => Keys(c, unit, "Space"));
            Card(page, unit, "Crouch", c => Keys(c, unit, "Ctrl"));
            Card(page, unit, "Use", c => Keys(c, unit, "E"));
            Card(page, unit, "Pause", c => Keys(c, unit, "Esc"));
        }
        return page;
    }

    private static void Card(RectTransform page, float unit, string caption, System.Action<RectTransform> draw)
    {
        var card = Rect(caption, page);
        card.sizeDelta = new Vector2(270f * unit, 440f * unit);
        var art = Rect("Art", card);
        art.anchorMin = art.anchorMax = new Vector2(0.5f, 1f);
        art.pivot = new Vector2(0.5f, 1f);
        art.sizeDelta = new Vector2(270f * unit, 270f * unit);
        draw(art);
        var label = Rect("Caption", card).gameObject.AddComponent<Text>();
        label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        label.rectTransform.pivot = new Vector2(0.5f, 0f);
        label.rectTransform.sizeDelta = new Vector2(270f * unit, 150f * unit);
        label.font = Font;
        label.fontSize = Mathf.RoundToInt(28f * unit);
        label.alignment = TextAnchor.UpperCenter;
        label.text = caption.ToUpperInvariant();
        label.color = Lettering;
        label.raycastTarget = false;
    }

    // A fingertip with a fading trail behind it (dir = where it came from, zero = a tap with a ring).
    private static void Finger(RectTransform art, float unit, Vector2 at, Vector2 from)
    {
        float d = 62f * unit;
        if (from != Vector2.zero)
        {
            var t = Child(art, "Trail", Trail(), 1f, new Color(Warm.r, Warm.g, Warm.b, 0.55f));
            t.rectTransform.sizeDelta = new Vector2(140f * unit, d * 0.72f);
            t.rectTransform.pivot = new Vector2(0f, 0.5f);
            t.rectTransform.anchoredPosition = at * unit;
            t.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(from.y, from.x) * Mathf.Rad2Deg);
        }
        else
        {
            var r = Child(art, "Tap Ring", Ring(), d * 1.7f, new Color(Warm.r, Warm.g, Warm.b, 0.45f));
            r.rectTransform.anchoredPosition = at * unit;
        }
        var halo = Child(art, "Halo", Disc(), d * 1.25f, new Color(Warm.r, Warm.g, Warm.b, 0.18f));
        halo.rectTransform.anchoredPosition = at * unit;
        var tip = Child(art, "Fingertip", Disc(), d, Warm);
        tip.rectTransform.anchoredPosition = at * unit;
    }

    private static void Bar(RectTransform art, float unit, Vector2 at, float width)
    {
        var bar = Child(art, "Top Edge", null, 1f, new Color(Lettering.r, Lettering.g, Lettering.b, 0.5f));
        bar.rectTransform.sizeDelta = new Vector2(width * unit, 6f * unit);
        bar.rectTransform.anchoredPosition = at * unit;
    }

    private static void Keys(RectTransform art, float unit, params string[] keys)
    {
        float gap = 14f * unit, total = 0f;
        var widths = new float[keys.Length];
        for (int i = 0; i < keys.Length; i++)
        {
            widths[i] = (keys[i].Length > 1 ? 70f + keys[i].Length * 20f : 96f) * unit;
            total += widths[i] + (i > 0 ? gap : 0f);
        }
        float x = -total * 0.5f;
        for (int i = 0; i < keys.Length; i++)
        {
            var cap = Child(art, keys[i], null, 1f, Plate);
            cap.rectTransform.sizeDelta = new Vector2(widths[i], 96f * unit);
            cap.rectTransform.anchoredPosition = new Vector2(x + widths[i] * 0.5f, 0f);
            var outline = cap.gameObject.AddComponent<Outline>();
            outline.effectColor = Warm;
            outline.effectDistance = new Vector2(2f * unit, -2f * unit);
            var label = Rect("Key", cap.rectTransform).gameObject.AddComponent<Text>();
            Stretch(label.rectTransform);
            label.font = Font;
            label.fontSize = Mathf.RoundToInt(34f * unit);
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.text = keys[i];
            label.color = Warm;
            label.raycastTarget = false;
            x += widths[i] + gap;
        }
    }

    // ---------------------------------------------------------------- sprites (drawn once, in code)

    // Outline icons drawn at high resolution (Resources/MenuIcons, white, tinted here); the Controls pad is the
    // team's own icon. The code-drawn glyphs below are only a fallback.
    private static Sprite IconSprite(Icon icon)
    {
        if (icons.TryGetValue(icon, out Sprite s)) return s;
        s = Resources.Load<Sprite>("MenuIcons/" + icon);
        if (s != null)
        {
            icons[icon] = s;
            return s;
        }
        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Vector2 p = new Vector2((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f);
                float a = Mathf.Clamp01(Shape(icon, p) * n * 0.5f + 0.5f);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply();
        s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        icons[icon] = s;
        return s;
    }

    // Signed "inside" distance of each glyph (positive inside), p in -1..1.
    private static float Shape(Icon icon, Vector2 p)
    {
        switch (icon)
        {
            case Icon.Play:
            {
                Vector2 q = p - new Vector2(0.12f, 0f);
                return Mathf.Min(Mathf.Min(q.x + 0.62f, -(0.5f * q.x + 0.866f * q.y) + 0.36f), -(0.5f * q.x - 0.866f * q.y) + 0.36f);
            }
            case Icon.Controls:
            {
                // A cross pad with a notch at each arm end.
                float arm = Mathf.Max(Mathf.Min(0.28f - Mathf.Abs(p.x), 0.9f - Mathf.Abs(p.y)), Mathf.Min(0.28f - Mathf.Abs(p.y), 0.9f - Mathf.Abs(p.x)));
                float hole = 0.13f - p.magnitude;
                return Mathf.Min(arm, -hole);
            }
            case Icon.Settings:
            {
                // Three slider lines with knobs at different places.
                float best = -1f;
                float[] ys = { 0.55f, 0f, -0.55f };
                float[] ks = { -0.35f, 0.4f, -0.05f };
                for (int i = 0; i < 3; i++)
                {
                    float line = Mathf.Min(0.07f - Mathf.Abs(p.y - ys[i]), 0.85f - Mathf.Abs(p.x));
                    float knob = 0.2f - Vector2.Distance(p, new Vector2(ks[i], ys[i]));
                    best = Mathf.Max(best, Mathf.Max(line, knob));
                }
                return best;
            }
            case Icon.Exit:
            {
                // An open frame on the left and an arrow leaving it to the right.
                float left = Mathf.Min(0.1f - Mathf.Abs(p.x + 0.65f), 0.8f - Mathf.Abs(p.y));
                float top = Mathf.Min(0.1f - Mathf.Abs(p.y - 0.7f), 0.3f - Mathf.Abs(p.x + 0.45f));
                float bottom = Mathf.Min(0.1f - Mathf.Abs(p.y + 0.7f), 0.3f - Mathf.Abs(p.x + 0.45f));
                float shaft = Mathf.Min(0.09f - Mathf.Abs(p.y), 0.4f - Mathf.Abs(p.x - 0.05f));
                float head = Mathf.Min(p.x - 0.35f, 0.36f * (0.85f - p.x) / 0.5f - Mathf.Abs(p.y));
                return Mathf.Max(Mathf.Max(left, Mathf.Max(top, bottom)), Mathf.Max(shaft, head));
            }
            default:
            {
                // Back: an arrow pointing left.
                float shaft = Mathf.Min(0.1f - Mathf.Abs(p.y), 0.45f - Mathf.Abs(p.x - 0.25f));
                float head = Mathf.Min(-0.15f - p.x, 0.42f * (p.x + 0.7f) / 0.55f - Mathf.Abs(p.y));
                return Mathf.Max(shaft, head);
            }
        }
    }

    private static Sprite Disc() => disc != null ? disc : disc = Resources.Load<Sprite>("MenuIcons/Disc") ?? Round(false);
    private static Sprite Ring() => ring != null ? ring : ring = Resources.Load<Sprite>("MenuIcons/Ring") ?? Round(true);

    private static Sprite Round(bool hollow)
    {
        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        float r = n * 0.5f - 1f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f));
                float a = Mathf.Clamp01(r - d + 0.5f);
                if (hollow) a *= Mathf.Clamp01(d - (r - 5f) + 0.5f);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
    }

    // Soft bar, opaque at the left end (the fingertip) fading to the right (where it came from).
    private static Sprite Trail()
    {
        if (trail != null) return trail;
        const int w = 128, h = 32;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float v = Mathf.Abs((y + 0.5f) / h * 2f - 1f);
                float a = (1f - x / (w - 1f)) * Mathf.Clamp01((1f - v) * 3f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();
        return trail = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0f, 0.5f));
    }

    // ---------------------------------------------------------------- helpers

    public static RectTransform Rect(string name, RectTransform parent)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    public static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static Image Child(RectTransform parent, string name, Sprite sprite, float size, Color color)
    {
        var image = Rect(name, parent).gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.rectTransform.sizeDelta = new Vector2(size, size);
        image.color = color;
        image.raycastTarget = false;
        return image;
    }
}

// Grows the round face and warms its ring, glyph and caption while pointed at or selected.
public sealed class IconButtonHover : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler,
    UnityEngine.EventSystems.IPointerExitHandler, UnityEngine.EventSystems.ISelectHandler, UnityEngine.EventSystems.IDeselectHandler
{
    private RectTransform face;
    private Graphic[] tinted;
    private bool pointer, selected;
    private float amount;

    // Lit: kept warm while its page is open (Controls, Settings).
    public bool Lit { get; set; }

    public void Bind(RectTransform faceRect, Graphic[] graphics)
    {
        face = faceRect;
        tinted = graphics;
    }

    public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e) => pointer = true;
    public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e) => pointer = false;
    public void OnSelect(UnityEngine.EventSystems.BaseEventData e) => selected = true;
    public void OnDeselect(UnityEngine.EventSystems.BaseEventData e) => selected = false;

    private void OnDisable()
    {
        pointer = selected = false;
        amount = 0f;
        if (face != null) face.localScale = Vector3.one;
    }

    private void Update()
    {
        bool on = pointer || selected || Lit;
        amount = Mathf.MoveTowards(amount, on ? 1f : 0f, Time.unscaledDeltaTime * 7f);
        float k = amount * amount * (3f - 2f * amount);
        if (face != null) face.localScale = Vector3.one * Mathf.Lerp(1f, 1.12f, k);
        if (tinted == null) return;
        foreach (Graphic g in tinted)
            if (g != null) g.color = Color.Lerp(IconMenu.Lettering, IconMenu.Warm, k);
    }
}

// Keeps a rect inside Screen.safeArea (the notch and home bar on an iPhone).
public sealed class SafeAreaFit : MonoBehaviour
{
    private Rect applied;

    private void Update()
    {
        Rect area = Screen.safeArea;
        if (area == applied || Screen.width <= 0 || Screen.height <= 0) return;
        applied = area;
        var rect = (RectTransform)transform;
        rect.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
        rect.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
