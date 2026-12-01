using UnityEngine;

// The one place gameplay reads input from. Keyboard and mouse work as before; on a phone the on-screen
// TouchControls feed the same keys and axes, so no gameplay script needs to know which one is in use.
//   Hold left / right half  -> Horizontal axis (double-tap and hold = LeftShift, run)
//   Swipe up / down          -> Space (jump) / LeftControl (crouch); Vertical axis while swimming
//   Tap a thing              -> walk there, then E.  Buttons: Q, F, pause (Escape), R (restart)
// The pointer (aiming bread and the sheet rope) is the first finger that did not land on a button.
public static class GameInput
{
    private static int aimFrame = -10;

    // Called every frame by a script that is waiting for a pointer aim (bread throw, sheet rope):
    // on a phone, touches then aim instead of walking.
    public static void RequestAim() => aimFrame = Time.frameCount;

    public static bool AimWanted => Time.frameCount - aimFrame <= 1;

    // Called every frame by a script while the prisoner can use something (E): on a phone a tap on that
    // thing (its renderers, or the given point and radius) presses E; a tap anywhere else does nothing.
    public static void OfferUse(Transform target)
    {
        if (target != null) TouchControls.OfferUse(target, target.position, 0f);
    }

    public static void OfferUse(Vector3 point, float radius) => TouchControls.OfferUse(null, point, radius);

    public static bool GetKey(KeyCode key) => Input.GetKey(key) || TouchControls.Held(key);

    public static bool GetKeyDown(KeyCode key) => Input.GetKeyDown(key) || TouchControls.Down(key);

    public static bool GetKeyUp(KeyCode key) => Input.GetKeyUp(key) || TouchControls.Up(key);

    public static float GetAxisRaw(string axis)
    {
        float keys = Input.GetAxisRaw(axis);
        return keys != 0f ? keys : TouchControls.Axis(axis);
    }

    public static float GetAxis(string axis)
    {
        float keys = Input.GetAxis(axis);
        return keys != 0f ? keys : TouchControls.Axis(axis);
    }

    public static bool GetMouseButtonDown(int button) =>
        TouchControls.OwnsPointer ? button == 0 && TouchControls.PointerDown : Input.GetMouseButtonDown(button);

    public static bool GetMouseButton(int button) =>
        TouchControls.OwnsPointer ? button == 0 && TouchControls.PointerHeld : Input.GetMouseButton(button);

    public static bool GetMouseButtonUp(int button) =>
        TouchControls.OwnsPointer ? button == 0 && TouchControls.PointerUp : Input.GetMouseButtonUp(button);

    public static Vector3 mousePosition =>
        TouchControls.OwnsPointer ? (Vector3)TouchControls.PointerPosition : Input.mousePosition;
}
