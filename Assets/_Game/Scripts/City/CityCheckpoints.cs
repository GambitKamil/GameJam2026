using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Anything in the city that has to look different after a retry (a truck already gone, a puzzle solved,
// a structure already fallen) implements this; it is called once on the scene's first frame when the
// hero comes back to a checkpoint. checkpoint: the index he returns to (1 = start of the chapter).
public interface ICityRestore
{
    void RestoreTo(int checkpoint);
}

// The six checkpoints of the city chapter. The index survives the reload that a Retry does (GAME OVER →
// Retry → the scene loads again), and is forgotten when another scene is loaded. Markers are ordered
// children: 1 vent exit, 2 after the patrol street, 3 inside the apartment block, 4 before the roofs,
// 5 before the square, 6 before the chase and the bridge.
[DefaultExecutionOrder(-50)]
public sealed class CityCheckpoints : MonoBehaviour
{
    public const string SceneName = "City";

    [SerializeField] private SideViewPlayer player;
    [Tooltip("Checkpoint markers in route order: position = where the hero stands, +X/-X of the marker's right = facing.")]
    [SerializeField] private Transform[] markers = new Transform[0];

    public static int Reached { get; private set; } = 1;
    public static int Restored { get; private set; }
    public static CityCheckpoints Instance { get; private set; }
    public static bool Failing { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Reached = 1;
        Restored = 0;
        Failing = false;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Failing = false;
        if (mode == LoadSceneMode.Single && scene.name != SceneName)
            Reached = 1;
    }

    public SideViewPlayer Player => player;

    public Transform Marker(int checkpoint) =>
        checkpoint >= 1 && checkpoint <= markers.Length ? markers[checkpoint - 1] : null;

    // Reaching a checkpoint never goes backwards.
    public static void Reach(int checkpoint)
    {
        if (checkpoint <= Reached) return;
        Reached = checkpoint;
    }

    // Caught, run over, fallen: GAME OVER with Retry, back to the last checkpoint.
    public static void Fail()
    {
        if (Failing) return;
        Failing = true;
        Haptics.Play(Haptics.Strength.Heavy);
        GameOverScreen.Show(true, null);
    }

    private void Awake()
    {
        Instance = this;
        Restored = Reached;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        int at = Reached;
        if (at > 1)
        {
            Transform marker = Marker(at);
            if (marker != null && player != null)
            {
                var body = player.GetComponent<Rigidbody>();
                Vector3 p = marker.position;
                p.z = 0f;
                if (body != null) { body.position = p; body.linearVelocity = Vector3.zero; }
                player.transform.position = p;
                var motion = player.GetComponent<CellMotion>();
                if (motion != null) motion.Face(marker.right.x >= 0f ? 1f : -1f);
            }
        }
        var restorers = new List<ICityRestore>();
        foreach (MonoBehaviour b in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (b is ICityRestore r) restorers.Add(r);
        foreach (ICityRestore r in restorers)
            r.RestoreTo(at);
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.3f, 1f, 0.5f, 0.8f);
        foreach (Transform m in markers)
            if (m != null) Gizmos.DrawWireCube(m.position + Vector3.up * 0.9f, new Vector3(0.5f, 1.8f, 0.5f));
    }
}
