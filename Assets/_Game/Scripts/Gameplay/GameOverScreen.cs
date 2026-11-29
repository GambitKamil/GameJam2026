using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Every defeat ends the same way: the picture sinks to black, GAME OVER, and the level starts again from
// its beginning. The start of each level is the only save point.
public sealed class GameOverScreen : MonoBehaviour
{
    private const float FadeSeconds = 0.8f;
    private const float TitleSeconds = 0.7f;
    private const float HoldSeconds = 1.6f;

    private static GameOverScreen instance;
    public static bool Showing => instance != null;

    private Image black;
    private Text title;
    private Text subtitle;

    // Safe to call more than once: only the first defeat counts.
    public static void Show()
    {
        if (instance != null)
            return;
        var go = new GameObject("Game Over");
        instance = go.AddComponent<GameOverScreen>();
        instance.Build();
        instance.StartCoroutine(instance.Run());
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    private void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        black = new GameObject("Black", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        black.transform.SetParent(transform, false);
        Stretch(black.rectTransform);
        black.color = new Color(0f, 0f, 0f, 0f);
        black.raycastTarget = true;   // swallow clicks while it plays

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        title = MakeText("GAME OVER", 96, new Color(0.84f, 0.82f, 0.78f, 0f), font, new Vector2(0f, 30f));
        title.fontStyle = FontStyle.Bold;
        subtitle = MakeText("Back to the start of the level", 26, new Color(0.62f, 0.62f, 0.6f, 0f), font, new Vector2(0f, -52f));
    }

    private Text MakeText(string text, int size, Color color, Font font, Vector2 offset)
    {
        var label = new GameObject(text, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        label.transform.SetParent(transform, false);
        var rect = label.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(1400f, 160f);
        rect.anchoredPosition = offset;
        label.font = font;
        label.fontSize = size;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = color;
        label.text = text;
        label.raycastTarget = false;
        return label;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private IEnumerator Run()
    {
        for (float t = 0f; t < FadeSeconds; t += Time.unscaledDeltaTime)
        {
            SetAlpha(black, Mathf.SmoothStep(0f, 1f, t / FadeSeconds));
            yield return null;
        }
        SetAlpha(black, 1f);
        for (float t = 0f; t < TitleSeconds; t += Time.unscaledDeltaTime)
        {
            float k = t / TitleSeconds;
            SetAlpha(title, k);
            SetAlpha(subtitle, Mathf.Clamp01(k * 1.4f - 0.4f));
            yield return null;
        }
        SetAlpha(title, 1f);
        SetAlpha(subtitle, 1f);
        yield return new WaitForSecondsRealtime(HoldSeconds);
        Restart();
    }

    private static void SetAlpha(Graphic graphic, float alpha)
    {
        Color c = graphic.color;
        c.a = alpha;
        graphic.color = c;
    }

    private void Restart()
    {
        Time.timeScale = 1f;
        GameManager game = GameManager.Instance;
        if (game != null && (game.State == GameState.Playing || game.State == GameState.Paused))
        {
            // The game route fades and reloads the level; this overlay goes with the old scene.
            game.RestartCurrentScene();
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
#if UNITY_EDITOR
        if (scene.buildIndex < 0)
        {
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path,
                new LoadSceneParameters(LoadSceneMode.Single));
            return;
        }
#endif
        SceneManager.LoadScene(scene.buildIndex);
    }
}
