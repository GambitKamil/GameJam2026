using UnityEngine;

// Small, slow camera accents on top of the side-view follow camera: a little closer at the locked door,
// a drift towards the door as the guard comes in, a lean on the bunk while hiding, close in for the
// struggle, then back. It never takes the camera over: a zoom (field of view) and an offset added through
// SideViewCamera.Shake, eased, plus an optional short shake. The 2.5D framing stays the follow camera's.
[DefaultExecutionOrder(150)]
public sealed class CellCameraDirector : MonoBehaviour
{
    [SerializeField] private Camera view;
    [SerializeField] private SideViewCamera follow;
    [SerializeField, Min(0.1f)] private float ease = 0.9f;
    [Tooltip("Offsets are limited so important things never leave the frame on any iPhone aspect.")]
    [SerializeField, Min(0f)] private float maxOffset = 4.5f;

    private float baseFov;
    private float zoom = 1f, zoomTarget = 1f, zoomVelocity;
    private Vector3 offset, offsetTarget, offsetVelocity;
    private float shakeAmount, shakeUntil;
    private float holdEase;

    private void Awake()
    {
        if (view == null) view = Camera.main;
        if (follow == null && view != null) follow = view.GetComponent<SideViewCamera>();
        if (view != null) baseFov = view.fieldOfView;
        holdEase = ease;
    }

    // zoom < 1 moves in (0.85 = 15% closer); offset in world metres from the follow position.
    public void Frame(float zoomFactor, Vector3 worldOffset, float seconds = -1f)
    {
        zoomTarget = Mathf.Clamp(zoomFactor, 0.6f, 1.2f);
        offsetTarget = Vector3.ClampMagnitude(worldOffset, maxOffset);
        ease = seconds > 0f ? seconds : holdEase;
    }

    // Frames a world point: the offset that brings it towards the frame centre, limited.
    public void Look(Vector3 point, Vector3 from, float zoomFactor, float seconds = -1f, float share = 0.5f)
    {
        Vector3 d = (point - from) * share;
        d.z = 0f;
        Frame(zoomFactor, d, seconds);
    }

    public void Release(float seconds = -1f) => Frame(1f, Vector3.zero, seconds);

    public void Shake(float amount, float seconds)
    {
        shakeAmount = amount;
        shakeUntil = Time.time + seconds;
    }

    private void Update()
    {
        if (view == null || follow == null || Time.deltaTime <= 0f)
            return;
        zoom = Mathf.SmoothDamp(zoom, zoomTarget, ref zoomVelocity, ease * 0.5f);
        offset = Vector3.SmoothDamp(offset, offsetTarget, ref offsetVelocity, ease * 0.5f);
        Vector3 shake = Vector3.zero;
        if (Time.time < shakeUntil)
        {
            float k = (shakeUntil - Time.time) * 4f;
            float a = shakeAmount * Mathf.Clamp01(k);
            shake = new Vector3(Mathf.PerlinNoise(Time.time * 23f, 0.1f) - 0.5f, Mathf.PerlinNoise(0.7f, Time.time * 21f) - 0.5f, 0f) * (2f * a);
        }
        follow.Shake = offset + shake;
        view.fieldOfView = baseFov * zoom;
    }

    private void OnDisable()
    {
        if (follow != null) follow.Shake = Vector3.zero;
        if (view != null && baseFov > 0f) view.fieldOfView = baseFov;
    }
}
