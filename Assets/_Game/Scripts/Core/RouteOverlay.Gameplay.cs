using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class RouteOverlay
{
    private static readonly Color PanelColor = new Color32(15, 24, 31, 248);
    private static readonly Color EdgeColor = new Color32(57, 76, 89, 255);
    private static readonly Color SteelText = new Color32(183, 200, 209, 255);
    private static readonly Color TitleText = new Color32(234, 236, 230, 255);
    private static readonly Color GoalColor = new Color32(228, 185, 124, 255);

    private RectTransform safeHud;
    private Rect lastSafeArea;
    private Vector2 lastScreenSize;
    private RectTransform gameplayHud;
    private RectTransform controlGuide;
    private TMP_Text levelCount;
    private TMP_Text levelTitle;
    private TMP_Text objective;
    private TMP_Text controlKeys;
    private TMP_Text controlActions;
    private Image[] hudSteps;
    private Image[] completionSteps;
    private CanvasGroup completion;
    private RectTransform completionCard;
    private TMP_Text completeSection;
    private TMP_Text completeTitle;
    private TMP_Text completeNext;
    private float completionStarted;
    private int completedLevel;
    private Button finishBack;

    // Scene captions ("SCENE 3 / 4", the section title, the objective, "Scene 3 Complete") break the mood;
    // the game runs without them. Flip to true to bring them back for debugging.
    private static readonly bool ShowSceneCaptions = false;

    private void BuildLevelInterface(RectTransform root)
    {
        safeHud = CreateFill("Safe Area", root, Color.clear).rectTransform;
        gameplayHud = CreateFill("Gameplay HUD", safeHud, Color.clear).rectTransform;

        var brief = PlacePanel("Current Objective", gameplayHud, new Vector2(0f, 1f),
            new Vector2(24f, -24f), new Vector2(332f, 102f));
        Region("Objective Rule", brief, new Rect(0f, 0f, 3f, 102f), GoalColor);
        levelCount = CreateHudLabel(brief, "Scene Count", new Rect(17f, 11f, 150f, 20f), 15, GoalColor, true);
        hudSteps = MakeSteps(brief, new Rect(209f, 19f, 106f, 3f));
        levelTitle = CreateHudLabel(brief, "Current Section", new Rect(17f, 30f, 298f, 34f), 26, TitleText, true);
        objective = CreateHudLabel(brief, "Objective", new Rect(17f, 67f, 298f, 24f), 17, SteelText);
        brief.gameObject.SetActive(ShowSceneCaptions);

        var shortcuts = PlacePanel("Control Shortcuts", gameplayHud, Vector2.one,
            new Vector2(-24f, -24f), new Vector2(242f, 34f));
        CreateHudLabel(shortcuts, "Shortcuts", new Rect(11f, 0f, 220f, 34f), 16, SteelText).text =
            "<b>TAB</b>  Controls     <b>ESC</b>  Pause";
        // No caption over the game: the controls live in the menu's Controls page now (TAB still opens the guide).
        shortcuts.gameObject.SetActive(false);

        controlGuide = PlacePanel("Control Guide", gameplayHud, Vector2.one,
            new Vector2(-24f, -102f), new Vector2(360f, 226f));
        Region("Guide Rule", controlGuide, new Rect(0f, 0f, 360f, 2f), EdgeColor);
        controlKeys = CreateHudLabel(controlGuide, "Keys", new Rect(16f, 13f, 106f, 196f), 17, TitleText, true);
        controlActions = CreateHudLabel(controlGuide, "Actions", new Rect(134f, 13f, 212f, 196f), 17, SteelText);
        controlKeys.alignment = controlActions.alignment = TextAlignmentOptions.TopLeft;
        controlKeys.lineSpacing = controlActions.lineSpacing = 20f;
        controlGuide.gameObject.SetActive(false);

        completion = CreateFill("Scene Completion", root, new Color32(5, 10, 15, 178))
            .gameObject.AddComponent<CanvasGroup>();
        completion.interactable = completion.blocksRaycasts = false;
        completionCard = CentrePanel("Completion Card", (RectTransform)completion.transform, 572f, 204f);
        completeSection = CreateHudLabel(completionCard, "Completed Section", new Rect(31f, 23f, 510f, 24f), 17, GoalColor, true);
        completeTitle = CreateHudLabel(completionCard, "Completion Title", new Rect(29f, 49f, 514f, 59f), 44, TitleText, true);
        completeNext = CreateHudLabel(completionCard, "Next Section", new Rect(31f, 120f, 510f, 27f), 21, SteelText);
        completionSteps = MakeSteps(completionCard, new Rect(31f, 165f, 510f, 4f));
        completion.gameObject.SetActive(false);

        // The ending, in the main menu's look over the same corridor backdrop.
        finish = CreateFill("Finish", root, new Color(0f, 0f, 0f, 0.35f)).rectTransform;
        MenuStyle.Emboss(CreateLabel(finish, "Congratulations!", 64, 150, 1000, 90), 5);
        MenuStyle.Emboss(CreateLabel(finish, "You escaped.", 32, 82, 900, 50), 3);
        var tbc = CreateLabel(finish, "To be continued...", 24, 30, 900, 40);
        tbc.fontStyle = FontStyle.Italic;
        tbc.color = new Color(0.86f, 0.76f, 0.58f, 0.9f);
        tbc.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1.5f, -2f);
        finishBack = CreateButton(finish, "Start Again", -62f);
        menuMedia.BindButton(finishBack, game.StartAgain);
        var finishMenu = CreateButton(finish, "Main Menu", -126f);
        menuMedia.BindButton(finishMenu, game.ReturnToMenu);
    }

    private void Update()
    {
        if (gameplayHud == null)
            return;

        UpdateSafeArea();
        if (game.State == GameState.Playing && GameInput.GetKeyDown(KeyCode.Tab))
            controlGuide.gameObject.SetActive(!controlGuide.gameObject.activeSelf);

        if (completion.gameObject.activeSelf)
            UpdateCompletionAnimation();
    }

    private void UpdateLevelHud(int level, int total, string sceneName)
    {
        var description = DescribeLevel(sceneName);
        levelCount.text = $"SCENE {level} / {total}";
        levelTitle.text = description.Title;
        objective.text = description.Objective;
        controlKeys.text = description.Keys + "\nR";
        controlActions.text = description.Actions + "\nRestart scene";
        float guideHeight = Mathf.Ceil(Mathf.Max(controlKeys.preferredHeight, controlActions.preferredHeight));
        controlKeys.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, guideHeight + 2f);
        controlActions.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, guideHeight + 2f);
        controlGuide.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, guideHeight + 28f);
        for (int i = 0; i < hudSteps.Length; i++)
            hudSteps[i].color = i < level - 1 ? GoalColor : i == level - 1 ? SteelText : EdgeColor;
    }

    private void ShowLevelCompletion(string sceneName)
    {
        if (!ShowSceneCaptions)
            return;
        completedLevel = game.CurrentLevelIndex + 1;
        completeSection.text = DescribeLevel(sceneName).Title.ToUpperInvariant();
        completeTitle.text = $"Scene {completedLevel} Complete";
        string nextScene = game.NextLevelScene;
        completeNext.text = nextScene == null ? "All scenes complete" : $"Up next  /  {DescribeLevel(nextScene).Title}";
        for (int i = 0; i < completionSteps.Length; i++)
            completionSteps[i].color = i < completedLevel - 1 ? GoalColor : EdgeColor;

        completionStarted = Time.unscaledTime;
        completion.gameObject.SetActive(true);
        UpdateCompletionAnimation();
    }

    private void UpdateCompletionAnimation()
    {
        const float appearSeconds = 0.24f;
        const float hideSeconds = 0.23f;
        float elapsed = Time.unscaledTime - completionStarted;
        float remaining = GameManager.LevelCompletionSeconds - elapsed;
        if (remaining <= 0f)
        {
            completion.gameObject.SetActive(false);
            return;
        }

        float appear = Mathf.SmoothStep(0f, 1f, elapsed / appearSeconds);
        completion.alpha = Mathf.Min(appear, Mathf.SmoothStep(0f, 1f, remaining / hideSeconds));
        completionCard.anchoredPosition = Vector2.down * Mathf.Lerp(17f, 0f, appear);
        float mark = Mathf.SmoothStep(0f, 1f, (elapsed - 0.12f) / 0.38f);
        completionSteps[completedLevel - 1].color = Color.Lerp(EdgeColor, GoalColor, mark);
    }

    private void UpdateSafeArea()
    {
        Rect safeArea = Screen.safeArea;
        Vector2 screenSize = new Vector2(Screen.width, Screen.height);
        if (screenSize.x <= 0f || screenSize.y <= 0f ||
            (safeArea == lastSafeArea && screenSize == lastScreenSize))
            return;

        lastSafeArea = safeArea;
        lastScreenSize = screenSize;
        safeHud.anchorMin = new Vector2(safeArea.xMin / screenSize.x, safeArea.yMin / screenSize.y);
        safeHud.anchorMax = new Vector2(safeArea.xMax / screenSize.x, safeArea.yMax / screenSize.y);
        safeHud.offsetMin = safeHud.offsetMax = Vector2.zero;
    }

    private Image[] MakeSteps(RectTransform parent, Rect area)
    {
        var steps = new Image[game.LevelCount];
        float stepWidth = area.width / Mathf.Max(1, steps.Length);
        for (int i = 0; i < steps.Length; i++)
        {
            var bounds = new Rect(area.x + i * stepWidth, area.y, stepWidth - 4f, area.height);
            steps[i] = Region("Progress Segment", parent, bounds, EdgeColor);
        }
        return steps;
    }

    private static RectTransform CentrePanel(string name, RectTransform parent, float width, float height)
    {
        var panel = PlacePanel(name, parent, new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(width, height));
        Region("Top Rule", panel, new Rect(0f, 0f, width, 2f), GoalColor);
        Region("Bottom Rule", panel, new Rect(0f, height - 1f, width, 1f), EdgeColor);
        return panel;
    }

    private static RectTransform PlacePanel(string name, RectTransform parent, Vector2 anchor, Vector2 position, Vector2 size)
    {
        var panel = CreateRect(name, parent, 0f, size.x, size.y);
        panel.anchorMin = panel.anchorMax = panel.pivot = anchor;
        panel.anchoredPosition = position;
        var image = panel.gameObject.AddComponent<Image>();
        image.color = PanelColor;
        image.raycastTarget = false;
        return panel;
    }

    private static Image Region(string name, RectTransform parent, Rect bounds, Color color)
    {
        var image = CreateRegion(name, parent, bounds).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static TMP_Text CreateHudLabel(RectTransform parent, string name, Rect bounds, int size, Color color, bool bold = false)
    {
        var label = CreateRegion(name, parent, bounds).gameObject.AddComponent<TextMeshProUGUI>();
        label.fontSize = size;
        label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        label.color = color;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;
        return label;
    }

    private static RectTransform CreateRegion(string name, RectTransform parent, Rect bounds)
    {
        var rect = CreateRect(name, parent, 0f, bounds.width, bounds.height);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(bounds.x, -bounds.y);
        return rect;
    }

    private static (string Title, string Objective, string Keys, string Actions) DescribeLevel(string sceneName) => sceneName switch
    {
        GameManager.CellScene => ("Cell Block", "Find a way out of the cell.",
            "A / D\nE\nLMB drag\nLMB aim\nCtrl", "Move or turn\nTake bread / interact\nFlick to throw bread\nRelease to cast rope\nCrouch"),
        GameManager.CorridorScene => ("Service Corridor", "Get past the guard to the kitchen.",
            "A / D\nE\nCtrl\nShift\nSpace", "Walk / swing\nGrab or release\nSneak / slide\nRun during chase\nJump / let go"),
        GameManager.KitchenScene => ("Kitchen", "Find a way through to the laundry.",
            "A / D\nW / S\nE\nHold E\nSpace", "Move / push crates\nSwim up / dive\nInteract\nTurn valve\nClimb"),
        GameManager.KitchenVentilationScene => ("Ventilation Shaft", "Reach the far end of the shaft.",
            "A / D\nE\nQ\nF\nShift\nSpace", "Move\nInteract / grab cart\nHide / climb out\nCart brake\nRun\nJump"),
        _ => (sceneName, "Find the exit.", "A / D\nE", "Move\nInteract")
    };
}
