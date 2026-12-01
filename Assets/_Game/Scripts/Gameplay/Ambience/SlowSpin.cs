using UnityEngine;

// Background machinery: turns a fan rotor around its local forward axis. Visual only.
public sealed class SlowSpin : MonoBehaviour
{
    [SerializeField] private float degreesPerSecond = 40f;
    [SerializeField] private float wobble = 0.08f;     // slight speed change, the motor labours
    [SerializeField] private float wobbleRate = 0.3f;

    private float seed;

    private void Awake() => seed = Random.value * 10f;

    private void Update()
    {
        float speed = degreesPerSecond * (1f + wobble * Mathf.Sin((Time.time + seed) * wobbleRate * Mathf.PI * 2f));
        transform.Rotate(0f, 0f, speed * Time.deltaTime, Space.Self);
    }
}
