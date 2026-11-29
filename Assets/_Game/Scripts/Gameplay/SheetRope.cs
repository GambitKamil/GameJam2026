using System.Collections.Generic;
using UnityEngine;

// The sheet and its knots follow a Verlet chain. Only the fist, and briefly the casting end,
// are driven by the puzzle. The slack and the fall stay under gravity.
[DefaultExecutionOrder(1100)]
public sealed class SheetRope : MonoBehaviour
{
    [SerializeField] private Renderer mattress;
    [SerializeField] private CellMotion prisoner;
    [SerializeField, Min(12)] private int points = 38;
    [SerializeField, Min(0.015f)] private float radius = 0.027f;
    [SerializeField, Range(0.9f, 1f)] private float damping = 0.988f;
    [SerializeField, Min(8)] private int iterations = 26;
    [SerializeField, Range(0f, 1f)] private float floorFriction = 0.55f;

    private const int Sides = 8;
    private const float Step = 1f / 120f;
    private const float LeftWall = -7.20f;
    private const float RightWall = 7.01f;
    private const float Ceiling = 3.65f;
    private const float WeightRadius = 0.115f;
    private readonly List<(Transform bone, Quaternion rest)> fingers = new();
    private readonly List<(Transform part, Renderer renderer, float along, Vector3 offset, Quaternion rotation)> fabric = new();
    private Vector3[] positions, previous, vertices;
    private float segment, floorY, accumulator, restTime, curl, pickupBlend;
    private Vector3 lastGrip, lastTip, pickupPoint;
    private Vector3? tipGuide;
    private Vector3 releaseVelocity;
    private Transform visual;
    private Transform weight;
    private PrisonerAnimatorBridge model;
    private Mesh mesh;
    private bool held, active, releasePending;
    private bool reeling, leftHandPulls;
    private int gripIndex;

    internal Vector3 Grip => positions == null ? transform.position : positions[0];
    internal Vector3 End => positions == null ? transform.position : positions[points - 1];
    internal bool Held => held;
    internal float Length => segment * (points - 1);

    private void Awake()
    {
        var sheet = transform.Find("Sheet rope");
        var core = sheet.Find("Rolled sheet core").GetComponent<Renderer>();
        Vector3 axis = transform.right;
        var authored = new List<(Renderer renderer, float along)>();
        float min = float.PositiveInfinity, max = float.NegativeInfinity;
        foreach (Transform child in sheet)
        {
            if (child == core.transform || !child.TryGetComponent(out Renderer renderer))
                continue;
            float along = Vector3.Dot(child.position - transform.position, axis);
            authored.Add((renderer, along));
            min = Mathf.Min(min, along);
            max = Mathf.Max(max, along);
        }

        visual = new GameObject("Twisted sheet rope").transform;
        visual.SetParent(transform.parent, true);
        visual.position = transform.position;
        Quaternion strand = Quaternion.LookRotation(axis, Vector3.up);
        foreach (var item in authored)
        {
            Transform part = item.renderer.transform;
            if (part.name.StartsWith("Twisted sheet") || part.name == "Frayed end" || part.name == "Loop")
            {
                item.renderer.enabled = false;
                continue;
            }
            Vector3 center = new Vector3(transform.position.x, core.bounds.center.y, transform.position.z) + axis * item.along;
            part.SetParent(visual, true);
            item.renderer.enabled = true;
            fabric.Add((part, item.renderer, Mathf.InverseLerp(min, max, item.along),
                Quaternion.Inverse(strand) * (part.position - center), Quaternion.Inverse(strand) * part.rotation));
        }
        core.enabled = false;
        Transform metal = transform.Find("Blender PryRod");
        if (metal != null) metal.gameObject.SetActive(false);

        // Start under the mattress with the loose end poking out toward the aisle.
        Bounds bunk = mattress.bounds;
        Vector3 centerOfCoil = new Vector3(transform.position.x, bunk.min.y - 0.10f, bunk.center.z - 0.10f);
        if (Physics.Raycast(centerOfCoil, Vector3.down, out RaycastHit floor, 1f, ~0, QueryTriggerInteraction.Ignore))
            floorY = floor.point.y;
        segment = 4.35f / (points - 1);
        positions = new Vector3[points];
        previous = new Vector3[points];
        vertices = new Vector3[points * Sides];
        float angle = -0.5f * Mathf.PI;
        for (int i = 0; i < points; i++)
        {
            float coilRadius = Mathf.Lerp(0.37f, 0.085f, (float)i / (points - 1));
            positions[i] = previous[i] = new Vector3(centerOfCoil.x + Mathf.Cos(angle) * coilRadius,
                floorY + radius + 0.008f, centerOfCoil.z + Mathf.Sin(angle) * coilRadius);
            angle += segment / coilRadius;
        }
        positions[0].z = previous[0].z = Mathf.Min(positions[0].z, bunk.min.z - 0.09f);
        // The accessible end rests on top of the first fold.
        positions[0].y = previous[0].y = floorY + 0.117f;
        positions[1].y = previous[1].y = floorY + 0.072f;
        positions[points - 1].y = previous[points - 1].y = floorY + WeightRadius;

        var tube = new GameObject("Sheet rope tube", typeof(MeshFilter), typeof(MeshRenderer));
        tube.transform.SetParent(visual, false);
        tube.GetComponent<MeshRenderer>().sharedMaterial = core.sharedMaterial;
        mesh = new Mesh { name = "Sheet rope tube" };
        mesh.MarkDynamic();
        tube.GetComponent<MeshFilter>().sharedMesh = mesh;
        mesh.vertices = vertices;
        var triangles = new int[(points - 1) * Sides * 6];
        int n = 0;
        for (int i = 0; i < points - 1; i++)
            for (int side = 0; side < Sides; side++)
            {
                int a = i * Sides + side, b = i * Sides + (side + 1) % Sides;
                triangles[n++] = a; triangles[n++] = a + Sides; triangles[n++] = b;
                triangles[n++] = b; triangles[n++] = a + Sides; triangles[n++] = b + Sides;
            }
        mesh.triangles = triangles;
        CreateWeightedKnot(core.sharedMaterial);
        Rebuild();
    }

    private void Start()
    {
        model = prisoner.GetComponentInChildren<PrisonerAnimatorBridge>();
        var animator = model != null ? model.GetComponent<Animator>() : null;
        if (animator == null) return;
        for (var bone = HumanBodyBones.RightIndexProximal; bone <= HumanBodyBones.RightLittleDistal; bone++)
        {
            Transform joint = animator.GetBoneTransform(bone);
            if (joint != null) fingers.Add((joint, joint.localRotation));
        }
    }

    internal void Grab()
    {
        lastGrip = pickupPoint = Grip;
        pickupBlend = 0f;
        held = active = true;
    }

    internal void GuideEnd(Vector3? target)
    {
        if (!tipGuide.HasValue) lastTip = End;
        tipGuide = target;
    }

    internal void Reel(bool left, float progress)
    {
        reeling = true;
        leftHandPulls = left;
        gripIndex = Mathf.Clamp(Mathf.FloorToInt(progress * (points - 7)), 0, points - 2);
    }

    internal void FinishReeling()
    {
        reeling = false;
        leftHandPulls = false;
        lastGrip = positions[gripIndex];
    }

    internal void Release(Vector3 velocity)
    {
        held = false;
        tipGuide = null;
        releaseVelocity = velocity;
        releasePending = true;
    }

    private void LateUpdate()
    {
        if (!active) return;
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f) return;
        curl = Mathf.MoveTowards(curl, held ? 1f : 0f, dt * (held ? 12f : 9f));
        foreach (var finger in fingers)
            finger.bone.localRotation = Quaternion.Slerp(finger.bone.localRotation,
                finger.rest * Quaternion.Euler(-64f, 0f, 0f), curl);

        accumulator += dt;
        int steps = Mathf.FloorToInt(accumulator / Step);
        if (steps == 0) return;
        accumulator -= steps * Step;
        pickupBlend = Mathf.MoveTowards(pickupBlend, 1f, dt / 0.09f);
        Vector3 fist = reeling && model != null ? model.GripPoint(leftHandPulls) : prisoner.HandPosition;
        Vector3 grip = Vector3.Lerp(pickupPoint, fist, Mathf.SmoothStep(0f, 1f, pickupBlend));
        if (releasePending)
        {
            // The end leaves the last rendered fist position with a little of the hand's velocity.
            // Let the slack keep its shape and bleed off the faster cast/retrieval impulses.
            for (int i = 0; i < points; i++)
                previous[i] = positions[i] - Vector3.ClampMagnitude(positions[i] - previous[i], 0.75f * Step);
            previous[gripIndex] = positions[gripIndex] - releaseVelocity * Step;
            releasePending = false;
        }
        for (int k = 0; k < steps; k++)
        {
            float t = (k + 1f) / steps;
            Vector3 anchor = Vector3.Lerp(lastGrip, grip, t);
            Vector3 tip = tipGuide.HasValue ? Vector3.Lerp(lastTip, tipGuide.Value, t) : default;
            Integrate();
            for (int i = 1; i < points - 1; i++)
                positions[i] = Vector3.Lerp(positions[i], (positions[i - 1] + positions[i + 1]) * 0.5f, 0.055f);
            for (int it = 0; it < iterations; it++)
            {
                Pin(anchor, tip);
                Constrain();
                KeepAboveFloor();
            }
            Pin(anchor, tip);
            if (reeling && tipGuide.HasValue)
                LayTautStrand(anchor, tip);
        }
        lastGrip = grip;
        if (tipGuide.HasValue) lastTip = tipGuide.Value;
        if (!held && curl <= 0f)
        {
            float largestStep = 0f;
            for (int i = 0; i < points; i++)
                largestStep = Mathf.Max(largestStep, (positions[i] - previous[i]).sqrMagnitude);
            restTime = largestStep < 0.0000004f ? restTime + dt : 0f;
            if (restTime > 0.45f) active = false;
        }
        Rebuild();
    }

    private void Pin(Vector3 grip, Vector3 tip)
    {
        if (held) positions[gripIndex] = grip;
        if (tipGuide.HasValue) positions[points - 1] = tip;
    }

    private void LayTautStrand(Vector3 grip, Vector3 tip)
    {
        float sag = Mathf.Min(0.19f, Vector3.Distance(grip, tip) * 0.075f);
        for (int i = gripIndex + 1; i < points - 1; i++)
        {
            float t = (i - gripIndex) / (float)(points - 1 - gripIndex);
            Vector3 point = Vector3.Lerp(grip, tip, t) - Vector3.up * (4f * sag * t * (1f - t));
            point.y = Mathf.Max(floorY + radius, point.y);
            positions[i] = previous[i] = point;
        }
    }

    private void Integrate()
    {
        Vector3 gravity = Physics.gravity * (Step * Step);
        float maximumStep = (held ? 6.0f : 2.1f) * Step;
        float drag = damping * (held ? 0.95f : 0.89f);
        for (int i = 0; i < points; i++)
        {
            Vector3 velocity = Vector3.ClampMagnitude((positions[i] - previous[i]) * drag, maximumStep);
            previous[i] = positions[i];
            positions[i] += velocity + gravity;
        }
    }

    private void Constrain()
    {
        int end = reeling && tipGuide.HasValue ? gripIndex : points - 1;
        for (int i = 0; i < end; i++)
        {
            Vector3 d = positions[i + 1] - positions[i];
            float distance = d.magnitude;
            if (distance < 0.00001f) continue;
            // Resist stretching strongly, but let slack buckle instead of behaving like a rod.
            float error = distance > segment ? distance - segment : Mathf.Min(0f, distance - segment * 0.46f) * 0.08f;
            Vector3 fix = d * (error / distance);
            float first = held && i == gripIndex ? 0f : 1f;
            float second = held && i + 1 == gripIndex ? 0f : i + 1 == points - 1 ? (tipGuide.HasValue ? 0f : 0.24f) : 1f;
            float left = first / Mathf.Max(0.001f, first + second);
            positions[i] += fix * left;
            positions[i + 1] -= fix * (1f - left);
        }
    }

    private void KeepAboveFloor()
    {
        for (int i = 0; i < points; i++)
        {
            float y = floorY + (i == points - 1 ? WeightRadius : radius);
            Vector3 p = positions[i];
            positions[i].x = Mathf.Clamp(p.x, LeftWall, RightWall);
            positions[i].z = Mathf.Clamp(p.z, -0.55f, 1.98f);
            if (p.x != positions[i].x) previous[i].x = positions[i].x;
            if (p.z != positions[i].z) previous[i].z = positions[i].z;
            if (p.y > Ceiling - radius)
                positions[i].y = previous[i].y = Ceiling - radius;
            if (positions[i].y >= y) continue;
            positions[i].y = y;
            previous[i] = Vector3.Lerp(previous[i], positions[i], floorFriction * 0.5f);
            previous[i].y = Mathf.Max(previous[i].y, y);
        }
    }

    private void Rebuild()
    {
        Vector3 tip = positions[points - 1];
        Vector3 axis = tip - positions[points - 2];
        weight.position = tip;
        if (axis.sqrMagnitude > 0.0001f)
            weight.SetPositionAndRotation(tip, Quaternion.LookRotation(axis, Mathf.Abs(axis.normalized.y) > 0.95f ? Vector3.forward : Vector3.up));
        foreach (var item in fabric)
        {
            float at = item.along * (points - 1);
            int index = Mathf.Min(points - 2, Mathf.FloorToInt(at));
            Vector3 tangent = positions[index + 1] - positions[index];
            if (tangent.sqrMagnitude < 0.000001f) continue;
            Vector3 up = Mathf.Abs(Vector3.Dot(tangent.normalized, Vector3.up)) > 0.97f ? Vector3.forward : Vector3.up;
            Quaternion frame = Quaternion.LookRotation(tangent, up);
            Vector3 position = Vector3.Lerp(positions[index], positions[index + 1], at - index) + frame * item.offset;
            item.part.SetPositionAndRotation(position, frame * item.rotation);
            float penetration = floorY - item.renderer.bounds.min.y;
            if (penetration > 0f) item.part.position += Vector3.up * penetration;
        }

        Vector3 normal = Vector3.up;
        for (int i = 0; i < points; i++)
        {
            Vector3 tangent = (positions[Mathf.Min(points - 1, i + 1)] - positions[Mathf.Max(0, i - 1)]).normalized;
            normal = Vector3.ProjectOnPlane(normal, tangent);
            if (normal.sqrMagnitude < 0.000001f) normal = Vector3.ProjectOnPlane(Vector3.forward, tangent);
            normal.Normalize();
            Vector3 binormal = Vector3.Cross(tangent, normal);
            for (int side = 0; side < Sides; side++)
            {
                float angle = side * Mathf.PI * 2f / Sides;
                Vector3 point = positions[i] + (normal * Mathf.Cos(angle) + binormal * Mathf.Sin(angle)) * radius;
                point.y = Mathf.Max(floorY, point.y);
                vertices[i * Sides + side] = visual.InverseTransformPoint(point);
            }
        }
        mesh.vertices = vertices;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
    }

    private void CreateWeightedKnot(Material cloth)
    {
        weight = new GameObject("Weighted sheet knot").transform;
        weight.SetParent(visual, false);
        var wrap = CreateClothPiece("Stone wrapped in sheet", cloth, Vector3.zero, new Vector3(0.23f, 0.18f, 0.25f));
        wrap.transform.localRotation = Quaternion.Euler(8f, 20f, 19f);
        CreateClothPiece("Crossed fabric wrap", cloth, new Vector3(0.018f, 0.008f, -0.012f), new Vector3(0.22f, 0.20f, 0.12f))
            .transform.localRotation = Quaternion.Euler(27f, -24f, 37f);
        CreateClothPiece("Tied fabric at the rope", cloth, new Vector3(0f, 0.012f, -0.105f), new Vector3(0.12f, 0.092f, 0.13f));
        for (int i = 0; i < 10; i++)
        {
            float angle = i * Mathf.PI * 0.2f;
            var loop = new Vector3(Mathf.Cos(angle) * 0.034f, 0.006f, 0.141f + Mathf.Sin(angle) * 0.041f);
            CreateClothPiece("End loop strand", cloth, loop, Vector3.one * 0.031f);
        }
    }

    private GameObject CreateClothPiece(string label, Material cloth, Vector3 position, Vector3 scale)
    {
        var piece = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        piece.name = label;
        piece.transform.SetParent(weight, false);
        piece.transform.localPosition = position;
        piece.transform.localScale = scale;
        var collider = piece.GetComponent<Collider>();
        collider.enabled = false;
        Destroy(collider);
        var renderer = piece.GetComponent<Renderer>();
        renderer.sharedMaterial = cloth;
        var tint = new MaterialPropertyBlock();
        tint.SetColor("_Color", new Color(0.74f, 0.72f, 0.68f));
        renderer.SetPropertyBlock(tint);
        return piece;
    }

    private void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
        if (visual != null) Destroy(visual.gameObject);
    }
}
