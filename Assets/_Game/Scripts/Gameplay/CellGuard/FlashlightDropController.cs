using System.Collections;
using UnityEngine;

// The guard's torch leaves his hand when he goes down: the skinned torch on the model is swapped for a
// baked copy of the same mesh and material, which drops to the concrete, bounces, rolls and spins to a stop.
// The torch's own light travels with it the whole way, so the beam sweeps the walls and ceiling as it
// tumbles, and keeps lighting part of the cell from the floor afterwards.
// The fall is a hand-made trajectory, not free physics: it always ends in the same good place, costs no
// physics on an iPhone, and never rolls under furniture or off the lane.
public sealed class FlashlightDropController : MonoBehaviour
{
    [SerializeField] private CellCameraDirector cameraDirector;

    [Header("Fall")]
    [SerializeField, Min(0.1f)] private float fallSeconds = 0.42f;
    [SerializeField, Min(0f)] private float bounceHeight = 0.13f;
    [SerializeField, Min(0.1f)] private float bounceSeconds = 0.26f;
    [SerializeField, Min(0.1f)] private float rollSeconds = 1.5f;
    [Tooltip("How far it rolls along the floor after the bounce, metres.")]
    [SerializeField] private float rollDistance = 0.55f;
    [Tooltip("Yaw of the beam once it lies still (degrees; 0 = into the back wall, -90 = along -X).")]
    [SerializeField] private float restYaw = -68f;
    [Tooltip("Degrees it spins about its long axis while rolling (cosmetic).")]
    [SerializeField] private float rollSpin = 720f;

    [Header("Light on the floor")]
    [SerializeField, Min(0f)] private float restIntensity = 6f;
    [SerializeField, Min(1f)] private float restRange = 7f;
    [SerializeField, Range(10f, 90f)] private float restSpotAngle = 46f;

    private PrisonSfx sound;
    private AudioClip[] clinks;
    private AudioClip bang;

    public Transform Dropped { get; private set; }
    public bool Settled { get; private set; }

    private void Awake()
    {
        sound = PrisonSfx.Create(transform, "Torch on concrete", 14f);
        clinks = Resources.LoadAll<AudioClip>("CueClips/Clink");
        var bangs = Resources.LoadAll<AudioClip>("CueClips/Bang");
        bang = bangs.Length > 0 ? bangs[0] : null;
    }

    // lookAt: where the beam ends up pointing from the floor (the fight and the wall behind it, so their
    // shadows climb the wall); none = restYaw.
    public IEnumerator Drop(CellGuardController guard, int awaySide, Vector3? lookAt = null)
    {
        Settled = false;
        Light torch = guard.Torch;
        SkinnedMeshRenderer skinned = guard.FlashlightMesh;
        Vector3 start = torch.transform.position;
        Quaternion startRotation = torch.transform.rotation;

        // The prop: a pivot at the lens, beam along +Z, with the baked torch mesh under it.
        var pivot = new GameObject("Dropped Torch").transform;
        pivot.SetPositionAndRotation(start, startRotation);
        if (skinned != null)
        {
            var mesh = new Mesh { name = "Dropped torch (baked)" };
            skinned.BakeMesh(mesh, true);
            var body = new GameObject("Torch Body").transform;
            body.SetParent(pivot, false);
            // BakeMesh is in the renderer's local space: keep that placement under the pivot.
            body.SetPositionAndRotation(skinned.transform.position, skinned.transform.rotation);
            body.localScale = Vector3.one;
            body.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = body.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = skinned.sharedMaterials;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            skinned.enabled = false;
        }
        torch.transform.SetParent(pivot, true);
        Dropped = pivot;

        // Where it lands: in front of him, a little towards the camera so it stays in view.
        Vector3 floor = new Vector3(start.x + awaySide * 0.55f, 0.06f, Mathf.Min(start.z, 0.1f) - 0.25f);
        Vector3 rollFrom = floor + Vector3.right * (awaySide * 0.12f);
        Vector3 rollTo = rollFrom + new Vector3(awaySide * rollDistance, 0f, -0.08f);
        float yawRest = restYaw, pitchRest = -4f;
        if (lookAt.HasValue)
        {
            Vector3 d = lookAt.Value - rollTo;
            yawRest = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            pitchRest = Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -25f, 0f);
        }
        torch.shadows = LightShadows.Hard;     // the sweeping beam throws real shadows as it rolls
        Quaternion fallEnd = Quaternion.Euler(10f, startRotation.eulerAngles.y + awaySide * 70f, 0f);

        // 1. The fall: an arc with a fast tumble end over end.
        for (float t = 0f; t < fallSeconds; t += Time.deltaTime)
        {
            float k = t / fallSeconds;
            Vector3 p = Vector3.Lerp(start, floor, k);
            p.y = Mathf.Lerp(start.y, floor.y, k * k) + 0.18f * Mathf.Sin(k * Mathf.PI) * (1f - k);
            pivot.position = p;
            pivot.rotation = Quaternion.Slerp(startRotation, fallEnd, k) * Quaternion.AngleAxis(k * 300f * awaySide, Vector3.right);
            yield return null;
        }
        Impact(1f);
        Haptics.Play(Haptics.Strength.Heavy);
        if (cameraDirector != null)
            cameraDirector.Shake(0.05f, 0.25f);

        // 2. One small bounce.
        Quaternion bounceFrom = pivot.rotation;
        Quaternion bounceTo = Quaternion.Euler(-2f, Mathf.LerpAngle(fallEnd.eulerAngles.y, yawRest, 0.35f), 0f);
        for (float t = 0f; t < bounceSeconds; t += Time.deltaTime)
        {
            float k = t / bounceSeconds;
            pivot.position = floor + Vector3.up * (4f * bounceHeight * k * (1f - k)) + Vector3.right * (awaySide * 0.12f * k);
            pivot.rotation = Quaternion.Slerp(bounceFrom, bounceTo, k);
            yield return null;
        }
        Impact(0.55f);

        // 3. Rolls and spins to a stop; the beam sweeps across the walls and the ceiling glow.
        // One extra turn on the floor before it settles pointing at its rest direction.
        float yawFrom = bounceTo.eulerAngles.y;
        float yawTo = yawFrom + Mathf.DeltaAngle(yawFrom, yawRest) + (awaySide > 0 ? 360f : -360f);
        float startIntensity = torch.intensity;
        for (float t = 0f; t < rollSeconds; t += Time.deltaTime)
        {
            float k = t / rollSeconds;
            float ease = 1f - (1f - k) * (1f - k) * (1f - k);
            pivot.position = Vector3.Lerp(rollFrom, rollTo, ease);
            float yawNow = Mathf.Lerp(yawFrom, yawTo, ease);
            float wobble = Mathf.Sin(k * 26f) * 6f * (1f - k);
            pivot.rotation = Quaternion.Euler(-3f + wobble, yawNow, 0f) * Quaternion.AngleAxis(rollSpin * ease, Vector3.forward);
            torch.intensity = Mathf.Lerp(startIntensity, restIntensity, ease) * (k < 0.1f ? 0.6f + 4f * k : 1f);
            torch.range = Mathf.Lerp(torch.range, restRange, Time.deltaTime * 2f);
            torch.spotAngle = Mathf.Lerp(torch.spotAngle, restSpotAngle, Time.deltaTime * 2f);
            if (Mathf.FloorToInt(k * 5f) != Mathf.FloorToInt((k + Time.deltaTime / rollSeconds) * 5f) && k < 0.7f)
                Impact(0.18f * (1f - k));
            yield return null;
        }
        // Settle: the light keeps its own roll still, beam level along the floor.
        pivot.position = rollTo;
        pivot.rotation = Quaternion.Euler(-3f, yawTo, 0f) * Quaternion.AngleAxis(rollSpin, Vector3.forward);
        torch.transform.rotation = Quaternion.Euler(pitchRest, yawTo, 0f);
        torch.intensity = restIntensity;
        torch.range = restRange;
        torch.spotAngle = restSpotAngle;
        torch.shadows = LightShadows.Hard;
        Settled = true;
    }

    private void Impact(float strength)
    {
        if (bang != null && strength > 0.5f)
            sound.Play(bang, 0.32f * strength);
        if (clinks.Length > 0)
            sound.Play(clinks[Random.Range(0, clinks.Length)], 0.7f * strength);
    }
}
