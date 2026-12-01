using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// A plain black screen with no text: the picture sinks to black, the level puts the hero back at the
// last save while nothing is visible, then the picture comes back.
public sealed class ScreenBlackout : MonoBehaviour
{
    private Image black;

    public static bool Running { get; private set; }

    public static void Play(float fadeOut, float hold, float fadeIn, Action atBlack)
    {
        if (Running)
            return;
        var go = new GameObject("Blackout");
        var blackout = go.AddComponent<ScreenBlackout>();
        blackout.Build();
        blackout.StartCoroutine(blackout.Run(fadeOut, hold, fadeIn, atBlack));
    }

    private void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;
        black = new GameObject("Black", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        black.transform.SetParent(transform, false);
        RectTransform rect = black.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        black.color = new Color(0f, 0f, 0f, 0f);
        black.raycastTarget = true;
    }

    private IEnumerator Run(float fadeOut, float hold, float fadeIn, Action atBlack)
    {
        Running = true;
        for (float t = 0f; t < fadeOut; t += Time.unscaledDeltaTime)
        {
            SetAlpha(Mathf.SmoothStep(0f, 1f, t / fadeOut));
            yield return null;
        }
        SetAlpha(1f);
        atBlack?.Invoke();
        yield return new WaitForSecondsRealtime(hold);
        for (float t = 0f; t < fadeIn; t += Time.unscaledDeltaTime)
        {
            SetAlpha(1f - Mathf.SmoothStep(0f, 1f, t / fadeIn));
            yield return null;
        }
        Destroy(gameObject);
    }

    private void SetAlpha(float a) => black.color = new Color(0f, 0f, 0f, a);

    private void OnDestroy() => Running = false;
}
