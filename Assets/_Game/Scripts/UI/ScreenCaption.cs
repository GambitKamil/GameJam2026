using UnityEngine;
using UnityEngine.UI;

// One quiet line of text low in the frame ("The door is locked"), fading in and out. Minimal on purpose:
// no plate, no icons, inside the safe area on a phone. Lives in the current scene only.
public sealed class ScreenCaption : MonoBehaviour
{
    private const float FadeIn = 0.35f;
    private const float FadeOut = 0.8f;

    private static ScreenCaption instance;

    private Text label;
    private RectTransform safe;
    private Rect appliedSafeArea;
    private float shownAt = -100f;
    private float hold;

    public static void Show(string message, float seconds = 2.6f)
    {
        if (!KeyHints.Enabled)
            return;   // no captions over the game
        if (instance == null)
        {
            var go = new GameObject("Screen Caption");
            instance = go.AddComponent<ScreenCaption>();
            instance.Build();
        }
        instance.label.text = message;
        instance.shownAt = Time.unscaledTime;
        instance.hold = Mathf.Max(0.5f, seconds);
    }

    public static void Hide()
    {
        if (instance != null)
            instance.hold = Mathf.Min(instance.hold, Time.unscaledTime - instance.shownAt - FadeIn);
    }

    private void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 450;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 1f;

        safe = new GameObject("Safe Area", typeof(RectTransform)).GetComponent<RectTransform>();
        safe.SetParent(transform, false);
        safe.anchorMin = Vector2.zero;
        safe.anchorMax = Vector2.one;
        safe.offsetMin = safe.offsetMax = Vector2.zero;

        label = new GameObject("Caption", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        label.rectTransform.SetParent(safe, false);
        label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        label.rectTransform.sizeDelta = new Vector2(1400f, 80f);
        label.rectTransform.anchoredPosition = new Vector2(0f, 150f);
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 36;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = Color.clear;
        label.raycastTarget = false;
        var shadow = label.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.6f);
        shadow.effectDistance = new Vector2(2f, -2f);
    }

    private void Update()
    {
        Rect area = Screen.safeArea;
        if (area != appliedSafeArea && Screen.width > 0 && Screen.height > 0)
        {
            appliedSafeArea = area;
            safe.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
            safe.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
        }
        float t = Time.unscaledTime - shownAt;
        float a = Mathf.Clamp01(t / FadeIn) * Mathf.Clamp01((FadeIn + hold + FadeOut - t) / FadeOut);
        label.color = new Color(0.9f, 0.89f, 0.86f, 0.82f * a);
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }
}
