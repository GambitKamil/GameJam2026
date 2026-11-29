using System;
using UnityEngine;

// Drop-in water for a level: a moving surface (GameJam/PrisonWater), splash rings and particle splashes.
// Put it on an empty at the water level; the surface spans `size` (X by Z) around it, the trigger reaches `depth` below.
// Anything with a Rigidbody (the player) that enters from above splashes; Splash() can be called by level scripts too.
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public sealed class WaterSurface : MonoBehaviour
{
    [SerializeField] private Vector2 size = new Vector2(12f, 4f);
    [SerializeField, Range(2, 16)] private int cellsPerMetre = 8;
    [SerializeField] private float depth = 3f;
    [SerializeField] private Material surfaceMaterial;
    [SerializeField] private Material splashDots;
    [SerializeField] private Material splashRing;
    [Tooltip("GameJam/PrisonWaterVolume: the murky body of water seen from the side (front face of the pool).")]
    [SerializeField] private Material volumeMaterial;
    [Tooltip("Fall speed (m/s) that gives a full-size splash.")]
    [SerializeField] private float fullSplashSpeed = 7f;
    [Tooltip("Random drips from the ceiling pipes: seconds between them (0 = off).")]
    [SerializeField] private float dripInterval = 2.5f;

    public static event Action<WaterSurface, Vector3, float> Splashed;

    public float Level => transform.position.y;

    private static readonly int RipplesId = Shader.PropertyToID("_Ripples");
    private readonly Vector4[] ripples = new Vector4[4];
    private int nextRipple;
    private float nextDrip;
    private MaterialPropertyBlock block;
    private Mesh mesh;
    private BoxCollider volume;

    private void OnEnable()
    {
        BuildMesh();
        var r = GetComponent<MeshRenderer>();
        if (surfaceMaterial != null) r.sharedMaterial = surfaceMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;

        volume = GetComponent<BoxCollider>();
        if (volume == null) volume = gameObject.AddComponent<BoxCollider>();
        volume.isTrigger = true;
        volume.size = new Vector3(size.x, depth, size.y);
        volume.center = new Vector3(0f, -depth * 0.5f + 0.1f, 0f);

        // the edge foam reads the depth texture
        if (Application.isPlaying && Camera.main != null)
            Camera.main.depthTextureMode |= DepthTextureMode.Depth;
        nextDrip = Time.time + dripInterval;
        BuildVolume();
    }

    // Front face of the pool, facing the side camera (-Z), from the surface down to `depth`.
    private void BuildVolume()
    {
        Transform old = transform.Find("Water volume");
        if (volumeMaterial == null)
        {
            if (old != null) DestroyImmediate(old.gameObject);
            return;
        }
        GameObject quad;
        if (old != null) quad = old.gameObject;
        else
        {
            quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Water volume";
            DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(transform, false);
        }
        quad.hideFlags = HideFlags.DontSave;
        quad.transform.localPosition = new Vector3(0f, -depth * 0.5f, -size.y * 0.5f);
        quad.transform.localRotation = Quaternion.identity;
        quad.transform.localScale = new Vector3(size.x, depth, 1f);
        var r = quad.GetComponent<MeshRenderer>();
        r.sharedMaterial = volumeMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        volumeMaterial.SetFloat("_Level", Level);
        volumeMaterial.SetFloat("_Depth", depth);
    }

    private void OnValidate()
    {
        if (isActiveAndEnabled) BuildMesh();
    }

    private void BuildMesh()
    {
        int nx = Mathf.Max(2, Mathf.CeilToInt(size.x * cellsPerMetre));
        int nz = Mathf.Max(2, Mathf.CeilToInt(size.y * cellsPerMetre));
        if (mesh == null)
        {
            mesh = new Mesh { name = "Water surface", hideFlags = HideFlags.DontSave };
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        }
        var verts = new Vector3[(nx + 1) * (nz + 1)];
        var tris = new int[nx * nz * 6];
        for (int z = 0, i = 0; z <= nz; z++)
            for (int x = 0; x <= nx; x++, i++)
                verts[i] = new Vector3((x / (float)nx - 0.5f) * size.x, 0f, (z / (float)nz - 0.5f) * size.y);
        for (int z = 0, t = 0; z < nz; z++)
            for (int x = 0; x < nx; x++)
            {
                int a = z * (nx + 1) + x;
                tris[t++] = a; tris[t++] = a + nx + 1; tris[t++] = a + 1;
                tris[t++] = a + 1; tris[t++] = a + nx + 1; tris[t++] = a + nx + 2;
            }
        mesh.Clear();
        mesh.vertices = verts;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        // waves move the vertices in the shader: keep the bounds generous so it is not culled
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(size.x, 1f, size.y));
        GetComponent<MeshFilter>().sharedMesh = mesh;
    }

    private void Update()
    {
        if (Application.isPlaying && dripInterval > 0f && Time.time >= nextDrip)
        {
            nextDrip = Time.time + dripInterval * UnityEngine.Random.Range(0.5f, 1.5f);
            var p = transform.TransformPoint(new Vector3(UnityEngine.Random.Range(-0.45f, 0.45f) * size.x, 0f,
                                                         UnityEngine.Random.Range(-0.45f, 0.45f) * size.y));
            AddRipple(p, 0.25f);
        }

        block ??= new MaterialPropertyBlock();
        var r = GetComponent<MeshRenderer>();
        r.GetPropertyBlock(block);
        block.SetVectorArray(RipplesId, ripples);
        r.SetPropertyBlock(block);
    }

    // Ring on the surface only (no particles). Shader _Time.y is the time since the level loaded.
    public void AddRipple(Vector3 point, float strength)
    {
        ripples[nextRipple] = new Vector4(point.x, point.z, Application.isPlaying ? Time.timeSinceLevelLoad : 0f, strength);
        nextRipple = (nextRipple + 1) % ripples.Length;
    }

    // Full splash: ring + crown + sheet + mist + foam. strength 1 = a person falling in.
    public void Splash(Vector3 point, float strength = 1f)
    {
        point.y = Level;
        AddRipple(point, Mathf.Clamp(strength, 0.2f, 1.5f));
        if (splashDots == null || splashRing == null)
            CreateRuntimeMaterials();
        WaterSplash.Spawn(point, strength, splashDots, splashRing);
        Splashed?.Invoke(this, point, strength);
    }

    private void CreateRuntimeMaterials()
    {
        var shader = Shader.Find("GameJam/WaterSplashParticle");
        if (shader == null) return;
        if (splashDots == null) splashDots = new Material(shader) { name = "Water splash dots (runtime)" };
        if (splashRing == null)
        {
            splashRing = new Material(shader) { name = "Water splash ring (runtime)" };
            splashRing.SetFloat("_Ring", 1f);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!Application.isPlaying) return;
        var body = other.attachedRigidbody;
        if (body == null) return;
        float fall = -body.linearVelocity.y;
        if (fall < 1f) return;
        Vector3 at = other.bounds.center;
        Splash(at, Mathf.Lerp(0.35f, 1.4f, fall / Mathf.Max(0.1f, fullSplashSpeed)));
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.3f, 0.6f, 0.8f, 0.6f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(new Vector3(0f, -depth * 0.5f, 0f), new Vector3(size.x, depth, size.y));
    }
}
