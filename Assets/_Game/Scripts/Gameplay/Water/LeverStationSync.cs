using UnityEngine;

// TEST ONLY (WaterTest sandbox): scrubs the two-hand lever's "Throw" take in step with the prisoner's
// PullLever_TwoHands state (both are 124 frames long) and turns the signal lamp green once it slams over.
[RequireComponent(typeof(Animator))]
public sealed class LeverStationSync : MonoBehaviour
{
    [SerializeField] private string state = "PullLever_TwoHands";
    [SerializeField] private Animation lever;
    [SerializeField] private string take = "Throw";
    [SerializeField] private Renderer lamp;
    [SerializeField] private float switchFrame = 52f;
    [SerializeField] private float clipFrames = 124f;
    [SerializeField] private Color offColor = new Color(1f, 0.08f, 0.04f);
    [SerializeField] private Color onColor = new Color(0.15f, 1f, 0.25f);

    private Animator animator;
    private MaterialPropertyBlock block;

    private void LateUpdate()
    {
        if (animator == null) animator = GetComponent<Animator>();
        if (block == null) block = new MaterialPropertyBlock();
        var info = animator.GetCurrentAnimatorStateInfo(0);
        if (!info.IsName(state) || lever == null)
            return;
        float t = Mathf.Clamp01(info.normalizedTime);
        AnimationState clip = lever[take];
        if (clip != null)
        {
            clip.enabled = true;
            clip.weight = 1f;
            clip.time = t * clip.length;
            lever.Sample();
            clip.enabled = false;
        }
        if (lamp != null)
        {
            Color c = t * clipFrames >= switchFrame ? onColor : offColor;
            lamp.GetPropertyBlock(block);
            block.SetColor("_Color", c);
            block.SetColor("_EmissionColor", c * 2f);
            lamp.SetPropertyBlock(block);
        }
    }
}
