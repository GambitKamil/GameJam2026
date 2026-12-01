using UnityEngine;

// On a phone the screen is small: the level camera stands a little further back and the prisoner is drawn
// a little smaller, so more of the room fits around him. The computer build keeps the original framing.
// Colliders and reach are unchanged. The gait is calmer (MoveSpeed, Stride) and turning goes straight to the
// other side without stopping to face the camera (SideViewPlayer).
public static class PhoneView
{
    public const float CameraDistance = 1.25f;   // x the camera's distance to the hero (orthographic: x the frame size)
    public const float HeroScale = 0.82f;       // x the prisoner model's size

    public static bool Active => Application.isMobilePlatform || TouchControls.ForceOnDesktop;

    // A calmer, more human gait: he walks a little slower and takes longer steps (wider leg swing), so the
    // feet change fewer times a second instead of pattering.
    public const float MoveSpeed = 0.85f;        // x walk speed (running and crouching follow it)
    public const float Stride = 1.3f;            // x step length in Walk and Run

    public static float HeroScaleNow => Active ? HeroScale : 1f;
    public static float MoveSpeedNow => Active ? MoveSpeed : 1f;
    public static float StrideNow => Active ? Stride : 1f;

    // Called by the follow camera before it records its rest position.
    public static void PullBack(Transform rig, Camera view, Transform target)
    {
        if (!Active || view == null)
            return;
        if (view.orthographic)
        {
            view.orthographicSize *= CameraDistance;
            return;
        }
        if (target == null)
            return;
        // Straight back at the same height: the frame grows mostly downward onto the floor instead of
        // lifting over the ceiling, where the cut-away rooms end.
        Vector3 back = Vector3.ProjectOnPlane(rig.forward, Vector3.up);
        if (back.sqrMagnitude < 1e-4f)
            return;
        back.Normalize();
        float distance = Vector3.Dot(target.position - rig.position, back);
        if (distance > 0f)
            rig.position -= back * (distance * (CameraDistance - 1f));
    }
}
