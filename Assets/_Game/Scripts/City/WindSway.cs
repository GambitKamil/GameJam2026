using UnityEngine;

// Small ambient motion for the city (cables, curtains, plants, signs, lamps). Each component is cheap and
// self-contained; they stop when their renderer is off screen.

// Sways a transform around a local axis with layered noise (wind on cables, curtains, plants, signs).
public sealed class WindSway : MonoBehaviour
{
    [SerializeField] private Vector3 axis = Vector3.right;
    [SerializeField] private float degrees = 4f;
    [SerializeField] private float speed = 0.6f;
    [SerializeField] private Renderer visibleCheck;

    private Quaternion rest;
    private float seed;

    public void Configure(Vector3 localAxis, float amplitude, float rate)
    {
        axis = localAxis;
        degrees = amplitude;
        speed = rate;
    }

    private void Awake()
    {
        rest = transform.localRotation;
        seed = Random.value * 100f;
        if (visibleCheck == null) visibleCheck = GetComponentInChildren<Renderer>();
    }

    private void Update()
    {
        if (visibleCheck != null && !visibleCheck.isVisible) return;
        float t = Time.time * speed + seed;
        float gust = Mathf.PerlinNoise(t * 0.35f, seed) * 1.4f;
        float a = (Mathf.Sin(t * 2.1f) * 0.6f + (Mathf.PerlinNoise(t, seed * 0.5f) - 0.5f) * 1.6f) * degrees * gust;
        transform.localRotation = rest * Quaternion.AngleAxis(a, axis);
    }
}
