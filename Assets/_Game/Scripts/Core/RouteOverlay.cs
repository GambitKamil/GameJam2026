using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.Video;

[RequireComponent(typeof(GameManager))]
public sealed partial class RouteOverlay : MonoBehaviour
{
    [SerializeField]
    private bool showTemporaryInterface = true;

    [SerializeField] private VideoClip menuBackgroundClip;
    [SerializeField] private Texture2D menuBackgroundPoster;

    private GameManager game;
    private Canvas canvas;
    private Font previewFont;
    private RectTransform menuBackdrop;
    private RectTransform menu;
    private MenuMedia menuMedia;
    private RectTransform intro;
    private RectTransform finish;
    private Button start;
    private Button introBack;
    private UnityEngine.UI.Button skip;
    private UnityEngine.UI.Text introStatus;
    private UnityEngine.UI.Image fade;

    private void Start()
    {
        game = GetComponent<GameManager>();
        if (GameManager.Instance != game)
        {
            return;
        }

        GameObject canvasObject = new GameObject("Route Canvas", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler),
            typeof(UnityEngine.UI.GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        var scaler = canvasObject.GetComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        if (showTemporaryInterface)
        {
            BuildTemporaryInterface((RectTransform)canvas.transform);
            game.StateChanged += UpdatePanels;
            game.ProgressChanged += UpdateLevelHud;
            game.LevelCompleted += ShowLevelCompletion;
            game.SceneReady += HideBackdropOnLoad;
            UpdatePanels(game.State);
        }

        fade = CreateFill("Transition Fade", (RectTransform)canvas.transform, Color.black);
        game.FadeChanged += UpdateFade;
        UpdateFade(game.FadeOpacity);
    }

    private void OnDestroy()
    {
        if (game == null)
        {
            return;
        }

        game.StateChanged -= UpdatePanels;
        game.ProgressChanged -= UpdateLevelHud;
        game.LevelCompleted -= ShowLevelCompletion;
        game.SceneReady -= HideBackdropOnLoad;
        game.FadeChanged -= UpdateFade;
    }

    private void BuildTemporaryInterface(RectTransform root)
    {
        // This small preview is replaced by the design team's TMP interface.
        previewFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        menuBackdrop = CreateFill("Menu Backdrop", root, Color.black).rectTransform;
        BuildMenuBackdrop();

        menu = CreateFill("Menu", root, Color.clear).rectTransform;
        Emboss(CreateLabel(menu, "Escape of Kandıra", 66, 112, 900, 96), 5);
        start = CreateButton(menu, "Start Game", 0);
        menuMedia.BindButton(start, game.StartGame);

        intro = CreateFill("Intro", root, Color.clear).rectTransform;
        CreateLabel(intro, "Intro", 54, 105, 660, 76);
        introStatus = CreateLabel(intro, "", 24, 38, 680, 48);
        skip = CreateButton(intro, "Skip Intro", -38);
        menuMedia.BindButton(skip, game.SkipIntro);
        introBack = CreateButton(intro, "Back to Menu", -112);
        menuMedia.BindButton(introBack, game.ReturnToMenu);

        BuildLevelInterface(root);
    }

    private void BuildMenuBackdrop()
    {
        var clip = menuBackgroundClip;
        float aspect = clip != null && clip.height > 0 ? (float)clip.width / clip.height : 16f / 9f;
        var poster = CreateBackdropLayer("Corridor Poster", aspect);
        poster.texture = menuBackgroundPoster;
        poster.enabled = poster.texture != null;

        var picture = CreateBackdropLayer("Corridor Video", aspect);
        picture.enabled = false;
        var player = picture.gameObject.AddComponent<VideoPlayer>();
        player.playOnAwake = false;
        player.waitForFirstFrame = true;
        player.renderMode = VideoRenderMode.APIOnly;
        player.clip = clip;
        menuMedia = MenuMedia.Attach(transform, player, picture);

        CreateFill("Backdrop Shade", menuBackdrop, new Color(0f, 0f, 0f, 0.18f));
    }

    private RawImage CreateBackdropLayer(string name, float aspect)
    {
        var rect = CreateRect(name, menuBackdrop, 0f, 0f, 0f);
        var picture = rect.gameObject.AddComponent<RawImage>();
        picture.raycastTarget = false;
        var fitter = rect.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fitter.aspectRatio = aspect;
        return picture;
    }

    private void UpdatePanels(GameState state)
    {
        // Keep the corridor backdrop while the menu fades out into the first level (no flash of the empty Main scene).
        bool leavingMenu = state == GameState.Transitioning
            && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == GameManager.MainScene;
        if (state == GameState.Menu || state == GameState.Intro || leavingMenu)
        {
            menuBackdrop.gameObject.SetActive(true);
            menuMedia.Show();
        }
        else
        {
            menuMedia.Hide();
            menuBackdrop.gameObject.SetActive(false);
        }
        menu.gameObject.SetActive(state == GameState.Menu);
        intro.gameObject.SetActive(state == GameState.Intro);
        finish.gameObject.SetActive(state == GameState.Finished);
        gameplayHud.gameObject.SetActive(state == GameState.Playing);
        if (state != GameState.Playing)
            controlGuide.gameObject.SetActive(false);

        if (state == GameState.Intro)
        {
            bool firstLevelAvailable = game.IsRouteAvailable;
            skip.interactable = firstLevelAvailable;
            introStatus.text = firstLevelAvailable ? "Intro video pending" : "Levels are not connected yet";
        }

        Button focus = state switch
        {
            GameState.Menu => start,
            GameState.Intro => skip.interactable ? skip : introBack,
            GameState.Finished => finishBack,
            _ => null
        };

        if (focus != null)
        {
            if (EventSystem.current == null)
                new GameObject("Route Event System", typeof(EventSystem), typeof(StandaloneInputModule));
            focus.Select();
        }
    }

    private void HideBackdropOnLoad(string sceneName)
    {
        if (sceneName == GameManager.MainScene || menuBackdrop == null)
            return;
        menuMedia.Hide();
        menuBackdrop.gameObject.SetActive(false);
    }

    private void UpdateFade(float opacity)
    {
        fade.color = new Color(0f, 0f, 0f, opacity);
        fade.raycastTarget = opacity > 0f;
    }

    private UnityEngine.UI.Button CreateButton(RectTransform parent, string title, float y, UnityAction onClick = null)
    {
        // Text only: an invisible hit area, raised lettering, and it grows when pointed at or selected.
        var target = CreateRect(title, parent, y, 300, 58);
        var image = target.gameObject.AddComponent<UnityEngine.UI.Image>();
        image.color = Color.clear;
        var button = target.gameObject.AddComponent<UnityEngine.UI.Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.None;
        if (onClick != null)
            button.onClick.AddListener(onClick);
        var label = CreateLabel(target, title, 30, 0, 300, 58);
        Emboss(label, 3);
        MenuTextButton.Attach(target.gameObject, label);
        return button;
    }

    // Raised lettering for the menu: a stack of dark offsets gives the text depth, a thin outline keeps it crisp.
    private static void Emboss(UnityEngine.UI.Text label, int depth)
    {
        label.fontStyle = FontStyle.Bold;
        label.color = new Color(0.90f, 0.87f, 0.80f);
        for (int i = 1; i <= depth; i++)
        {
            var layer = label.gameObject.AddComponent<Shadow>();
            float k = i / (float)depth;
            layer.effectColor = new Color(0.05f * (1f - k), 0.045f * (1f - k), 0.04f * (1f - k), 0.95f);
            layer.effectDistance = new Vector2(i * 0.9f, -i * 1.2f);
        }
        var outline = label.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.55f);
        outline.effectDistance = new Vector2(1f, -1f);
        var glow = label.gameObject.AddComponent<Shadow>();
        glow.effectColor = new Color(0f, 0f, 0f, 0.45f);
        glow.effectDistance = new Vector2(0f, -(depth * 1.2f + 4f));
    }

    private UnityEngine.UI.Text CreateLabel(RectTransform parent, string value, int size,
        float y, float width, float height)
    {
        var rect = CreateRect(value.Length > 0 ? value + " Label" : "Status Label", parent, y, width, height);
        var label = rect.gameObject.AddComponent<UnityEngine.UI.Text>();
        label.font = previewFont;
        label.fontSize = size;
        label.text = value;
        label.color = Color.white;
        label.alignment = TextAnchor.MiddleCenter;
        label.raycastTarget = false;
        return label;
    }

    private static RectTransform CreateRect(string name, RectTransform parent, float y, float width, float height)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    private static UnityEngine.UI.Image CreateFill(string name, RectTransform parent, Color color)
    {
        var rect = CreateRect(name, parent, 0f, 0f, 0f);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }
}
