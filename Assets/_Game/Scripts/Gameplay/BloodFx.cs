using System.Collections.Generic;
using UnityEngine;

// Blood for the beating: a burst of dark droplets at the blow and dark splats on the floor.
// Built at runtime (no prefab); Clear() removes everything when the level puts the hero back.
public static class BloodFx
{
    private static readonly Color Dark = new Color(0.22f, 0.012f, 0.012f, 1f);
    private static readonly List<GameObject> spawned = new List<GameObject>();
    private static Material material;
    private static Texture2D splatTexture;
    private static Mesh quad;

    public static void Burst(Vector3 at, Vector3 away, int count = 26)
    {
        var go = new GameObject("Blood burst");
        go.transform.position = at;
        go.transform.rotation = Quaternion.LookRotation((away.normalized + Vector3.up * 0.6f).normalized);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = 0.2f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.055f);
        main.startColor = new ParticleSystem.MinMaxGradient(Dark, new Color(0.26f, 0.015f, 0.015f, 1f));
        main.gravityModifier = 1.6f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.stopAction = ParticleSystemStopAction.Destroy;
        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 32f;
        shape.radius = 0.04f;
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.4f));
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = Material();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;   // round drops, not streaks
        ps.Play();
        spawned.Add(go);
    }

    // A splat on the floor below a point (raycast down to whatever the hero lies on).
    public static void Splat(Vector3 near, float size)
    {
        if (!Physics.Raycast(near + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            return;
        var go = new GameObject("Blood splat");
        go.transform.position = hit.point + hit.normal * 0.006f + new Vector3(0f, 0f, Random.Range(-0.05f, 0.25f));
        go.transform.rotation = Quaternion.LookRotation(-hit.normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        go.transform.localScale = new Vector3(size * Random.Range(0.8f, 1.3f), size * Random.Range(0.6f, 1f), 1f);
        go.AddComponent<MeshFilter>().sharedMesh = Quad();
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = SplatMaterial();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        spawned.Add(go);
    }

    public static void Clear()
    {
        foreach (GameObject go in spawned)
            if (go != null) Object.Destroy(go);
        spawned.Clear();
    }

    private static Material Material()
    {
        if (material == null)
            material = new Material(Shader.Find("Sprites/Default")) { color = Color.white, mainTexture = DropTexture() };
        return material;
    }

    private static Texture2D dropTexture;

    private static Texture2D DropTexture()
    {
        if (dropTexture != null) return dropTexture;
        const int n = 16;
        dropTexture = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = new Vector2(x / (n - 1f) * 2f - 1f, y / (n - 1f) * 2f - 1f).magnitude;
                dropTexture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((1f - d) * 4f)));
            }
        dropTexture.Apply();
        return dropTexture;
    }

    private static Material splatMaterial;

    private static Material SplatMaterial()
    {
        if (splatMaterial == null)
        {
            splatMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = SplatTexture(), color = new Color(0.16f, 0.01f, 0.012f, 0.92f) };
            splatMaterial.renderQueue = 2990;
        }
        return splatMaterial;
    }

    // A ragged blob with a few droplets round it.
    private static Texture2D SplatTexture()
    {
        if (splatTexture != null) return splatTexture;
        const int n = 64;
        splatTexture = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var rng = new System.Random(48);
        var drops = new Vector3[7];
        for (int i = 0; i < drops.Length; i++)
        {
            float a = (float)rng.NextDouble() * 6.28f, d = 0.55f + (float)rng.NextDouble() * 0.35f;
            drops[i] = new Vector3(Mathf.Cos(a) * d, Mathf.Sin(a) * d, 0.05f + (float)rng.NextDouble() * 0.08f);
        }
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = x / (n - 1f) * 2f - 1f, v = y / (n - 1f) * 2f - 1f;
                float ang = Mathf.Atan2(v, u);
                float edge = 0.45f + 0.08f * Mathf.Sin(ang * 5f + 1.3f) + 0.05f * Mathf.Sin(ang * 11f);
                float a = Mathf.Clamp01((edge - Mathf.Sqrt(u * u + v * v)) * 18f);
                foreach (Vector3 d in drops)
                    a = Mathf.Max(a, Mathf.Clamp01((d.z - new Vector2(u - d.x, v - d.y).magnitude) * 40f));
                splatTexture.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        splatTexture.Apply();
        return splatTexture;
    }

    private static Mesh Quad()
    {
        if (quad != null) return quad;
        quad = new Mesh { name = "Blood quad" };
        quad.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) };
        quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
        quad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        quad.RecalculateNormals();
        return quad;
    }
}
