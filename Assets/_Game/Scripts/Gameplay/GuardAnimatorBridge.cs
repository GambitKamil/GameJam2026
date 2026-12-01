using UnityEngine;

// Drives the Blender guard model from the corridor PassagePatrol (walk / run / strike / idle / look back).
// The patrol keeps moving the root, the torch light and the beam; this only picks the clip.
[RequireComponent(typeof(Animator))]
public sealed class GuardAnimatorBridge : MonoBehaviour
{
    [Tooltip("Ground speed of the Walk clip in m/s at scale 1.")]
    [SerializeField, Min(0.1f)] private float walkClipSpeed = 1.4f;
    [Tooltip("Ground speed of the Run clip in m/s at scale 1.")]
    [SerializeField, Min(0.1f)] private float runClipSpeed = 4.2f;
    [SerializeField, Min(0.1f)] private float runFrom = 2.6f;
    [SerializeField, Range(0.05f, 0.5f)] private float blend = 0.2f;

    private Animator animator;
    private PassagePatrol patrol;
    private Vector3 lastPosition;
    private string current;
    private float smoothedSpeed;
    private int strikes;
    [Header("Kick (procedural, on the right leg)")]
    [SerializeField, Min(0.1f)] private float kickSeconds = 0.5f;
    [SerializeField] private float kickBack = 30f;
    [SerializeField] private float kickForward = 75f;
    private int kicks;
    private float kickClock = 99f;
    private Transform hip, knee;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        patrol = GetComponentInParent<PassagePatrol>();
        lastPosition = transform.position;
        hip = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        knee = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
    }

    private void Update()
    {
        if (patrol == null || Time.deltaTime <= 0f)
            return;

        float speed = Mathf.Abs(transform.position.x - lastPosition.x) / Time.deltaTime;
        lastPosition = transform.position;
        smoothedSpeed = Mathf.Lerp(smoothedSpeed, speed, 0.2f);

        if (patrol.Kicks != kicks)
        {
            kicks = patrol.Kicks;
            kickClock = 0f;
        }
        kickClock += Time.deltaTime;

        string state = patrol.Kicking ? "Idle"
            : patrol.Striking ? "Strike"
            : patrol.Searching ? "Look_Back_L"
            : patrol.Chasing && smoothedSpeed > runFrom ? "Run"
            : smoothedSpeed > 0.25f ? "Walk" : "Idle";
        // Every new blow restarts the swing from its wind-up.
        if (state == "Strike" && patrol.Strikes != strikes && animator.HasState(0, Animator.StringToHash(state)))
        {
            strikes = patrol.Strikes;
            animator.CrossFadeInFixedTime(state, 0.08f, 0, 0.3f);   // from the wind-up: the blow lands ~0.4 s later
            current = state;
        }
        else if (state != current && animator.HasState(0, Animator.StringToHash(state)))
        {
            animator.CrossFadeInFixedTime(state, blend);
            current = state;
        }
        float scale = Mathf.Max(0.01f, transform.lossyScale.y);
        animator.speed = state == "Walk" ? Mathf.Max(0.3f, smoothedSpeed / (walkClipSpeed * scale))
            : state == "Run" ? Mathf.Max(0.6f, smoothedSpeed / (runClipSpeed * scale))
            : state == "Strike" ? 1.35f : 1f;
    }

    // After the Animator: wind the leg back, drive it forward and down into the body, bring it home.
    private void LateUpdate()
    {
        if (patrol == null || !patrol.Kicking || hip == null || kickClock > kickSeconds)
            return;
        float t = kickClock / kickSeconds;
        float swing = t < 0.35f ? -kickBack * Mathf.Sin(t / 0.35f * Mathf.PI * 0.5f)
            : t < 0.55f ? Mathf.Lerp(-kickBack, kickForward, Mathf.SmoothStep(0f, 1f, (t - 0.35f) / 0.2f))
            : kickForward * (1f - Mathf.SmoothStep(0f, 1f, (t - 0.55f) / 0.45f));
        Vector3 axis = transform.right;
        hip.rotation = Quaternion.AngleAxis(-swing, axis) * hip.rotation;
        if (knee != null)
        {
            // The knee folds on the wind-up and snaps straight on the kick.
            float bend = t < 0.45f ? 55f * Mathf.Sin(t / 0.45f * Mathf.PI * 0.5f) : 55f * (1f - Mathf.SmoothStep(0f, 1f, (t - 0.45f) / 0.12f));
            knee.rotation = Quaternion.AngleAxis(bend, axis) * knee.rotation;
        }
    }
}
