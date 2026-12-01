using UnityEngine;

[DefaultExecutionOrder(200)]
public sealed class SideViewCamera : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField, Min(0.01f)] private float smoothTime = 0.22f;
    [SerializeField] private bool constrainHorizontalPosition;
    [SerializeField] private Vector2 horizontalLimits = new Vector2(-0.7f, 0.7f);

    [SerializeField] private float horizontalOffset;
    [SerializeField, Min(0f)] private float lookAhead;
    [Tooltip("Look-ahead grows with speed: full at this speed, a part of it while standing.")]
    [SerializeField, Min(0.1f)] private float lookAheadFullSpeed = 2.6f;
    [SerializeField, Range(0f, 1f)] private float lookAheadAtRest = 0.4f;
    [Tooltip("How slowly the look-ahead swings when the hero turns or stops, seconds.")]
    [SerializeField, Min(0.01f)] private float lookAheadEase = 0.55f;

    [Header("Weight")]
    [Tooltip("Camera drop (m) per m/s of fall speed when the hero lands hard.")]
    [SerializeField, Range(0f, 0.04f)] private float landingKick = 0.014f;
    [SerializeField, Range(0f, 0.3f)] private float maxLandingKick = 0.12f;
    [Tooltip("Slow handheld drift amplitude, metres (0 = locked off).")]
    [SerializeField, Range(0f, 0.08f)] private float drift = 0.018f;
    [SerializeField, Range(0.02f, 1f)] private float driftRate = 0.16f;

    [Tooltip("Also follow the target vertically (lifts, ramps). Off keeps the original fixed height.")]
    [SerializeField] private bool followHeight;
    [SerializeField, Min(0.01f)] private float heightSmoothTime = 0.45f;

    [Tooltip("Keep the whole frame inside the level box, whatever the window shape: no void past the end walls.")]
    [SerializeField] private bool keepFrameInside;
    [Tooltip("World X of the level's left and right ends.")]
    [SerializeField] private Vector2 frameLimits = new Vector2(-8.4f, 8.4f);
    [Tooltip("World Z of the back wall and of the front edge of the floor: the frame is checked on both.")]
    [SerializeField] private Vector2 frameDepths = new Vector2(2.1f, -2.2f);

    [SerializeField] private Transform framingSubject;
    [SerializeField, Range(0f, 1f)] private float depthFollow;

    private Camera view;
    private float baseOrthographicSize;
    private float zoomVelocity;
    private bool usesSubjectFraming;
    private float horizontalVelocity;
    private float direction = 1f;
    private Rigidbody targetBody;
    private float baseDepth;
    private float depthVelocity;
    private float heightOffset;
    private float heightVelocity;
    private float baseHeight;
    private Vector3 appliedShake;
    private float lookAheadOffset;
    private float lookAheadOffsetVelocity;
    private float kick;
    private float kickVelocity;
    private PrisonerWeight weight;

    // Runtime controls used by scripted sequences (the sewer under the laundry).
    public bool FollowHeight { get => followHeight; set => followHeight = value; }
    public float HeightSmoothTime { get => heightSmoothTime; set => heightSmoothTime = Mathf.Max(0.01f, value); }
    public Vector2 HorizontalLimits { get => horizontalLimits; set => horizontalLimits = value; }
    // The frame-inside-the-level check; scripted camera modes (the sewer) can switch it off.
    public bool KeepFrameInsideLevel { get => keepFrameInside; set => keepFrameInside = value; }
    public float HeightOffset { get => heightOffset; set => heightOffset = value; }
    public float BaseHeight => baseHeight;
    // Added on top of the follow position each frame (camera shake).
    public Vector3 Shake { get; set; }
    // Live tuning (feel gym panel).
    internal float SmoothTime { get => smoothTime; set => smoothTime = Mathf.Max(0.01f, value); }
    internal float LookAhead { get => lookAhead; set => lookAhead = Mathf.Max(0f, value); }
    internal float LookAheadEase { get => lookAheadEase; set => lookAheadEase = Mathf.Max(0.01f, value); }
    internal float LandingKick { get => landingKick; set => landingKick = value; }
    internal float Drift { get => drift; set => drift = value; }

    private void Awake()
    {
        view = GetComponent<Camera>();
        PhoneView.PullBack(transform, view, target);
        if (target != null)
        {
            targetBody = target.GetComponent<Rigidbody>();
            heightOffset = transform.position.y - target.position.y;
            weight = target.GetComponentInChildren<PrisonerWeight>(true);
        }
        lookAheadOffset = lookAhead * lookAheadAtRest;
        baseDepth = transform.position.z;
        baseHeight = transform.position.y;
        if (view == null)
            return;
        baseOrthographicSize = view.orthographicSize;
        usesSubjectFraming = target != null && framingSubject != null && view.orthographic;
        if (usesSubjectFraming)
        {
            Vector3 position = transform.position;
            position.x = FramingX(position.x, out float size);
            transform.position = position;
            view.orthographicSize = size;
        }
    }

    private void OnEnable()
    {
        if (weight != null)
            weight.Landed += OnLanded;
    }

    private void OnDisable()
    {
        if (weight != null)
            weight.Landed -= OnLanded;
    }

    // A downward kick into a damped spring: the frame settles with the body.
    private void OnLanded(float fallSpeed)
    {
        kickVelocity -= Mathf.Min(maxLandingKick, fallSpeed * landingKick) * 14f;
    }

    public void StopFramingSubject()
    {
        framingSubject = null;
    }

    private void LateUpdate()
    {
        if (target == null || Time.deltaTime <= 0f)
            return;

        transform.position -= appliedShake;
        appliedShake = Vector3.zero;

        float speedX = targetBody != null && !targetBody.isKinematic ? targetBody.linearVelocity.x : 0f;
        if (lookAhead > 0f && Mathf.Abs(speedX) > 0.15f)
            direction = Mathf.Sign(speedX);

        // Lead the hero by more the faster he goes; swing over slowly on a turn instead of whipping across.
        float speed01 = Mathf.Clamp01(Mathf.Abs(speedX) / lookAheadFullSpeed);
        float wantedLead = lookAhead * direction * Mathf.Lerp(lookAheadAtRest, 1f, speed01);
        lookAheadOffset = Mathf.SmoothDamp(lookAheadOffset, wantedLead, ref lookAheadOffsetVelocity, lookAheadEase);
        float targetX = target.position.x + lookAheadOffset;
        if (constrainHorizontalPosition)
            targetX = Mathf.Clamp(targetX, horizontalLimits.x, horizontalLimits.y);
        targetX += horizontalOffset;
        if (usesSubjectFraming)
        {
            targetX = FramingX(targetX, out float size);
            view.orthographicSize = Mathf.SmoothDamp(view.orthographicSize, size, ref zoomVelocity, smoothTime);
        }
        Vector3 position = transform.position;
        position.x = Mathf.SmoothDamp(
            position.x, targetX, ref horizontalVelocity, smoothTime);
        if (followHeight)
            position.y = Mathf.SmoothDamp(position.y, target.position.y + heightOffset,
                ref heightVelocity, heightSmoothTime);
        else if (Mathf.Abs(position.y - baseHeight) > 0.001f)
            position.y = Mathf.SmoothDamp(position.y, baseHeight, ref heightVelocity, heightSmoothTime);
        if (depthFollow > 0f)
            position.z = Mathf.SmoothDamp(position.z, baseDepth + target.position.z * depthFollow,
                ref depthVelocity, smoothTime);
        if (keepFrameInside && view != null)
            position.x = KeepTargetInFrame(position, KeepFrameInside(position));
        // Landing kick: critically-soft spring back to rest.
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        kickVelocity += (-kick * 90f - kickVelocity * 11f) * dt;
        kick += kickVelocity * dt;
        Vector3 sway = Vector3.zero;
        if (drift > 0f)
        {
            float t = Time.time * driftRate;
            sway = new Vector3(Mathf.PerlinNoise(t, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, t) - 0.5f, 0f) * (2f * drift);
        }
        appliedShake = Shake + Vector3.up * kick + sway;
        transform.position = position + appliedShake;
    }

    // The level bounds never push the hero himself out of the picture: where the room is narrower than the
    // frame at his depth, a sliver of the end is the lesser evil.
    private float KeepTargetInFrame(Vector3 position, float clampedX)
    {
        if (target == null || Mathf.Approximately(clampedX, position.x))
            return clampedX;
        const float margin = 0.1f;
        Vector3 saved = transform.position;
        Vector3 point = target.position + Vector3.up * 0.9f;
        transform.position = new Vector3(clampedX, position.y, position.z);
        float at = view.WorldToViewportPoint(point).x;
        transform.position = new Vector3(clampedX + 1f, position.y, position.z);
        float slope = view.WorldToViewportPoint(point).x - at;   // viewport change per metre of camera
        transform.position = saved;
        if (Mathf.Abs(slope) < 1e-4f)
            return clampedX;
        if (at < margin)
            return clampedX + (margin - at) / slope;
        if (at > 1f - margin)
            return clampedX + (1f - margin - at) / slope;
        return clampedX;
    }

    // Where the four frame corners meet the back wall and the front of the floor; shift the camera (and,
    // for an orthographic frame wider than the level, shrink it) so none of them falls past the end walls.
    private float KeepFrameInside(Vector3 position)
    {
        Vector3 saved = transform.position;
        transform.position = position;
        float lo = float.PositiveInfinity, hi = float.NegativeInfinity;
        for (int corner = 0; corner < 4; corner++)
        {
            Ray ray = view.ViewportPointToRay(new Vector3(corner & 1, corner >> 1, 0f));
            if (Mathf.Abs(ray.direction.z) < 1e-4f)
                continue;
            for (int plane = 0; plane < 2; plane++)
            {
                float z = plane == 0 ? frameDepths.x : frameDepths.y;
                float t = (z - ray.origin.z) / ray.direction.z;
                if (t <= 0f)
                    continue;
                float x = ray.origin.x + ray.direction.x * t;
                lo = Mathf.Min(lo, x);
                hi = Mathf.Max(hi, x);
            }
        }
        transform.position = saved;
        if (lo > hi)
            return position.x;

        float room = frameLimits.y - frameLimits.x;
        float span = hi - lo;
        if (span > room && view.orthographic)
        {
            view.orthographicSize *= room / span * 0.995f;
            float middle = (lo + hi) * 0.5f;
            return position.x + (frameLimits.x + frameLimits.y) * 0.5f - middle;
        }
        if (span >= room)
            return position.x + (frameLimits.x + frameLimits.y) * 0.5f - (lo + hi) * 0.5f;
        if (lo < frameLimits.x)
            return position.x + frameLimits.x - lo;
        if (hi > frameLimits.y)
            return position.x + frameLimits.y - hi;
        return position.x;
    }

    private float FramingX(float x, out float size)
    {
        size = baseOrthographicSize;
        if (framingSubject == null)
            return x;

        Vector3 center = transform.position;
        center.x = x;
        Vector3 right = transform.right;
        float playerX = Vector3.Dot(target.position - center, right);
        float subjectX = Vector3.Dot(framingSubject.position - center, right);
        float left = Mathf.Min(playerX, subjectX);
        float far = Mathf.Max(playerX, subjectX);
        float aspect = Mathf.Max(view.aspect, 0.1f);
        const float margin = 0.88f;
        size = Mathf.Max(size, ((far - left) * 0.5f + margin) / aspect);
        float usable = size * aspect - margin;
        float shift = Mathf.Clamp(0f, far - usable, left + usable);
        return x + shift / right.x;
    }
}
