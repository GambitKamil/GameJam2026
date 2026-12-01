using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Every defeat ends the same way: the picture sinks to black, GAME OVER, and the level starts again from
// its beginning. A level with a checkpoint (the cell after its gate) asks for Retry instead and reloads
// into its checkpoint (CellCheckpointController).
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
    private RectTransform retryButton;
    private Image retryFill;
    private Text retryLabel;
    private bool retry;
    private string subtitleText = "Back to the start of the level";

    // Safe to call more than once: only the first defeat counts.
    public static void Show() => Show(false, null);

    // retry: wait on a Retry button (a tap, a click, or R / Enter / Space) instead of restarting by itself.
    // A level with a checkpoint (the cell after its gate) passes its own subtitle.
    public static void Show(bool retry, string subtitle)
    {
        if (instance != null)
            return;
        var go = new GameObject("Game Over");
        instance = go.AddComponent<GameOverScreen>();
        instance.retry = retry;
        if (!string.IsNullOrEmpty(subtitle))
            instance.subtitleText = subtitle;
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
        subtitle = MakeText(subtitleText, 26, new Color(0.62f, 0.62f, 0.6f, 0f), font, new Vector2(0f, -52f));
        if (!retry)
            return;

        // A thumb-sized Retry bar under the title, inside the safe area on every iPhone.
        retryButton = new GameObject("Retry", typeof(RectTransform)).GetComponent<RectTransform>();
        retryButton.SetParent(transform, false);
        retryButton.anchorMin = retryButton.anchorMax = new Vector2(0.5f, 0.5f);
        retryButton.sizeDelta = new Vector2(360f, 130f);
        retryButton.anchoredPosition = new Vector2(0f, -200f);
        retryFill = new GameObject("Fill", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        retryFill.rectTransform.SetParent(retryButton, false);
        Stretch(retryFill.rectTransform);
        retryFill.color = new Color(1f, 1f, 1f, 0f);
        retryFill.raycastTarget = false;
        retryLabel = MakeText("Retry", 52, new Color(0.9f, 0.88f, 0.84f, 0f), font, Vector2.zero);
        retryLabel.rectTransform.SetParent(retryButton, false);
        retryLabel.rectTransform.anchoredPosition = Vector2.zero;
        retryLabel.rectTransform.sizeDelta = retryButton.sizeDelta;
        retryLabel.fontStyle = FontStyle.Bold;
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
        if (!retry)
        {
            yield return new WaitForSecondsRealtime(HoldSeconds);
            Restart();
            yield break;
        }

        for (float t = 0f; t < 0.4f; t += Time.unscaledDeltaTime)
        {
            SetRetryAlpha(t / 0.4f, false);
            yield return null;
        }
        // Wait for one deliberate press; a finger still down from the game does not count.
        bool pressedInside = false;
        while (true)
        {
            bool down = false, up = false;
            Vector2 at = default;
            if (Input.touchCount > 0)
            {
                Touch touch = Input.GetTouch(0);
                at = touch.position;
                down = touch.phase == TouchPhase.Began;
                up = touch.phase == TouchPhase.Ended;
            }
            else
            {
                at = Input.mousePosition;
                down = Input.GetMouseButtonDown(0);
                up = Input.GetMouseButtonUp(0);
            }
            bool over = RectTransformUtility.RectangleContainsScreenPoint(retryButton, at, null);
            if (down && over) pressedInside = true;
            SetRetryAlpha(1f, pressedInside && over);
            if ((up && pressedInside && over) || Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.Return)
                || Input.GetKeyDown(KeyCode.Space))
                break;
            if (up) pressedInside = false;
            yield return null;
        }
        Haptics.Play(Haptics.Strength.Light);
        Restart();
    }

    private void SetRetryAlpha(float alpha, bool pressed)
    {
        retryFill.color = new Color(1f, 1f, 1f, (pressed ? 0.22f : 0.08f) * alpha);
        SetAlpha(retryLabel, alpha);
        retryButton.localScale = Vector3.one * (pressed ? 0.95f : 1f);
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
