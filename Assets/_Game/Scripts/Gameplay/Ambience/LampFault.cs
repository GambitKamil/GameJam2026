using UnityEngine;

// A failing lamp: mostly steady, now and then a burst of stutter and a short drop-out. It runs after the
// level's lighting cycle and only scales what the cycle has already set this frame, so the cycle's
// phases and timing stay exactly as they were. Visual only.
[DefaultExecutionOrder(500)]
public sealed class LampFault : MonoBehaviour
{
    [SerializeField] private Light[] lights;
    [SerializeField] private Renderer[] glows;
    [SerializeField] private Vector2 calmSeconds = new Vector2(2.5f, 5.5f);
    [SerializeField] private Vector2 burstSeconds = new Vector2(0.4f, 1.1f);
    [SerializeField, Range(0f, 1f)] private float dipLevel = 0.08f;

    private float[] source;
    private float[] written;
    private float nextBurst;
    private float burstEnd;
    private float nextFlip;
    private bool dipped;

    private void Awake()
    {
        source = new float[lights.Length];
        written = new float[lights.Length];
        for (int i = 0; i < lights.Length; i++)
            source[i] = written[i] = lights[i] != null ? lights[i].intensity : 0f;
        nextBurst = Time.time + Random.Range(calmSeconds.x, calmSeconds.y);
    }

    private void LateUpdate()
    {
        float now = Time.time;
        if (now >= nextBurst)
        {
            burstEnd = now + Random.Range(burstSeconds.x, burstSeconds.y);
            nextBurst = burstEnd + Random.Range(calmSeconds.x, calmSeconds.y);
        }
        if (now < burstEnd)
        {
            if (now >= nextFlip)
            {
                dipped = !dipped;
                nextFlip = now + Random.Range(0.03f, dipped ? 0.09f : 0.16f);
            }
        }
        else
            dipped = false;

        float k = dipped ? dipLevel : 1f;
        for (int i = 0; i < lights.Length; i++)
        {
            Light l = lights[i];
            if (l == null) continue;
            // The cycle may or may not have written this light since our last frame: never scale twice.
            float from = Mathf.Approximately(l.intensity, written[i]) ? source[i] : l.intensity;
            source[i] = from;
            written[i] = l.intensity = from * k;
        }
        foreach (Renderer r in glows)
            if (r != null) r.enabled = !dipped;
    }
}
