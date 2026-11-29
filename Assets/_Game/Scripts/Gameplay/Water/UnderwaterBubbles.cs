using UnityEngine;

// Put on the prisoner (any object with a humanoid Animator): while his head is under a WaterSurface,
// a thin stream of air bubbles leaves his mouth and rises to the surface. Burst() for a gasp / effort.
public sealed class UnderwaterBubbles : MonoBehaviour
{
    [SerializeField] private float bubblesPerSecond = 5f;
    [SerializeField] private Material bubbleMaterial;

    private Transform head;
    private ParticleSystem bubbles;
    private WaterSurface water;

    private void Start()
    {
        var animator = GetComponentInChildren<Animator>();
        head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : transform;
        water = FindFirstObjectByType<WaterSurface>();

        var go = new GameObject("Air bubbles");
        go.transform.SetParent(head, false);
        go.transform.localPosition = new Vector3(0f, 0.08f, 0.1f);
        go.SetActive(false);
        bubbles = go.AddComponent<ParticleSystem>();
        bubbles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = bubbles.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.045f);
        main.startColor = new Color(0.7f, 0.8f, 0.85f, 0.7f);
        main.gravityModifier = -0.12f;                     // buoyancy: they accelerate upward (slow in)
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = bubbles.emission;
        emission.rateOverTime = bubblesPerSecond;
        var shape = bubbles.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.02f;
        var noise = bubbles.noise;                          // wobble on the way up (arcs)
        noise.enabled = true;
        noise.strength = 0.25f;
        noise.frequency = 1.5f;
        var size = bubbles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.6f), new Keyframe(1, 1.4f)));
        var r = go.GetComponent<ParticleSystemRenderer>();
        if (bubbleMaterial == null)
        {
            var shader = Shader.Find("GameJam/WaterSplashParticle");
            if (shader != null) bubbleMaterial = new Material(shader);
        }
        r.sharedMaterial = bubbleMaterial;
        go.SetActive(true);
    }

    private void Update()
    {
        if (bubbles == null) return;
        bool under = water != null && head.position.y < water.Level - 0.05f;
        var emission = bubbles.emission;
        emission.enabled = under;
        // bubbles that reach the surface pop
        if (water != null)
        {
            var main = bubbles.main;
            float rise = Mathf.Max(0.1f, water.Level - head.position.y);
            main.startLifetime = new ParticleSystem.MinMaxCurve(Mathf.Min(1.2f, rise), Mathf.Min(2.2f, rise * 1.4f));
        }
    }

    public void Burst(int count = 18)
    {
        if (bubbles != null && water != null && head.position.y < water.Level)
            bubbles.Emit(count);
    }
}
