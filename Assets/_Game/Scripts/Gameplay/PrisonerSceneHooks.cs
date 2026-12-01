using System.Reflection;
using UnityEngine;

// DRAFT integration glue: watches the level scripts and plays the matching Prisoner and prop clips.
// It only reads level state, so the level scripts stay untouched. Private fields are read by reflection
// until their owners expose proper events.
//
// Temporary test key (remove before release):
//   F6 - toggle test movement: Shift runs (x1.6) and Space jumps in scenes that have no run / jump
[DefaultExecutionOrder(1001)]
[RequireComponent(typeof(PrisonerAnimatorBridge))]
public sealed class PrisonerSceneHooks : MonoBehaviour
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    private PrisonerAnimatorBridge bridge;
    private SideViewPlayer player;

    // Kitchen
    private FreezerEscape freezer;
    private HangingColdGoods[] coldGoods = new HangingColdGoods[0];
    private FieldInfo coldContact;
    private bool beefDropped;

    // Corridor
    private PassageEscape passage;
    private FieldInfo passageHolding;

    // Ventilation
    private VentilationPlayerActions ventilation;

    private bool testMovement;
    private float baseRun = 1f, baseJump;
    private FieldInfo runField, jumpField;

    private void Awake()
    {
        bridge = GetComponent<PrisonerAnimatorBridge>();
        player = GetComponentInParent<SideViewPlayer>();
        if (player != null)
        {
            runField = typeof(SideViewPlayer).GetField("runMultiplier", Private);
            jumpField = typeof(SideViewPlayer).GetField("jumpSpeed", Private);
            if (runField != null) baseRun = (float)runField.GetValue(player);
            if (jumpField != null) baseJump = (float)jumpField.GetValue(player);
        }
    }

    private void Start()
    {
        freezer = FindFirstObjectByType<FreezerEscape>();
        coldGoods = FindObjectsByType<HangingColdGoods>(FindObjectsSortMode.None);
        coldContact = typeof(HangingColdGoods).GetField("lastContact", Private);

        passage = FindFirstObjectByType<PassageEscape>();
        if (passage != null)
            passageHolding = typeof(PassageEscape).GetField("holding", Private);

        ventilation = FindFirstObjectByType<VentilationPlayerActions>();
    }

    private void Update()
    {
        WatchFreezer();
        WatchPush();
        TestKeys();
    }

    private static void PlayProp(string key, float seconds = -1f)
    {
        PropClip prop = PropClip.Find(key);
        if (prop != null)
            prop.Play(seconds);
    }

    private void WatchFreezer()
    {
        if (freezer == null)
            return;

        // First touch of the hanging cold goods drops the Blender beef sides (one of them falls).
        if (!beefDropped && coldContact != null)
            foreach (HangingColdGoods goods in coldGoods)
                if (goods != null && (float)coldContact.GetValue(goods) > 0f)
                {
                    beefDropped = true;
                    PlayProp("FreezerBeef");
                    break;
                }
    }

    private void WatchPush()
    {
        bool pushing = (passage != null && passageHolding != null && (bool)passageHolding.GetValue(passage)) ||
                       (ventilation != null && ventilation.Holding);
        // Only let go of a push this hook started: the freezer crates hold PushCart themselves.
        if (pushing && !player.Crouching)
        {
            bridge.HoldAction("PushCart");
            hookPushing = true;
        }
        else if (hookPushing)
        {
            bridge.ReleaseAction("PushCart");
            hookPushing = false;
        }
    }

    private bool hookPushing;

    // Blender set "Prisoner | Mechanisms": rig at the origin facing +X, gate bars 0.55 m ahead.
    const float GateAhead = 0.55f;

    public void StageLiftGate()
    {
        PropClip gate = PropClip.Find("LiftGate");
        if (gate == null || player == null || bridge.Staged)
            return;
        Transform bars = FindChild(gate.transform, "Gate lift") ?? gate.transform;
        float scale = bridge.ModelScale;
        int direction = player.transform.position.x <= bars.position.x ? 1 : -1;
        Vector3 feet = bridge.FootPoint;
        // Same lane as the prisoner, as in the Blender set.
        gate.transform.position += new Vector3(0f, 0f, feet.z - bars.position.z);
        var anchor = new Vector3(bars.position.x - direction * GateAhead * scale, feet.y, feet.z);
        gate.Play();
        bridge.PlayStaged("LiftGate", anchor, direction, true);
    }

    private static Transform FindChild(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name)
                return t;
        return null;
    }

    private void TestKeys()
    {
        if (GameInput.GetKeyDown(KeyCode.F6) && player != null)
        {
            testMovement = !testMovement;
            runField?.SetValue(player, testMovement ? Mathf.Max(baseRun, 1.6f) : baseRun);
            jumpField?.SetValue(player, testMovement ? Mathf.Max(baseJump, 4.1f) : baseJump);
            Debug.Log($"Prisoner test movement {(testMovement ? "on" : "off")}: Shift runs, Space jumps.");
        }
    }
}
