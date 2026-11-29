using UnityEngine;

// One-shot splash built from code: a crown of stretched droplets, a white water sheet, a low mist and a foam ring.
// WaterSurface.Splash() spawns it; it destroys itself when done.
public static class WaterSplash
{
    static readonly Color Droplet = new Color(0.72f, 0.80f, 0.84f, 0.9f);
    static readonly Color Sheet = new Color(0.62f, 0.70f, 0.75f, 0.55f);
    static readonly Color Mist = new Color(0.45f, 0.52f, 0.58f, 0.18f);
    static readonly Color Foam = new Color(0.62f, 0.70f, 0.74f, 0.7f);

    public static GameObject Spawn(Vector3 point, float strength, Material dots, Material ring)
    {
        strength = Mathf.Clamp(strength, 0.2f, 2f);
        var root = new GameObject("Water Splash");
        root.SetActive(false);
        root.transform.position = point;

        // up = +Z of the particle shapes
        Quaternion up = Quaternion.Euler(-90f, 0f, 0f);

        // 1. crown droplets: fast, ballistic, stretched along their velocity (arcs + follow-through)
        var crown = System(root, "Crown droplets", up, dots, ParticleSystemRenderMode.Stretch);
        {
            var m = crown.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.0f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(2.2f * strength, 4.6f * strength);
            m.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
            m.gravityModifier = 1.1f;
            m.startColor = Droplet;
            Burst(crown, (short)(45 * strength));
            var shape = crown.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 28f; shape.radius = 0.22f; shape.radiusThickness = 0.2f;
            var r = crown.GetComponent<ParticleSystemRenderer>();
            r.velocityScale = 0.07f; r.lengthScale = 1.2f;
            Fade(crown, 0.75f);
        }

        // 2. water sheet: a short white column that squashes outward and falls back
        var sheet = System(root, "Water sheet", up, dots, ParticleSystemRenderMode.Billboard);
        {
            var m = sheet.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(1.2f * strength, 2.8f * strength);
            m.startSize = new ParticleSystem.MinMaxCurve(0.18f * strength, 0.38f * strength);
            m.gravityModifier = 0.9f;
            m.startColor = Sheet;
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            Burst(sheet, (short)(16 * strength));
            var shape = sheet.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 14f; shape.radius = 0.12f;
            var size = sheet.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.6f), new Keyframe(0.3f, 1.2f), new Keyframe(1, 1.6f)));
            Fade(sheet, 0.5f);
        }

        // 3. mist: slow, wide, hangs in the lamp light
        var mist = System(root, "Mist", up, dots, ParticleSystemRenderMode.Billboard);
        {
            var m = mist.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.8f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.9f * strength);
            m.startSize = new ParticleSystem.MinMaxCurve(0.5f * strength, 1.1f * strength);
            m.gravityModifier = -0.02f;
            m.startColor = Mist;
            Burst(mist, (short)(14 * strength));
            var shape = mist.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 55f; shape.radius = 0.3f;
            var size = mist.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.5f), new Keyframe(1, 1.5f)));
            Fade(mist, 0.3f);
        }

        // 4. foam ring flat on the surface, expanding and thinning out
        var foam = System(root, "Foam ring", Quaternion.identity, ring, ParticleSystemRenderMode.HorizontalBillboard);
        {
            var m = foam.main;
            m.startLifetime = 1.6f;
            m.startSpeed = 0f;
            m.startSize = 0.5f * strength;
            m.startColor = Foam;
            Burst(foam, 1);
            var shape = foam.shape;
            shape.enabled = false;
            var size = foam.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1f, 0, 8f), new Keyframe(1, 5.5f, 1f, 0)));
            Fade(foam, 0.05f);
            foam.GetComponent<ParticleSystemRenderer>().sortingFudge = 10f;
            foam.transform.localPosition = new Vector3(0f, 0.015f, 0f);
        }

        root.SetActive(true);
        Object.Destroy(root, 3.5f);
        return root;
    }

    static ParticleSystem System(GameObject root, string name, Quaternion rotation, Material material, ParticleSystemRenderMode mode)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        go.transform.localRotation = rotation;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = 0.2f;
        main.loop = false;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        var emission = ps.emission;
        emission.rateOverTime = 0f;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = mode;
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return ps;
    }

    static void Burst(ParticleSystem ps, short count)
    {
        var emission = ps.emission;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, count) });
    }

    // slow out on the alpha: holds, then thins away
    static void Fade(ParticleSystem ps, float holdUntil)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, holdUntil), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }
}
