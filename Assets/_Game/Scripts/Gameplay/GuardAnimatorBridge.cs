using UnityEngine;

// DRAFT: drives the Blender guard model from the corridor PassagePatrol (walk / idle / look back).
// The patrol keeps moving the root, the torch light and the beam; this only picks the clip.
[RequireComponent(typeof(Animator))]
public sealed class GuardAnimatorBridge : MonoBehaviour
{
    [Tooltip("Ground speed of the Walk clip in m/s at scale 1.")]
    [SerializeField, Min(0.1f)] private float walkClipSpeed = 1.4f;
    [SerializeField, Range(0.05f, 0.5f)] private float blend = 0.2f;

    private Animator animator;
    private PassagePatrol patrol;
    private Vector3 lastPosition;
    private string current;
    private float smoothedSpeed;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        patrol = GetComponentInParent<PassagePatrol>();
        lastPosition = transform.position;
    }

    private void Update()
    {
        if (patrol == null || Time.deltaTime <= 0f)
            return;

        float speed = Mathf.Abs(transform.position.x - lastPosition.x) / Time.deltaTime;
        lastPosition = transform.position;
        smoothedSpeed = Mathf.Lerp(smoothedSpeed, speed, 0.2f);

        string state = patrol.Searching ? "Look_Back_L" : smoothedSpeed > 0.25f ? "Walk" : "Idle";
        if (state != current && animator.HasState(0, Animator.StringToHash(state)))
        {
            animator.CrossFadeInFixedTime(state, blend);
            current = state;
        }
        float scale = Mathf.Max(0.01f, transform.lossyScale.y);
        animator.speed = state == "Walk" ? Mathf.Max(0.3f, smoothedSpeed / (walkClipSpeed * scale)) : 1f;
    }
}
