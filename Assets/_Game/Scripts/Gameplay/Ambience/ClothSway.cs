using UnityEngine;

// Slow sway for things hanging from a line or hook (laundry, pans). The pivot is the hanging point.
// A prisoner walking close by gives it a nudge.
public sealed class ClothSway : MonoBehaviour
{
    [Tooltip("Swing toward / away from the camera, degrees.")]
    [SerializeField, Range(0f, 25f)] private float amplitude = 5f;
    [Tooltip("Side-to-side twist, degrees.")]
    [SerializeField, Range(0f, 15f)] private float twist = 2f;
    [SerializeField, Min(0.05f)] private float speed = 0.55f;
    [SerializeField] private float phase;
    [Tooltip("How far a passing prisoner pushes it (0 = ignore).")]
    [SerializeField, Range(0f, 30f)] private float nudge = 10f;

    private Quaternion rest;
    private float kick;
    private static Transform prisoner;

    private void Awake()
    {
        rest = transform.localRotation;
        if (phase == 0f) phase = Random.value * 10f;
        if (prisoner == null)
        {
            var player = FindFirstObjectByType<SideViewPlayer>();
            if (player != null) prisoner = player.transform;
        }
    }

    private void Update()
    {
        float t = Time.time * speed + phase;
        if (nudge > 0f && prisoner != null)
        {
            Vector3 d = transform.position - prisoner.position;
            if (Mathf.Abs(d.x) < 0.5f && Mathf.Abs(d.z) < 1.6f)
                kick = Mathf.Min(1f, kick + Time.deltaTime * 3f);
        }
        kick = Mathf.MoveTowards(kick, 0f, Time.deltaTime * 0.35f);
        float swing = Mathf.Sin(t) * amplitude + Mathf.Sin(t * 2.7f) * amplitude * 0.25f + Mathf.Sin(t * 1.9f) * nudge * kick;
        float turn = Mathf.Sin(t * 0.8f + 1.3f) * twist;
        transform.localRotation = rest * Quaternion.Euler(swing, turn, swing * 0.15f);
    }
}
