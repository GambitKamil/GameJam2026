using UnityEngine;
using UnityEngine.SceneManagement;

// The cell's checkpoint: reached the moment the inner gate swings open. Caught after that, GAME OVER asks
// for Retry and the cell reloads straight into that moment (gate open, key used, mouse gone, the prisoner
// standing just through the gate, no wake-up): the bread, mouse and rope puzzle is never replayed.
// A fresh scene restores every part of the guard event (guard, doors, torch, keys, bunk) to its start.
public sealed class CellCheckpointController : MonoBehaviour
{
    [SerializeField] private CellEscape cell;
    [Tooltip("Where the prisoner stands after a retry (Y is taken from the scene's own start height).")]
    [SerializeField] private Vector3 standAt = new Vector3(1.0f, 0f, 0f);
    [SerializeField] private int facing = 1;

    public static bool Reached { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Reached = false;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // Leaving the cell (to the corridor, the menu) forgets the checkpoint.
    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single && scene.name != GameManager.CellScene)
            Reached = false;
    }

    public static void Fail() => GameOverScreen.Show(true, "Back to the checkpoint");

    private void Awake()
    {
        // Before CellMotion's Start: no wake-up on the bunk when coming back to the checkpoint.
        if (Reached)
            CellMotion.SkipWakeOnce = true;
    }

    private void OnEnable()
    {
        if (cell != null) cell.GateOpened += OnGateOpened;
    }

    private void OnDisable()
    {
        if (cell != null) cell.GateOpened -= OnGateOpened;
    }

    private void Start()
    {
        if (!Reached || cell == null)
            return;
        Vector3 spot = standAt;
        spot.y = cell.Player.transform.position.y;
        cell.RestoreGateOpen(spot, facing);
        ScreenCaption.Show("Checkpoint", 1.4f);
    }

    private void OnGateOpened() => Reached = true;
}
