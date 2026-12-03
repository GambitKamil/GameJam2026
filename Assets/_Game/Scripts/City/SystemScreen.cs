using UnityEngine;
using UnityEngine.UI;

// A screen of the System (the old TV in the flat, the giant screen over the square): a world-space panel
// with scan lines and signal noise, showing propaganda, the wanted notice for prisoner 048, or the red alert.
// Its glow lights the room/square through one light and a reflection card on the wet ground below.
// All lettering is the game world's own (fictional slogans).
public sealed class SystemScreen : MonoBehaviour
{
    public enum Mode { Off, Propaganda, Wanted, Alert }

    [SerializeField] private Vector2 size = new Vector2(0.6f, 0.45f);
    [SerializeField, Min(50f)] private float pixelsPerMetre = 600f;
    [SerializeField] private Mode mode = Mode.Propaganda;
    [SerializeField] private Light glow;
    [SerializeField] private Renderer reflection;
    [SerializeField] private float glowIntensity = 1.2f;
    [SerializeField, Range(0f, 1f)] private float noise = 0.25f;
    [SerializeField] private string[] slogans = { "CONTROL IS SAFETY", "FREEDOM IS A THREAT", "ALL CITIZENS MUST OBEY", "THE SYSTEM SEES YOU" };

    public Mode Current => mode;
    public float Flicker { get; set; }

    private RawImage background, grain, silhouette;
    private Text title, line, footer;
    private CanvasGroup group;
    private float clock;
    private int slogan;
    private Color baseGlow = Color.white;
    private MaterialPropertyBlock block;
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private Color reflectionBase = Color.white;

    private void Awake()
    {
        Build();
        if (glow != null) baseGlow = glow.color;
        block = new MaterialPropertyBlock();
        if (reflection != null && reflection.sharedMaterial != null) reflectionBase = reflection.sharedMaterial.GetColor(ColorId);
        SetMode(mode);
    }

    public void SetMode(Mode m)
    {
        mode = m;
        clock = 0f;
        group.alpha = m == Mode.Off ? 0f : 1f;
        silhouette.enabled = m == Mode.Wanted;
        switch (m)
        {
            case Mode.Wanted:
                background.color = new Color(0.12f, 0.16f, 0.2f);
                title.text = "ESCAPED PRISONER";
                line.text = "048";
                footer.text = "REPORT ANY SIGHTING";
                title.color = footer.color = new Color(0.85f, 0.9f, 0.95f);
                line.color = new Color(1f, 0.42f, 0.2f);
                break;
            case Mode.Alert:
                background.color = new Color(0.55f, 0.03f, 0.02f);
                title.text = "SYSTEM ALERT";
                line.text = "!";
                footer.text = "ESCAPED PRISONER  048";
                title.color = footer.color = Color.white;
                line.color = Color.white;
                break;
            default:
                background.color = new Color(0.1f, 0.14f, 0.17f);
                title.text = slogans.Length > 0 ? slogans[0] : "";
                line.text = "";
                footer.text = "THE SYSTEM PROTECTS";
                title.color = new Color(0.82f, 0.9f, 0.95f);
                footer.color = new Color(0.55f, 0.65f, 0.7f);
                break;
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        clock += dt;
        grain.uvRect = new Rect(Random.value, Random.value, grain.uvRect.width, grain.uvRect.height);
        float flicker = 1f - Flicker * (Random.value < 0.5f ? Random.value : 0f);
        float roll = 1f - noise * 0.3f * Mathf.Max(0f, Mathf.Sin(clock * 0.7f) - 0.85f) * 6f;
        float level = mode == Mode.Off ? 0f : flicker * roll;
        if (mode == Mode.Propaganda && slogans.Length > 0 && clock > 4.5f)
        {
            clock = 0f;
            slogan = (slogan + 1) % slogans.Length;
            title.text = slogans[slogan];
        }
        if (mode == Mode.Alert)
            level *= Mathf.Repeat(Time.time * 1.6f, 1f) < 0.55f ? 1f : 0.35f;
        if (mode == Mode.Wanted)
            line.enabled = Mathf.Repeat(Time.time * 0.8f, 1f) < 0.75f;
        group.alpha = Mathf.MoveTowards(group.alpha, Mathf.Clamp01(level), dt * 12f);
        Color tint = mode == Mode.Alert ? new Color(1f, 0.15f, 0.08f) : mode == Mode.Wanted ? new Color(0.6f, 0.75f, 0.95f) : baseGlow;
        if (glow != null)
        {
            glow.color = tint;
            glow.intensity = glowIntensity * group.alpha;
            glow.enabled = group.alpha > 0.02f;
        }
        if (reflection != null)
        {
            block.SetColor(ColorId, new Color(tint.r * reflectionBase.r, tint.g * reflectionBase.g, tint.b * reflectionBase.b, 1f) * group.alpha * 1.4f);
            reflection.SetPropertyBlock(block);
        }
    }

    private void Build()
    {
        var canvasGo = new GameObject("Screen canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        var rt = canvasGo.GetComponent<RectTransform>();
        rt.sizeDelta = size * pixelsPerMetre;
        rt.localScale = Vector3.one / pixelsPerMetre;
        rt.localPosition = Vector3.zero;
        group = canvasGo.GetComponent<CanvasGroup>();
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        Vector2 px = size * pixelsPerMetre;

        background = Raw("Background", rt, Texture2D.whiteTexture, Vector2.zero, px);
        silhouette = Raw("Silhouette", rt, SilhouetteTexture(), new Vector2(-px.x * 0.26f, -px.y * 0.02f), new Vector2(px.y * 0.55f, px.y * 0.62f));
        silhouette.color = new Color(0.05f, 0.06f, 0.07f);
        title = Label("Title", rt, font, Mathf.RoundToInt(px.y * 0.13f), new Vector2(0f, px.y * 0.34f), px.x * 0.94f);
        line = Label("Line", rt, font, Mathf.RoundToInt(px.y * 0.34f), new Vector2(px.x * 0.16f, -px.y * 0.02f), px.x * 0.6f);
        footer = Label("Footer", rt, font, Mathf.RoundToInt(px.y * 0.08f), new Vector2(0f, -px.y * 0.38f), px.x * 0.94f);
        grain = Raw("Grain", rt, NoiseTexture(), Vector2.zero, px);
        grain.color = new Color(1f, 1f, 1f, noise * 0.5f);
        grain.uvRect = new Rect(0f, 0f, px.x / 128f * 0.5f, px.y / 128f * 0.5f);
        var lines = Raw("Scan lines", rt, ScanTexture(), Vector2.zero, px);
        lines.uvRect = new Rect(0f, 0f, 1f, px.y / 6f);
        lines.color = new Color(0f, 0f, 0f, 0.35f);
    }

    private static RawImage Raw(string name, RectTransform parent, Texture tex, Vector2 at, Vector2 sizePx)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(parent, false);
        var r = go.GetComponent<RectTransform>();
        r.sizeDelta = sizePx;
        r.anchoredPosition = at;
        var img = go.GetComponent<RawImage>();
        img.texture = tex;
        img.raycastTarget = false;
        return img;
    }

    private static Text Label(string name, RectTransform parent, Font font, int sizePx, Vector2 at, float width)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var r = go.GetComponent<RectTransform>();
        r.sizeDelta = new Vector2(width, sizePx * 1.4f);
        r.anchoredPosition = at;
        var t = go.GetComponent<Text>();
        t.font = font;
        t.fontSize = Mathf.Max(8, sizePx);
        t.fontStyle = FontStyle.Bold;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    private static Texture2D noiseTex, scanTex, silhouetteTex;

    private static Texture2D NoiseTexture()
    {
        if (noiseTex != null) return noiseTex;
        noiseTex = new Texture2D(128, 128, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
        var px = new Color[128 * 128];
        for (int i = 0; i < px.Length; i++) { float v = Random.value; px[i] = new Color(v, v, v, Random.value); }
        noiseTex.SetPixels(px);
        noiseTex.Apply();
        return noiseTex;
    }

    private static Texture2D ScanTexture()
    {
        if (scanTex != null) return scanTex;
        scanTex = new Texture2D(1, 4, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
        scanTex.SetPixels(new[] { Color.white, Color.clear, Color.clear, Color.white });
        scanTex.Apply();
        return scanTex;
    }

    // Head and shoulders of the shaved prisoner, as a police-photo silhouette.
    private static Texture2D SilhouetteTexture()
    {
        if (silhouetteTex != null) return silhouetteTex;
        const int w = 64, h = 72;
        silhouetteTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w - 0.5f, v = (y + 0.5f) / h;
                bool head = (u * u) / (0.17f * 0.17f) + ((v - 0.66f) * (v - 0.66f)) / (0.21f * 0.21f) < 1f;
                bool neck = Mathf.Abs(u) < 0.08f && v > 0.36f && v < 0.5f;
                float shoulder = 0.42f - (0.36f - Mathf.Min(v, 0.36f)) * 0f;
                bool body = v < 0.4f && Mathf.Abs(u) < 0.48f * Mathf.Sqrt(Mathf.Clamp01((0.42f - v) / 0.18f + 0.15f)) && v < shoulder;
                px[y * w + x] = head || neck || body ? Color.white : Color.clear;
            }
        silhouetteTex.SetPixels(px);
        silhouetteTex.Apply();
        return silhouetteTex;
    }
}
