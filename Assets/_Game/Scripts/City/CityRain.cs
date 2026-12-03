using System.Collections.Generic;
using UnityEngine;

// Rain around the camera: falling streaks through the whole depth of the frame, tiny splashes on the
// ground near the hero and spreading rings on the puddles. Built at runtime from three cheap particle
// systems that follow the camera along the street; on iPhone it uses about half the particles.
public sealed class CityRain : MonoBehaviour
{
    [SerializeField] private Material streakMaterial;
    [SerializeField] private Material splashMaterial;
    [SerializeField] private Material rippleMaterial;
    [SerializeField] private Transform follow;
    [SerializeField, Range(0f, 1f)] private float intensity = 0.8f;
    [SerializeField] private float groundY;
    [SerializeField] private Vector2 depthRange = new Vector2(-6f, 24f);
    [SerializeField] private Vector3 wind = new Vector3(-1.8f, 0f, 0.4f);
    [Tooltip("Puddle centres (rings spread on them).")]
    [SerializeField] private List<Vector3> puddles = new List<Vector3>();
    [Tooltip("Under a roof: x from, x to, and the height below which the hero is indoors (no rain falls).")]
    [SerializeField] private List<Vector3> covered = new List<Vector3>();
    [SerializeField] private Transform hero;

    private ParticleSystem streaks, splashes, ripples;
    private float rippleBudget;
    private float scale = 1f;

    public float Intensity { get => intensity; set => intensity = Mathf.Clamp01(value); }

    public void SetPuddles(List<Vector3> list) => puddles = list;


    private void Awake()
    {
        scale = PhoneView.Active ? 0.55f : 1f;
        streaks = MakeStreaks();
        splashes = MakeSplashes();
        ripples = MakeRipples();
    }

    private void LateUpdate()
    {
        Transform f = follow != null ? follow : (Camera.main != null ? Camera.main.transform : null);
        if (f == null) return;
        float x = f.position.x;
        bool under = hero != null ? IsCovered(hero.position.x, hero.position.y) : IsCovered(x, 0f);
        float k = under ? 0.15f : intensity;
        streaks.transform.position = new Vector3(x, groundY + 16f, (depthRange.x + depthRange.y) * 0.5f);
        var e = streaks.emission; e.rateOverTime = 1500f * k * scale;
        splashes.transform.position = new Vector3(x + 2f, groundY + 0.02f, 1.5f);
        var se = splashes.emission; se.rateOverTime = (under ? 0f : 220f * k) * scale;
        rippleBudget += Time.deltaTime * 26f * k * scale;
        var emit = new ParticleSystem.EmitParams();
        int guard = 0;
        while (rippleBudget >= 1f && puddles.Count > 0 && guard++ < 8)
        {
            rippleBudget -= 1f;
            Vector3 p = puddles[Random.Range(0, puddles.Count)];
            if (Mathf.Abs(p.x - x) > 22f || under) continue;
            emit.position = p + new Vector3(Random.Range(-0.6f, 0.6f), 0.015f, Random.Range(-0.4f, 0.4f));
            emit.startSize = Random.Range(0.2f, 0.45f);
            emit.startLifetime = Random.Range(0.5f, 0.8f);
            ripples.Emit(emit, 1);
        }
        if (rippleBudget > 4f) rippleBudget = 4f;
    }

    private bool IsCovered(float x, float y)
    {
        foreach (Vector3 span in covered)
            if (x > span.x && x < span.y && y < span.z) return true;
        return false;
    }

    private ParticleSystem MakeStreaks()
    {
        var ps = NewSystem("Rain streaks", streakMaterial, ParticleSystemRenderMode.Stretch);
        var main = ps.main;
        main.startLifetime = 1.25f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.022f);
        main.startColor = new Color(0.75f, 0.8f, 0.85f, 0.32f);
        main.maxParticles = Mathf.RoundToInt(2200 * scale);
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(wind.x - 0.4f, wind.x + 0.4f);
        vel.y = new ParticleSystem.MinMaxCurve(-15f, -12.5f);
        vel.z = new ParticleSystem.MinMaxCurve(wind.z - 0.2f, wind.z + 0.2f);
        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(46f, 1f, depthRange.y - depthRange.x);
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.lengthScale = 1f;
        r.velocityScale = 0.055f;
        return ps;
    }

    private ParticleSystem MakeSplashes()
    {
        var ps = NewSystem("Rain splashes", splashMaterial, ParticleSystemRenderMode.Billboard);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.22f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.1f);
        main.startColor = new Color(0.7f, 0.75f, 0.8f, 0.4f);
        main.gravityModifier = 0.6f;
        main.maxParticles = Mathf.RoundToInt(220 * scale);
        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(30f, 0f, 6f);
        shape.rotation = new Vector3(-90f, 0f, 0f);
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 1.4f));
        return ps;
    }

    private ParticleSystem MakeRipples()
    {
        var ps = NewSystem("Puddle rings", rippleMaterial, ParticleSystemRenderMode.HorizontalBillboard);
        var main = ps.main;
        main.startColor = new Color(0.6f, 0.65f, 0.7f, 0.5f);
        main.startSpeed = 0f;
        main.maxParticles = Mathf.RoundToInt(120 * scale);
        var emission = ps.emission;
        emission.rateOverTime = 0f;
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.1f, 1f, 1f));
        var color = ps.colorOverLifetime;
        color.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        color.color = g;
        return ps;
    }

    private ParticleSystem NewSystem(string name, Material material, ParticleSystemRenderMode mode)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.playOnAwake = true;
        main.loop = true;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = mode;
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        ps.Play();
        return ps;
    }
}
