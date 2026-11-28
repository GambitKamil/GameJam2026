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
    private FieldInfo freezerLever, freezerClimb, freezerShutter;
    private bool hadLever, hadClimb, hadShutter;
    private HangingColdGoods[] coldGoods = new HangingColdGoods[0];
    private FieldInfo coldContact;
    private bool beefDropped;

    // Corridor
    private PassageEscape passage;
    private FieldInfo passageHolding;

    // Ventilation
    private VentilationPlayerActions ventilation;
    private CartHidingController hiding;
    private bool wasClimbingIn, wasHidden;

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
        if (freezer != null)
        {
            freezerLever = typeof(FreezerEscape).GetField("leverPull", Private);
            freezerClimb = typeof(FreezerEscape).GetField("climb", Private);
            freezerShutter = typeof(FreezerEscape).GetField("shutterLift", Private);
        }
        coldGoods = FindObjectsByType<HangingColdGoods>(FindObjectsSortMode.None);
        coldContact = typeof(HangingColdGoods).GetField("lastContact", Private);

        passage = FindFirstObjectByType<PassageEscape>();
        if (passage != null)
            passageHolding = typeof(PassageEscape).GetField("holding", Private);

        ventilation = FindFirstObjectByType<VentilationPlayerActions>();
        hiding = FindFirstObjectByType<CartHidingController>();
    }

    private void Update()
    {
        WatchFreezer();
        WatchPush();
        WatchHiding();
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

        // The emergency release is pulled down from above the head.
        bool lever = freezerLever?.GetValue(freezer) != null;
        if (lever && !hadLever)
        {
            bridge.PlayAction("PullLeverOverhead", 1.4f);
            PlayProp("OverheadLever", 1.4f);
        }
        hadLever = lever;

        // Space next to a crate: the code lifts him onto it; the clip is the climb.
        bool climb = freezerClimb?.GetValue(freezer) != null;
        if (climb && !hadClimb)
            bridge.PlayAction("ClimbUp", 1.2f);
        hadClimb = climb;

        // The code raises the (hidden) laundry shutter; the Blender gate and the LiftGate clip replay the
        // Blender set: he lifts the gate, runs under it, the gate drops behind him.
        bool shutter = freezerShutter?.GetValue(freezer) != null;
        if (shutter && !hadShutter)
            StageLiftGate();
        hadShutter = shutter;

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
        if (pushing)
            bridge.HoldAction("PushCart");
        else
            bridge.ReleaseAction("PushCart");
    }

    private void WatchHiding()
    {
        if (hiding == null)
            return;

        bool climbingIn = hiding.Busy && !hiding.IsHidden;
        if (climbingIn && !wasClimbingIn)
            StageBasketJump();
        wasClimbingIn = climbingIn;

        if (bridge.Staged)
            return;
        if (hiding.IsHidden && !hiding.Busy)
            bridge.HoldAction("HideInBasket_Idle");
        else
            bridge.ReleaseAction("HideInBasket_Idle");

        // Out of the cart again: lid back open.
        if (wasHidden && !hiding.IsHidden && !hiding.Busy)
            PropClip.Find("LaundryCart")?.Pose(0f);
        wasHidden = hiding.IsHidden;
    }

    // Blender set "Prisoner | Mechanisms": rig at the origin facing +X, gate bars 0.55 m ahead.
    const float GateAhead = 0.55f;
    // Blender set "Prisoner | Basket Jump": rig at the origin facing +X, laundry cart 2.05 m ahead.
    const float CartAhead = 2.05f;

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

    public void StageBasketJump()
    {
        PropClip cart = PropClip.Find("LaundryCart");
        if (cart == null || player == null || bridge.Staged)
            return;
        Transform root = FindChild(cart.transform, "Laundry cart") ?? cart.transform;
        float scale = bridge.ModelScale;
        int direction = player.transform.position.x <= root.position.x ? 1 : -1;
        Vector3 feet = bridge.FootPoint;
        cart.transform.position += new Vector3(0f, 0f, feet.z - root.position.z);
        var anchor = new Vector3(root.position.x - direction * CartAhead * scale, feet.y, feet.z);
        cart.Play();
        bridge.PlayStaged("JumpIntoBasket", anchor, direction, false, () =>
        {
            // Back under the canvas: the cart script hides the prisoner while he is inside.
            if (hiding != null && hiding.IsHidden)
                foreach (Renderer part in bridge.GetComponentsInChildren<Renderer>(true))
                    part.enabled = false;
        });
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
        if (Input.GetKeyDown(KeyCode.F6) && player != null)
        {
            testMovement = !testMovement;
            runField?.SetValue(player, testMovement ? Mathf.Max(baseRun, 1.6f) : baseRun);
            jumpField?.SetValue(player, testMovement ? Mathf.Max(baseJump, 4.1f) : baseJump);
            Debug.Log($"Prisoner test movement {(testMovement ? "on" : "off")}: Shift runs, Space jumps.");
        }
    }
}
