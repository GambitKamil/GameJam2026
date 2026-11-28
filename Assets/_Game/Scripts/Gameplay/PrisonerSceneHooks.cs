using System.Reflection;
using UnityEngine;

// DRAFT integration glue: watches the level scripts and plays the matching Prisoner action clips.
// It only reads level state, so the level scripts stay untouched. Private fields are read by reflection
// until their owners expose proper events.
//
// Temporary test keys (remove before release):
//   F6 - toggle test movement: Shift runs (x1.6) and Space jumps in every scene
//   G  - lift-gate test: the prisoner lifts the Blender gate, runs under it, the gate drops
[RequireComponent(typeof(PrisonerAnimatorBridge))]
public sealed class PrisonerSceneHooks : MonoBehaviour
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [Tooltip("Blender lift gate played by the G test key (legacy Animation with the LiftGate clip).")]
    [SerializeField] private Animation testGate;
    [Tooltip("Gate position relative to the prisoner in the Blender staging, along his facing.")]
    [SerializeField] private float testGateAhead = 0.55f;

    private PrisonerAnimatorBridge bridge;
    private CellMotion motion;
    private SideViewPlayer player;

    private MonoBehaviour freezer;
    private FieldInfo freezerLever, freezerClimb, freezerCrate, freezerPhase;
    private bool hadLever, hadClimb, wasTrapped;

    private CartHidingController hiding;
    private bool wasHidingBusy;

    private bool testMovement;
    private float baseRun = 1f, baseJump;
    private FieldInfo runField, jumpField;

    private void Awake()
    {
        bridge = GetComponent<PrisonerAnimatorBridge>();
        motion = GetComponentInParent<CellMotion>();
        player = GetComponentInParent<SideViewPlayer>();
        if (player != null)
        {
            runField = typeof(SideViewPlayer).GetField("runMultiplier", Private);
            jumpField = typeof(SideViewPlayer).GetField("jumpSpeed", Private);
            if (runField != null) baseRun = (float)runField.GetValue(player);
            if (jumpField != null) baseJump = (float)jumpField.GetValue(player);
        }
        if (testGate != null)
            testGate.gameObject.SetActive(false);
    }

    private void Start()
    {
        foreach (var lever in FindObjectsByType<LeverController>(FindObjectsSortMode.None))
            lever.Switched += OnLever;

        hiding = FindFirstObjectByType<CartHidingController>();

        freezer = FindFirstObjectByType<FreezerEscape>();
        if (freezer != null)
        {
            System.Type type = freezer.GetType();
            freezerLever = type.GetField("leverPull", Private);
            freezerClimb = type.GetField("climb", Private);
            freezerCrate = type.GetField("heldCrate", Private);
            freezerPhase = type.GetField("phase", Private);
        }
    }

    private void OnDestroy()
    {
        foreach (var lever in FindObjectsByType<LeverController>(FindObjectsSortMode.None))
            lever.Switched -= OnLever;
    }

    private void OnLever(LeverController lever, bool on)
    {
        if (player == null || Vector3.Distance(lever.Grip, player.transform.position) > 2.5f)
            return;
        // A grip above the head is an overhead pull; anything lower is a floor / wall lever.
        bool overhead = lever.Grip.y - player.transform.position.y > 1.7f;
        bridge.PlayAction(overhead ? "PullLeverOverhead" : "PullFloorLever", 1.6f);
        PlayProp(lever.transform, 1.6f);
    }

    // Plays the Blender prop animation placed under a level object, squeezed into the given time.
    private static void PlayProp(Transform owner, float seconds)
    {
        var prop = owner != null ? owner.GetComponentInChildren<Animation>() : null;
        if (prop == null || prop.clip == null)
            return;
        prop.Stop();
        prop[prop.clip.name].speed = prop.clip.length / Mathf.Max(0.1f, seconds);
        prop.Play();
    }

    private void Update()
    {
        WatchFreezer();
        WatchCart();
        TestKeys();
    }

    private void WatchFreezer()
    {
        if (freezer == null)
            return;

        bool lever = freezerLever != null && freezerLever.GetValue(freezer) != null;
        // The emergency release hangs above the head.
        if (lever && !hadLever)
            bridge.PlayAction("PullLeverOverhead", 1.4f);
        hadLever = lever;

        bool climb = freezerClimb != null && freezerClimb.GetValue(freezer) != null;
        if (climb && !hadClimb)
            bridge.PlayAction("ClimbUp", 1.6f);
        hadClimb = climb;

        bool crate = freezerCrate != null && freezerCrate.GetValue(freezer) != null;
        if (crate)
            bridge.HoldAction("PushCrate");
        else
            bridge.ReleaseAction("PushCrate");

        bool trapped = freezerPhase != null && freezerPhase.GetValue(freezer).ToString() == "Trapped";
        if (trapped && !wasTrapped)
            bridge.PlayAction("ColdReaction");
        wasTrapped = trapped;
    }

    private void WatchCart()
    {
        if (hiding == null)
            return;

        bool climbingIn = hiding.Busy && !hiding.IsHidden;
        if (climbingIn && !wasHidingBusy)
        {
            bridge.PlayAction("JumpIntoBasket", 1.4f);
            PlayProp(hiding.transform, 1.4f);
        }
        wasHidingBusy = climbingIn;

        if (hiding.IsHidden && !hiding.Busy)
            bridge.HoldAction("HideInBasket_Idle");
        else
            bridge.ReleaseAction("HideInBasket_Idle");
    }

    private static Bounds WorldBounds(Transform root)
    {
        Renderer[] parts = root.GetComponentsInChildren<Renderer>();
        Bounds bounds = parts.Length > 0 ? parts[0].bounds : new Bounds(root.position, Vector3.zero);
        foreach (Renderer part in parts)
            bounds.Encapsulate(part.bounds);
        return bounds;
    }

    private void TestKeys()
    {
        if (Input.GetKeyDown(KeyCode.F6) && player != null)
        {
            testMovement = !testMovement;
            runField?.SetValue(player, testMovement ? Mathf.Max(baseRun, 1.6f) : baseRun);
            jumpField?.SetValue(player, testMovement ? Mathf.Max(baseJump, 4.1f) : baseJump);
            Debug.Log($"Prisoner test movement {(testMovement ? "on" : "off")}: Shift runs, Space jumps.");
        }

        if (Input.GetKeyDown(KeyCode.G))
            TestLiftGate();
    }

    public void TestLiftGate()
    {
        if (testGate != null && player != null && !bridge.InAction)
        {
            int facing = motion != null ? motion.Facing : 1;
            Transform gate = testGate.transform;
            gate.gameObject.SetActive(true);
            testGate.Stop();
            testGate.Play();
            testGate.Sample();
            // Bars face the side-view camera; the gate stands just behind the prisoner, on his floor.
            gate.rotation = Quaternion.Euler(0f, 90f, 0f);
            gate.position = Vector3.zero;
            Bounds bars = WorldBounds(gate);
            var feet = player.GetComponent<Collider>();
            float floor = feet != null ? feet.bounds.min.y : player.transform.position.y;
            Vector3 p = player.transform.position;
            gate.position = new Vector3(p.x + facing * testGateAhead, floor, p.z + 0.6f) -
                            new Vector3(bars.center.x, bars.min.y, bars.center.z);
            bridge.PlayAction("LiftGate");
        }
    }
}
