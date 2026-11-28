using UnityEngine;

// Read-only access for PrisonerAnimatorBridge. Nothing here changes how CellMotion behaves.
public sealed partial class CellMotion
{
    // Sum of the MoveWake phases and the opening pause in CellMotion.Wake.Start.
    private const float WakeBaseSeconds = 0.15f + 0.42f + 0.65f + 0.59f + 0.34f + 0.38f;

    internal Transform Figure => figure;
    internal Transform LegacyHand => hand;
    internal GameObject HeldBread => heldBread;
    internal bool CarryingRod => carryingRod;
    internal Transform CarriedRod => wakeRod;
    internal Vector3 HandTarget => handTarget;
    internal float HandTargetWeight => handTargetWeight;
    internal CellAnimationLibrary.Motion Gesture => gesture;
    internal float GestureStart => gestureStart;
    internal float GestureDuration => gestureDuration;
    internal bool Eating => eating;
    internal Renderer BunkMattress => bunkMattress;
    internal float WakeSeconds => WakeBaseSeconds * wakeDurationScale;
}
