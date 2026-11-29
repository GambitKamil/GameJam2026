using UnityEngine;

// Crates, barrels and planks riding the surface: they rise with the water, bob and drift a little.
// Their colliders are kinematic so the prisoner has to dive under them.
public sealed class FloatingObjectController : MonoBehaviour
{
    [SerializeField] private WaterController water;
    [Tooltip("How far the object's pivot sits below the surface.")]
    [SerializeField] private float draft = 0.18f;
    [SerializeField, Min(0f)] private float bob = 0.05f;
    [SerializeField, Min(0f)] private float roll = 4f;
    [SerializeField, Min(0f)] private float drift = 0.25f;
    [Tooltip("Lowest point the object can sit at (resting on something when the water is low).")]
    [SerializeField] private float restY = -100f;

    private Vector3 start;
    private Quaternion startRotation;
    private float seed;

    private void Awake()
    {
        start = transform.position;
        startRotation = transform.rotation;
        seed = Random.value * 10f;
        var body = GetComponent<Rigidbody>();
        if (body != null) body.isKinematic = true;
    }

    public void ResetPose()
    {
        transform.SetPositionAndRotation(start, startRotation);
    }

    private void LateUpdate()
    {
        float t = Time.time + seed;
        float y = Mathf.Max(restY, water.Level - draft + Mathf.Sin(t * 1.3f) * bob);
        bool floating = y > restY + 0.01f;
        float x = start.x + (floating ? Mathf.Sin(t * 0.21f) * drift : 0f);
        transform.position = new Vector3(x, y, start.z);
        transform.rotation = startRotation * (floating
            ? Quaternion.Euler(Mathf.Sin(t * 0.9f) * roll * 0.5f, 0f, Mathf.Sin(t * 1.1f) * roll)
            : Quaternion.identity);
    }
}
