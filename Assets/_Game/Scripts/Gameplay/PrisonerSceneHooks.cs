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

        // The code raises the laundry shutter (the Blender gate rides on it); he lifts it with both hands.
        bool shutter = freezerShutter?.GetValue(freezer) != null;
        if (shutter && !hadShutter)
            bridge.PlayAction("LiftGate", 1.6f);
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
        {
            bridge.PlayAction("JumpIntoBasket", 1.4f);
            PlayProp("LaundryCart", 1.4f);
        }
        wasClimbingIn = climbingIn;

        if (hiding.IsHidden && !hiding.Busy)
            bridge.HoldAction("HideInBasket_Idle");
        else
            bridge.ReleaseAction("HideInBasket_Idle");

        // Out of the cart again: lid back open.
        if (wasHidden && !hiding.IsHidden && !hiding.Busy)
            PropClip.Find("LaundryCart")?.Pose(0f);
        wasHidden = hiding.IsHidden;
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
