using UnityEngine;

// A motorised searchlight: the head turns towards an aim point at a limited speed (so its sweep is
// readable and can be dodged), a hard-shadowed spot light does the lighting (cover casts real shadows,
// and the shadow is exactly where he is safe), and a soft additive cone shows the beam in the rain.
// Exposure() answers "how much of the hero is in the light right now" with the same geometry.
public sealed class Searchlight : MonoBehaviour
{
    [SerializeField] private Transform head;
    [SerializeField] private Light lamp;
    [SerializeField] private MeshRenderer beam;
    [SerializeField, Min(1f)] private float turnSpeed = 55f;
    [SerializeField] private LayerMask occluders = Physics.DefaultRaycastLayers;
    [SerializeField, Range(0.5f, 1f)] private float coreFraction = 0.85f;
    [SerializeField] private float beamLength = 24f;

    public Vector3 AimPoint { get; private set; }
    public Transform Head => head;
    public Light Lamp => lamp;
    public bool On => lamp != null && lamp.enabled;

    private Vector3 wanted;
    private float turnScale = 1f;
    private float baseIntensity;
    private MaterialPropertyBlock block;
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private Color beamColor;
    private readonly Vector3[] samples = new Vector3[3];

    private void Awake()
    {
        if (lamp != null) baseIntensity = lamp.intensity;
        wanted = head != null ? head.position + head.forward * 10f : transform.position;
        AimPoint = wanted;
        if (beam != null)
        {
            BuildBeam(beam.GetComponent<MeshFilter>());
            block = new MaterialPropertyBlock();
            beamColor = beam.sharedMaterial != null ? beam.sharedMaterial.GetColor(ColorId) : Color.white;
        }
    }

    public void AimAt(Vector3 point, float speedScale = 1f)
    {
        wanted = point;
        turnScale = Mathf.Max(0.05f, speedScale);
    }

    public void SetOn(bool on)
    {
        if (lamp != null) lamp.enabled = on;
        if (beam != null) beam.enabled = on;
    }

    private void LateUpdate()
    {
        if (head == null) return;
        Vector3 to = wanted - head.position;
        if (to.sqrMagnitude > 1e-4f)
        {
            Quaternion want = Quaternion.LookRotation(to.normalized, Vector3.up);
            head.rotation = Quaternion.RotateTowards(head.rotation, want, turnSpeed * turnScale * Time.deltaTime);
        }
        AimPoint = head.position + head.forward * to.magnitude;
        if (lamp != null && lamp.enabled)
        {
            // A big arc lamp is never perfectly steady.
            float flicker = 1f + (Mathf.PerlinNoise(Time.time * 9f, 0.37f) - 0.5f) * 0.06f;
            lamp.intensity = baseIntensity * flicker;
            if (beam != null)
            {
                Color c = beamColor * flicker;
                block.SetColor(ColorId, c);
                beam.SetPropertyBlock(block);
            }
        }
    }

    // 0..1: the share of the hero's body (feet, chest, head — lower when crouching) inside the beam's core
    // with nothing solid between the lamp and that point.
    public float Exposure(Vector3 feet, bool crouching)
    {
        if (lamp == null || !lamp.enabled) return 0f;
        if (crouching)
        {
            samples[0] = feet + Vector3.up * 0.3f;
            samples[1] = feet + Vector3.up * 0.62f;
            samples[2] = feet + Vector3.up * 0.92f;
        }
        else
        {
            samples[0] = feet + Vector3.up * 0.45f;
            samples[1] = feet + Vector3.up * 1.1f;
            samples[2] = feet + Vector3.up * 1.62f;
        }
        Vector3 origin = lamp.transform.position;
        Vector3 forward = lamp.transform.forward;
        float cosCore = Mathf.Cos(lamp.spotAngle * 0.5f * coreFraction * Mathf.Deg2Rad);
        float range = lamp.range;
        int lit = 0;
        foreach (Vector3 p in samples)
        {
            Vector3 d = p - origin;
            float dist = d.magnitude;
            if (dist > range || dist < 0.01f) continue;
            if (Vector3.Dot(forward, d / dist) < cosCore) continue;
            if (Physics.Raycast(origin + d / dist * 0.4f, d / dist, dist - 0.5f, occluders, QueryTriggerInteraction.Ignore)) continue;
            lit++;
        }
        return lit / 3f;
    }

    // A soft cone along +Z of the beam object: apex at the lamp, open at beamLength, fading along its length
    // (texture) and towards its silhouette (the glow shader's edge fade).
    private void BuildBeam(MeshFilter filter)
    {
        if (filter == null || lamp == null) return;
        const int segments = 20;
        float radius = Mathf.Tan(lamp.spotAngle * 0.5f * Mathf.Deg2Rad) * beamLength;
        var verts = new Vector3[(segments + 1) * 2];
        var normals = new Vector3[verts.Length];
        var uvs = new Vector2[verts.Length];
        var tris = new int[segments * 6];
        for (int i = 0; i <= segments; i++)
        {
            float a = i / (float)segments * Mathf.PI * 2f;
            Vector3 radial = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            verts[i * 2] = radial * 0.12f;
            verts[i * 2 + 1] = radial * radius + Vector3.forward * beamLength;
            Vector3 n = (radial - Vector3.forward * (radius / beamLength)).normalized;
            normals[i * 2] = normals[i * 2 + 1] = n;
            uvs[i * 2] = new Vector2(0.5f, 0.99f);
            uvs[i * 2 + 1] = new Vector2(0.5f, 0.0f);
        }
        for (int i = 0; i < segments; i++)
        {
            int k = i * 2;
            tris[i * 6] = k; tris[i * 6 + 1] = k + 1; tris[i * 6 + 2] = k + 2;
            tris[i * 6 + 3] = k + 1; tris[i * 6 + 4] = k + 3; tris[i * 6 + 5] = k + 2;
        }
        var colors = new Color[verts.Length];
        for (int i = 0; i < colors.Length; i++) colors[i] = Color.white;
        var mesh = new Mesh { name = "Searchlight beam", vertices = verts, normals = normals, uv = uvs, colors = colors, triangles = tris };
        mesh.RecalculateBounds();
        filter.sharedMesh = mesh;
    }
}
