using System;
using UnityEngine;

// The city's 2.5D camera. It keeps the game's side view but its framing changes along the route: tight in
// the alley, pulled far back on the street so the patrol truck and the city's height read, wide on the roofs.
// Framings are keyed by the hero's X and blended smoothly; scripted moments can lean the frame towards
// something (the truck), hold a framing of their own and shake it. On iPhone everything is pulled back by
// PhoneView.CameraDistance like the other levels.
[DefaultExecutionOrder(200)]
public sealed class CityCamera : MonoBehaviour
{
    [Serializable]
    public struct Framing
    {
        [Tooltip("This framing applies from this hero X onwards (until the next one).")]
        public float fromX;
        [Tooltip("Camera distance in front of the gameplay lane (z = 0), metres.")]
        public float distance;
        [Tooltip("Camera height above the hero's ground, metres.")]
        public float height;
        [Tooltip("Height of the aim point above the hero's feet.")]
        public float lookHeight;
        [Tooltip("Aim point depth: > 0 looks a little into the scene, which shows the street's depth.")]
        public float lookDepth;
        public float fov;
        [Tooltip("How far the frame leads the hero in his direction of travel.")]
        public float lead;
        [Tooltip("0 = keep the framing's own height; 1 = follow the hero's height fully (roofs, lift).")]
        public float followHeight;
        [Tooltip("Only used while the hero is at least this high (roofs over the rooms below share their X).")]
        public float minY;
        [Tooltip("And at most this high (0 = no limit): close shots on the ground that must not catch him up a ladder.")]
        public float maxY;
    }

    [SerializeField] private Transform target;
    [SerializeField] private Framing[] framings = Array.Empty<Framing>();
    [SerializeField, Min(0.1f)] private float blendMetres = 6f;
    [SerializeField, Min(0.01f)] private float followTime = 0.35f;
    [SerializeField, Min(0.01f)] private float framingTime = 1.6f;
    [SerializeField] private float groundY;
    [SerializeField, Range(0f, 0.1f)] private float drift = 0.02f;

    public static CityCamera Instance { get; private set; }
    public Camera View { get; private set; }
    public Transform Target => target;

    // Extra offset this frame (shakes from scripts).
    public Vector3 Shake { get; set; }

    private Framing current;
    private Framing velocity;
    private Vector3 focusPoint;
    private float focusWeight, focusTarget, focusVelocity;
    private bool holding;
    private Framing held;
    private float holdBlend = 1f;
    private float lookX, lookXVelocity;
    private float leadDir = 1f;
    private float shakeAmount, shakeTime;
    private Rigidbody targetBody;
    private float phone = 1f;

    private void Awake()
    {
        Instance = this;
        View = GetComponent<Camera>();
        if (target != null) targetBody = target.GetComponent<Rigidbody>();
        phone = PhoneView.Active ? PhoneView.CameraDistance : 1f;
        current = Evaluate(target != null ? target.position.x : 0f);
        lookX = target != null ? target.position.x : 0f;
        Apply(1f);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // Lean the frame towards a world point (weight 0..1 of the way from the hero to it).
    public void Focus(Vector3 point, float weight)
    {
        focusPoint = point;
        focusTarget = Mathf.Clamp01(weight);
    }

    public void ReleaseFocus() => focusTarget = 0f;

    // Take over the framing (a cinematic beat); blendSeconds sets how gently it moves there.
    public void Hold(Framing framing, float blendSeconds)
    {
        held = framing;
        if (!holding) current.fromX = lookX;
        holding = true;
        holdBlend = Mathf.Max(0.05f, blendSeconds);
    }

    public void ReleaseHold(float blendSeconds = 1.6f)
    {
        holding = false;
        holdBlend = Mathf.Max(0.05f, blendSeconds);
    }

    public void Punch(float amount, float seconds)
    {
        shakeAmount = Mathf.Max(shakeAmount, amount);
        shakeTime = Mathf.Max(shakeTime, seconds);
    }

    public Framing Evaluate(float x) => Evaluate(x, target != null ? target.position.y : 0f);

    public Framing Evaluate(float x, float y)
    {
        if (framings.Length == 0)
            return new Framing { distance = 14f, height = 3f, lookHeight = 1.2f, fov = 30f, lead = 1.5f };
        // The framings that apply at this height, in route order.
        int a = -1, b = -1;
        for (int i = 0; i < framings.Length; i++)
        {
            if (y < framings[i].minY || (framings[i].maxY != 0f && y > framings[i].maxY)) continue;
            if (framings[i].fromX <= x) a = i;
            else if (b < 0) { b = i; }
        }
        if (a < 0) a = b >= 0 ? b : 0;
        Framing fa = framings[a];
        if (b < 0 || b <= a) return fa;
        Framing fb = framings[b];
        float t = Mathf.InverseLerp(fb.fromX - blendMetres, fb.fromX, x);
        return Lerp(fa, fb, Mathf.SmoothStep(0f, 1f, t));
    }

    private static Framing Lerp(Framing a, Framing b, float t) => new Framing
    {
        fromX = Mathf.Lerp(a.fromX, b.fromX, t),
        distance = Mathf.Lerp(a.distance, b.distance, t),
        height = Mathf.Lerp(a.height, b.height, t),
        lookHeight = Mathf.Lerp(a.lookHeight, b.lookHeight, t),
        lookDepth = Mathf.Lerp(a.lookDepth, b.lookDepth, t),
        fov = Mathf.Lerp(a.fov, b.fov, t),
        lead = Mathf.Lerp(a.lead, b.lead, t),
        followHeight = Mathf.Lerp(a.followHeight, b.followHeight, t),
        minY = a.minY,
        maxY = a.maxY,
    };

    private void LateUpdate()
    {
        if (target == null || Time.deltaTime <= 0f) return;
        float dt = Time.deltaTime;
        Framing want = holding ? held : Evaluate(target.position.x);
        float time = holding || !holding && holdBlend > framingTime ? holdBlend : framingTime;
        current.distance = Mathf.SmoothDamp(current.distance, want.distance, ref velocity.distance, time);
        current.height = Mathf.SmoothDamp(current.height, want.height, ref velocity.height, time);
        current.lookHeight = Mathf.SmoothDamp(current.lookHeight, want.lookHeight, ref velocity.lookHeight, time);
        current.lookDepth = Mathf.SmoothDamp(current.lookDepth, want.lookDepth, ref velocity.lookDepth, time);
        current.fov = Mathf.SmoothDamp(current.fov, want.fov, ref velocity.fov, time);
        current.lead = Mathf.SmoothDamp(current.lead, want.lead, ref velocity.lead, time);
        current.followHeight = Mathf.SmoothDamp(current.followHeight, want.followHeight, ref velocity.followHeight, time);
        current.fromX = holding ? Mathf.SmoothDamp(current.fromX, want.fromX, ref velocity.fromX, time) : current.fromX;
        if (!holding) holdBlend = Mathf.MoveTowards(holdBlend, framingTime, dt * 0.5f);
        focusWeight = Mathf.SmoothDamp(focusWeight, focusTarget, ref focusVelocity, 0.9f);
        Apply(dt);
    }

    private void Apply(float dt)
    {
        if (target == null) return;
        float speed = targetBody != null && !targetBody.isKinematic ? targetBody.linearVelocity.x : 0f;
        if (Mathf.Abs(speed) > 0.3f) leadDir = Mathf.Sign(speed);
        float heroX = target.position.x;
        float wantX = holding ? current.fromX : heroX + current.lead * leadDir;
        if (focusWeight > 0.001f)
            wantX = Mathf.Lerp(wantX, focusPoint.x, focusWeight);
        lookX = dt >= 1f ? wantX : Mathf.SmoothDamp(lookX, wantX, ref lookXVelocity, followTime * 2.2f);

        float baseY = Mathf.Lerp(groundY, target.position.y - 0.0f, current.followHeight);
        if (focusWeight > 0.001f)
            baseY = Mathf.Lerp(baseY, Mathf.Min(baseY + 2f, focusPoint.y), focusWeight * 0.3f);
        float distance = current.distance * phone;
        Vector3 aim = new Vector3(lookX, baseY + current.lookHeight, current.lookDepth);
        Vector3 eye = new Vector3(lookX, baseY + current.height * Mathf.Lerp(1f, phone, 0.6f), -distance);

        // Handheld drift and shakes.
        float t = Time.time;
        Vector3 wobble = new Vector3(Mathf.PerlinNoise(t * 0.17f, 3.1f) - 0.5f, Mathf.PerlinNoise(7.7f, t * 0.13f) - 0.5f, 0f) * drift * 2f;
        Vector3 shake = Shake;
        if (shakeTime > 0f)
        {
            shakeTime -= dt;
            float k = shakeAmount * Mathf.Clamp01(shakeTime * 2.5f);
            shake += new Vector3(Mathf.PerlinNoise(t * 23f, 1.3f) - 0.5f, Mathf.PerlinNoise(5.1f, t * 21f) - 0.5f, 0f) * k * 2f;
            if (shakeTime <= 0f) shakeAmount = 0f;
        }
        transform.position = eye + wobble + shake;
        transform.rotation = Quaternion.LookRotation(aim + wobble * 0.5f - eye, Vector3.up);
        if (View != null) View.fieldOfView = current.fov;
    }
}
