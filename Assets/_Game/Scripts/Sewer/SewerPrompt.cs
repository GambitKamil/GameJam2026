using UnityEngine;

// One key prompt at a time for the sewer. Interactables call Offer() from Update while the prisoner
// is in reach; LateUpdate shows the highest-priority offer of the frame on the HUD.
[DefaultExecutionOrder(400)]
public sealed class SewerPrompt : MonoBehaviour
{
    [SerializeField] private VentilationHud hud;

    private static string offered = string.Empty;
    private static int offeredPriority = int.MinValue;
    private static int offeredFrame = -1;

    public static VentilationHud Hud { get; private set; }

    public static void Offer(string text, int priority = 0)
    {
        if (offeredFrame == Time.frameCount && priority < offeredPriority) return;
        offered = text;
        offeredPriority = priority;
        offeredFrame = Time.frameCount;
    }

    private void Awake() => Hud = hud;

    private void OnDestroy()
    {
        if (Hud == hud) Hud = null;
    }

    private void LateUpdate()
    {
        if (hud == null) return;
        hud.SetHint(offeredFrame == Time.frameCount ? offered : string.Empty);
    }
}
