using UnityEngine;

// A searchlight left combing an area on its own (street posts, the far blocks).
public sealed class IdleSweep : MonoBehaviour
{
    [SerializeField] private Searchlight lamp;
    [SerializeField] private Vector3 centre;
    [SerializeField] private Vector3 reach = new Vector3(8f, 0f, 3f);
    [SerializeField] private float period = 9f;

    public bool Paused { get; set; }

    public void Configure(Searchlight s, Vector3 c, Vector3 r, float seconds)
    {
        lamp = s; centre = c; reach = r; period = seconds;
    }

    private void Update()
    {
        if (Paused || lamp == null) return;
        float t = Time.time / period * Mathf.PI * 2f;
        lamp.AimAt(centre + new Vector3(Mathf.Sin(t) * reach.x, Mathf.Sin(t * 0.7f) * reach.y, Mathf.Cos(t * 1.3f) * reach.z), 0.6f);
    }
}
