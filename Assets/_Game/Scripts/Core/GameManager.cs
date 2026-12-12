using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum GameState
{
    Menu,
    Intro,
    Playing,
    Paused,
    Transitioning,
    Finished
}

public sealed class GameManager : MonoBehaviour
{
    public const string MainScene = "Main";
    public const string CellScene = "Cell";
    public const string CorridorScene = "Corridor";
    public const string KitchenScene = "Kitchen";
    public const string KitchenVentilationScene = "Kitchen_Ventilation";
    // Short: the completion card is off (RouteOverlay.ShowSceneCaptions), so only a brief black beat remains.
    internal const float LevelCompletionSeconds = 0.35f;

    public static GameManager Instance { get; private set; }

    public event Action<GameState> StateChanged;
    public event Action<int, int, string> ProgressChanged;
    public event Action<string> LevelCompleted;
    public event Action<string> PlayerDetected;
    public event Action<string> SceneLoadStarted;
    public event Action<string> SceneReady;
    public event Action<float> FadeChanged;

    [SerializeField]
    private string[] levelSceneNames = { CellScene, CorridorScene, KitchenScene, KitchenVentilationScene };

    [SerializeField, Min(0f)]
    private float sceneTransitionDelay = 0.2f;

    public GameState State { get; private set; } = GameState.Menu;
    public int CurrentLevelIndex { get; private set; } = -1;
    public int LevelCount => levelSceneNames.Length;
    public bool IsInputEnabled => State == GameState.Playing && Time.time >= fallingUntil && !LeavingShaft;
    public bool IsRouteAvailable => LevelCount > 0 && Array.TrueForAll(levelSceneNames, IsSceneAvailable);
    public float FadeOpacity { get; private set; }
    internal string NextLevelScene => CurrentLevelIndex >= 0 && CurrentLevelIndex + 1 < LevelCount
        ? levelSceneNames[CurrentLevelIndex + 1] : null;

    private bool sceneChangeRequested;
    private float fallingUntil;
    private SceneTransition exit;
    private bool LeavingShaft => exit != null && exit.Started;

    // The grate starts a straight drop. Walking against the rim during the fall can pin
    // the capsule to the wall. Leave pause and restart available throughout.
    private void BindLevelTransitions(Scene scene)
    {
        // SceneTransition fades in real time and only hands off while Playing.
        exit = scene.name == KitchenVentilationScene ? FindFirstObjectByType<SceneTransition>() : null;
        fallingUntil = 0f;
        if (scene.name != KitchenScene)
            return;

        var grate = FindFirstObjectByType<BreakableFloorController>();
        var swimmer = FindFirstObjectByType<SwimmingController>();
        if (grate != null && swimmer != null)
        {
            grate.OnBreak += BeginDrop;
            swimmer.Entered += EndDrop;
        }
    }

    // A scaled-time fallback keeps control recoverable even if the water is disabled.
    private void BeginDrop() => fallingUntil = Time.time + 1.5f;
    private void EndDrop(float _) => fallingUntil = 0f;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void OnDestroy()
    {
        if (Instance != this)
        {
            return;
        }

        Time.timeScale = 1f;
        Instance = null;
    }

    private void Update()
    {
        if (GameInput.GetKeyDown(KeyCode.Escape) &&
            (State == GameState.Playing || State == GameState.Paused))
        {
            TogglePause();
        }

        if (State == GameState.Playing && GameInput.GetKeyDown(KeyCode.R))
        {
            RestartCurrentScene();
        }

        if (IsInputEnabled && GameInput.GetKeyDown(KeyCode.N))
        {
            CompleteCurrentLevel();
        }
    }

    public void StartGame()
    {
        if (State != GameState.Menu || sceneChangeRequested)
        {
            return;
        }

        // There is no intro video: Start goes straight into the first level.
        SetState(GameState.Intro);
        CompleteIntro();
    }

    public void CompleteIntro()
    {
        if (State != GameState.Intro || sceneChangeRequested || LevelCount == 0)
        {
            return;
        }

        string firstScene = levelSceneNames[0];
        if (CanLoadScene(firstScene))
        {
            sceneChangeRequested = true;
            StartCoroutine(LoadScene(firstScene));
        }
    }

    public void SkipIntro()
    {
        CompleteIntro();
    }

    public void CompleteCurrentLevel()
    {
        if (State != GameState.Playing || sceneChangeRequested || CurrentLevelIndex < 0)
        {
            return;
        }

        string nextScene = NextLevelScene;
        if (CurrentLevelIndex + 1 < LevelCount && !CanLoadScene(nextScene))
        {
            return;
        }

        sceneChangeRequested = true;
        StartCoroutine(CompleteLevel(nextScene));
    }

    private IEnumerator CompleteLevel(string nextScene)
    {
        SetState(GameState.Transitioning);
        LevelCompleted?.Invoke(SceneManager.GetActiveScene().name);
        yield return new WaitForSecondsRealtime(LevelCompletionSeconds);
        yield return nextScene == null ? FinishRoute() : LoadScene(nextScene);
    }

    public void ReportPlayerDetected()
    {
        if (State != GameState.Playing || sceneChangeRequested ||
            SceneManager.GetActiveScene().name != KitchenScene)
        {
            return;
        }

        sceneChangeRequested = true;
        PlayerDetected?.Invoke(SceneManager.GetActiveScene().name);
        StartCoroutine(LoadScene(KitchenScene));
    }

    public void RestartCurrentScene()
    {
        if ((State != GameState.Playing && State != GameState.Paused) || sceneChangeRequested || LeavingShaft)
        {
            return;
        }

        sceneChangeRequested = true;
        StartCoroutine(LoadScene(SceneManager.GetActiveScene().name));
    }

    public void TogglePause()
    {
        SetPaused(State != GameState.Paused);
    }

    public void SetPaused(bool paused)
    {
        if (sceneChangeRequested || LeavingShaft || (paused && State != GameState.Playing))
        {
            return;
        }

        if (!paused && State != GameState.Paused)
        {
            return;
        }

        Time.timeScale = paused ? 0f : 1f;
        SetState(paused ? GameState.Paused : GameState.Playing);
    }

    // From the ending straight back into the first level.
    public void StartAgain()
    {
        if (State != GameState.Finished || sceneChangeRequested || LevelCount == 0 || !CanLoadScene(levelSceneNames[0]))
        {
            return;
        }

        Time.timeScale = 1f;
        sceneChangeRequested = true;
        StartCoroutine(LoadScene(levelSceneNames[0]));
    }

    public void ReturnToMenu()
    {
        if (State == GameState.Menu || State == GameState.Transitioning || sceneChangeRequested)
        {
            return;
        }

        if (State == GameState.Intro && SceneManager.GetActiveScene().name == MainScene)
        {
            SetState(GameState.Menu);
            return;
        }

        if (!CanLoadScene(MainScene))
        {
            return;
        }

        sceneChangeRequested = true;
        StartCoroutine(LoadScene(MainScene));
    }

    private static bool IsSceneAvailable(string sceneName) =>
        !string.IsNullOrEmpty(sceneName) && Application.CanStreamedLevelBeLoaded(sceneName);

    private bool CanLoadScene(string sceneName)
    {
        if (IsSceneAvailable(sceneName))
        {
            return true;
        }

        Debug.LogError($"Scene '{sceneName}' is missing from Build Settings.", this);
        return false;
    }

    private IEnumerator LoadScene(string sceneName)
    {
        SetState(GameState.Transitioning);
        SceneLoadStarted?.Invoke(sceneName);
        yield return FadeTo(1f);
        yield return SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);

        Time.timeScale = 1f;
        Scene scene = SceneManager.GetActiveScene();
        CurrentLevelIndex = Array.IndexOf(levelSceneNames, scene.name);
        LevelEntrance entrance = null;
        if (CurrentLevelIndex >= 0)
        {
            ProgressChanged?.Invoke(CurrentLevelIndex + 1, LevelCount, scene.name);
            entrance = LevelEntrance.FindIn(scene);
        }

        BindLevelTransitions(scene);
        SceneReady?.Invoke(scene.name);
        yield return FadeTo(0f);

        if (entrance != null)
        {
            yield return entrance.WaitForCompletion();
        }

        sceneChangeRequested = false;
        SetState(CurrentLevelIndex >= 0 ? GameState.Playing : GameState.Menu);
    }

    private IEnumerator FinishRoute()
    {
        yield return FadeTo(1f);
        Time.timeScale = 0f;
        SetState(GameState.Finished);
        yield return FadeTo(0f);
        sceneChangeRequested = false;
    }

    private IEnumerator FadeTo(float target)
    {
        float from = FadeOpacity;
        float elapsed = 0f;
        while (elapsed < sceneTransitionDelay)
        {
            SetFade(Mathf.Lerp(from, target, elapsed / sceneTransitionDelay));
            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }

        SetFade(target);
    }

    private void SetFade(float opacity)
    {
        FadeOpacity = opacity;
        FadeChanged?.Invoke(opacity);
    }

    private void SetState(GameState newState)
    {
        if (State == newState)
        {
            return;
        }

        State = newState;
        StateChanged?.Invoke(State);
    }
}
