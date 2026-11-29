using UnityEngine;

// Bubbles rising from a vent die at the water surface: the lifetime follows the current level.
[RequireComponent(typeof(ParticleSystem))]
public sealed class BubbleColumn : MonoBehaviour
{
    [SerializeField] private WaterController water;
    [SerializeField, Min(0.05f)] private float riseSpeed = 0.7f;

    private ParticleSystem bubbles;

    private void Awake() => bubbles = GetComponent<ParticleSystem>();

    private void Update()
    {
        float height = water.Level - transform.position.y;
        var main = bubbles.main;
        main.startLifetime = Mathf.Max(0.05f, height / riseSpeed);
        var emission = bubbles.emission;
        emission.enabled = height > 0.1f;
    }
}
