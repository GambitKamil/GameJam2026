using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

public sealed class PauseMenu : MonoBehaviour
{
    [SerializeField] private GameObject overlay;
    [SerializeField] private GameObject actions;
    [SerializeField] private GameObject settings;
    [SerializeField] private Button resume;
    [SerializeField] private Button openSettings;
    [SerializeField] private Button finish;
    [SerializeField] private Button back;
    [SerializeField] private Slider music;
    [SerializeField] private Slider effects;
    [SerializeField] private VideoPlayer backgroundPlayer;
    [SerializeField] private RawImage background;

    private GameManager game;
    private AudioManager audioSettings;
    private MenuMedia media;
#if UNITY_EDITOR
    private bool previewPaused;
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        SceneManager.sceneLoaded -= InstallForScene;
        SceneManager.sceneLoaded += InstallForScene;
        InstallForScene(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void InstallForScene(Scene scene, LoadSceneMode mode)
    {
        GameManager game = GameManager.Instance;
        if (game != null)
        {
            if (game.GetComponentInChildren<PauseMenu>() == null)
            {
                var prefab = Resources.Load<PauseMenu>("PauseMenu");
                if (prefab != null)
                    Instantiate(prefab, game.transform).game = game;
            }

            return;
        }

#if UNITY_EDITOR
        // Level scenes can also be played directly in the editor, without Main.
        bool playableScene = scene.name == GameManager.CorridorScene ||
            scene.path.StartsWith("Assets/_Game/Scenes/Levels/", System.StringComparison.Ordinal);
        if (mode != LoadSceneMode.Single || FindAnyObjectByType<PauseMenu>() != null || !playableScene)
        {
            return;
        }

        if (AudioManager.Instance == null)
        {
            var previewAudio = new GameObject("Preview Audio Manager", typeof(AudioManager));
            SceneManager.MoveGameObjectToScene(previewAudio, scene);
        }

        var previewPrefab = Resources.Load<PauseMenu>("PauseMenu");
        if (previewPrefab != null)
            Instantiate(previewPrefab);
#endif
    }

    private void Start()
    {
        audioSettings = AudioManager.Instance;
        media = MenuMedia.Attach(transform, backgroundPlayer, background);
        media.BindButton(resume, Resume);
        media.BindButton(openSettings, ShowSettings);
        media.BindButton(finish, Finish);
        media.BindButton(back, ShowActions);
        AddVibrationToggle();
        ApplyMenuStyle();
        BuildLandscape();
        music.onValueChanged.AddListener(value => audioSettings?.SetMusicVolume(value));
        effects.onValueChanged.AddListener(value => audioSettings?.SetSfxVolume(value));

        if (game != null)
        {
            game.StateChanged += OnGameStateChanged;
            OnGameStateChanged(game.State);
        }
    }

    // ---------------------------------------------------------------- landscape layout

    // Like the main menu: round icon buttons along the top left (Continue, Controls, Settings, Main Menu),
    // ESCAPE big in the middle; Controls and Settings open in its place. The prefab's vertical list stays
    // hidden; its buttons' actions move onto the icons.
    private GameObject controlsPage;
    private IconButtonHover controlsHover, settingsHover;

    private void BuildLandscape()
    {
        var root = (RectTransform)overlay.transform;
        var scaler = overlay.GetComponentInParent<CanvasScaler>();
        float unit = scaler != null && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize
            ? scaler.referenceResolution.y / 1080f : 1f;

        actions.SetActive(false);
        var main = IconMenu.Rect("Landscape Main", root);
        IconMenu.Stretch(main);   // no title over the paused game: just the icon row
        actions = main.gameObject;

        controlsPage = IconMenu.ControlsPage(root, unit, PhoneView.Active).gameObject;
        controlsPage.SetActive(false);

        RectTransform row = IconMenu.TopRow(IconMenu.SafeArea(root), unit);
        resume = IconMenu.Add(row, IconMenu.Icon.Play, "Continue", unit);
        media.BindButton(resume, Resume);
        Button controls = IconMenu.Add(row, IconMenu.Icon.Controls, "Controls", unit);
        controlsHover = controls.GetComponent<IconButtonHover>();
        media.BindButton(controls, () => { if (controlsPage.activeSelf) ShowActions(); else ShowControls(); });
        openSettings = IconMenu.Add(row, IconMenu.Icon.Settings, "Settings", unit);
        settingsHover = openSettings.GetComponent<IconButtonHover>();
        media.BindButton(openSettings, () => { if (settings.activeSelf) ShowActions(); else ShowSettings(); });
        finish = IconMenu.Add(row, IconMenu.Icon.Exit, "Main Menu", unit);
        media.BindButton(finish, Finish);

        // Settings in one row: music and effects side by side, vibration under them; the icon row closes it.
        if (back != null) back.gameObject.SetActive(false);
        var page = (RectTransform)settings.transform;
        page.sizeDelta = new Vector2(1500f * unit, 520f * unit);
        PlaceInRow(music, -430f, 10f, unit);
        PlaceInRow(effects, 430f, 10f, unit);
        if (vibration != null) PlaceInRow(vibration, 0f, -150f, unit);
    }

    private static void PlaceInRow(Selectable item, float x, float y, float unit)
    {
        if (item == null) return;
        var rect = (RectTransform)item.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(x * unit, y * unit);
        rect.sizeDelta = new Vector2(780f * unit, rect.sizeDelta.y);
    }

    private void ShowControls()
    {
        actions.SetActive(false);
        settings.SetActive(false);
        controlsPage.SetActive(true);
        LightPages();
    }

    private void LightPages()
    {
        if (controlsHover != null) controlsHover.Lit = controlsPage != null && controlsPage.activeSelf;
        if (settingsHover != null) settingsHover.Lit = settings.activeSelf;
    }

    // Settings: "Vibration: On / Off" (iPhone haptics), made from the Back button so it shares its look.
    private Button vibration;

    private void AddVibrationToggle()
    {
        if (back == null || settings == null || vibration != null)
            return;
        GameObject copy = Instantiate(back.gameObject, back.transform.parent);
        copy.name = "Vibration";
        copy.transform.SetSiblingIndex(back.transform.GetSiblingIndex());
        vibration = copy.GetComponent<Button>();
        vibration.onClick.RemoveAllListeners();
        media.BindButton(vibration, () =>
        {
            Haptics.Enabled = !Haptics.Enabled;
            ShowVibration();
            Haptics.Play(Haptics.Strength.Medium);
        });
        ShowVibration();
    }

    private void ShowVibration()
    {
        var label = vibration != null ? vibration.GetComponentInChildren<TMPro.TMP_Text>(true) : null;
        if (label != null)
            label.text = Haptics.Enabled ? "Vibration: On" : "Vibration: Off";
    }

    // Same look as the main menu: a raised title, text-only buttons that grow on hover, warm sliders.
    private void ApplyMenuStyle()
    {
        foreach (Button button in new[] { resume, openSettings, finish, back, vibration })
        {
            if (button == null) continue;
            var label = button.GetComponentInChildren<TMPro.TMP_Text>(true);
            if (label == null) continue;
            MenuStyle.Emboss(label, 34f);
            MenuStyle.TextOnly(button, label);
        }
        if (actions != null && actions.transform.Find("Paused Title") == null)
        {
            var title = new GameObject("Paused Title", typeof(RectTransform), typeof(LayoutElement));
            title.transform.SetParent(actions.transform, false);
            title.transform.SetAsFirstSibling();
            title.GetComponent<LayoutElement>().preferredHeight = 120f;
            var text = title.AddComponent<TMPro.TextMeshProUGUI>();
            var sample = resume != null ? resume.GetComponentInChildren<TMPro.TMP_Text>(true) : null;
            if (sample != null) text.font = sample.font;
            text.text = "Paused";
            text.alignment = TMPro.TextAlignmentOptions.Center;
            text.raycastTarget = false;
            MenuStyle.Emboss(text, 64f);
        }
        if (settings != null)
            foreach (TMPro.TMP_Text heading in settings.GetComponentsInChildren<TMPro.TMP_Text>(true))
                if (heading.GetComponentInParent<Button>() == null && heading.GetComponentInParent<Slider>() == null)
                    MenuStyle.Emboss(heading, 44f);
        foreach (Slider slider in new[] { music, effects })
        {
            if (slider == null) continue;
            // No blue selection block: the row grows a little and warms up like the buttons.
            slider.transition = Selectable.Transition.None;
            var row = slider.GetComponent<Image>();
            if (row != null) row.color = Color.clear;
            foreach (Image image in slider.GetComponentsInChildren<Image>(true))
            {
                if (image.name == "Surface") image.color = Color.clear;
                else if (image.name == "Level") image.color = new Color(0.86f, 0.74f, 0.52f);
                else if (image.name == "Track") image.color = new Color(0.12f, 0.12f, 0.12f, 0.85f);
            }
            var label = slider.GetComponentInChildren<TMPro.TMP_Text>(true);
            if (label != null)
            {
                MenuStyle.Emboss(label, label.fontSize);
                MenuTextButton.Attach(slider.gameObject, label, 1.06f);
            }
        }
    }

#if UNITY_EDITOR
    private void Update()
    {
        if (game != null || !GameInput.GetKeyDown(KeyCode.Escape))
            return;

        if (previewPaused)
        {
            Resume();
            return;
        }

        previewPaused = true;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        Open();
    }
#endif

    private void OnDestroy()
    {
        if (game != null)
            game.StateChanged -= OnGameStateChanged;
#if UNITY_EDITOR
        if (previewPaused)
        {
            AudioListener.pause = false;
            Time.timeScale = 1f;
        }
#endif
    }

    private void OnGameStateChanged(GameState state)
    {
        if (state == GameState.Paused)
            Open();
        else if (overlay.activeSelf)
            Close();
    }

    private void Open()
    {
        if (EventSystem.current == null)
        {
            new GameObject("Pause Event System", typeof(EventSystem), typeof(StandaloneInputModule));
        }

        overlay.SetActive(true);
        actions.SetActive(true);
        settings.SetActive(false);
        if (controlsPage != null) controlsPage.SetActive(false);
        LightPages();
        resume.Select();

        media.Show();
    }

    private void Close()
    {
        media.Hide();
        overlay.SetActive(false);
        PlayerPrefs.Save();
    }

    private void ShowSettings()
    {
        music.interactable = audioSettings != null;
        effects.interactable = audioSettings != null;
        music.SetValueWithoutNotify(audioSettings != null ? audioSettings.MusicVolume : 1f);
        effects.SetValueWithoutNotify(audioSettings != null ? audioSettings.SfxVolume : 1f);
        actions.SetActive(false);
        if (controlsPage != null) controlsPage.SetActive(false);
        settings.SetActive(true);
        LightPages();
        (music.interactable ? (Selectable)music : openSettings).Select();
    }

    private void ShowActions()
    {
        PlayerPrefs.Save();
        settings.SetActive(false);
        if (controlsPage != null) controlsPage.SetActive(false);
        actions.SetActive(true);
        LightPages();
        resume.Select();
    }

    private void Resume()
    {
        if (game != null)
        {
            game.SetPaused(false);
            return;
        }

#if UNITY_EDITOR
        previewPaused = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        Close();
#endif
    }

    private void Finish()
    {
        if (game != null)
        {
            game.ReturnToMenu();
            return;
        }

#if UNITY_EDITOR
        Resume();
        SceneManager.LoadScene(GameManager.MainScene);
#endif
    }
}
