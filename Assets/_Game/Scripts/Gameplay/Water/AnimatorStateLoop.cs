using UnityEngine;

// TEST ONLY (WaterTest sandbox): keeps an Animator playing one state, restarting it when it ends.
// Optionally lifts the object while playing (ladder climb speed).
[RequireComponent(typeof(Animator))]
public sealed class AnimatorStateLoop : MonoBehaviour
{
    [SerializeField] private string state = "Water_Tread_Loop";
    [SerializeField] private float riseSpeed;
    [SerializeField] private float riseRange = 2.4f;

    private Animator animator;
    private Vector3 start;

    private void Start()
    {
        animator = GetComponent<Animator>();
        animator.applyRootMotion = false;
        start = transform.position;
        animator.Play(state, 0, 0f);
    }

    private void Update()
    {
        var info = animator.GetCurrentAnimatorStateInfo(0);
        if (!info.loop && info.normalizedTime >= 1f)
            animator.Play(state, 0, 0f);
        if (riseSpeed > 0f)
            transform.position = start + Vector3.up * Mathf.Repeat((Time.time * riseSpeed), riseRange);
    }
}
