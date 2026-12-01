using UnityEngine;

// A distant searchlight beam slowly sweeping the fog: swings around its local Z between two angles.
public sealed class SearchlightSweep : MonoBehaviour
{
    [SerializeField] private float centerAngle;
    [SerializeField] private float swing = 25f;
    [SerializeField] private float period = 14f;
    [SerializeField] private float offset;

    private void Update()
    {
        float a = centerAngle + Mathf.Sin((Time.time + offset) * Mathf.PI * 2f / period) * swing;
        transform.localRotation = Quaternion.Euler(0f, 0f, a);
    }
}
