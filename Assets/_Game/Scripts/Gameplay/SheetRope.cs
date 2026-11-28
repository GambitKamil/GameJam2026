using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

// The sheet rope under the bunk as a soft rope. CellEscape still moves the (hidden) rigid rod transform this
// component sits on; the visible rope is a Verlet chain that:
//  - lies where it was dressed under the bunk until he picks it up,
//  - runs through his right fist (pinned at the fist, entering and leaving along the palm) while carried, and
//    hangs, swings and drags on the floor behind him with gravity and inertia as he walks,
//  - is pinned at both ends while he snags the keys (the loop end follows CellEscape's hook),
//  - follows the throw and then falls freely to the floor when CellEscape lets the rod go.
// The original twisted-sheet pieces, knots and the loop are re-seated along the chain every frame.
[DefaultExecutionOrder(200)]
public sealed class SheetRope : MonoBehaviour
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [SerializeField] private int points = 40;
    [SerializeField] private float radius = 0.022f;
    [SerializeField, Range(0.9f, 1f)] private float damping = 0.988f;
    [SerializeField] private int iterations = 28;
    [SerializeField, Range(0f, 1f)] private float floorFriction = 0.55f;
    [SerializeField] private float gripAlong = -0.27f;               // CellEscape's grip, rod local X
    [SerializeField] private Vector3 hookLocal = new Vector3(0.40f, 0.11f, 0f);
    [SerializeField] private float fingerCurl = 72f;
    [SerializeField] private Vector2 laneZ = new Vector2(-0.6f, 1.9f);     // the cell's depth: the rope stays in it

    private CellEscape escape;
    private FieldInfo haveRodField, rodInUseField, liftingRodField;
    private Transform socket, hand;
    private readonly List<Transform> fingers = new List<Transform>();

    private Vector3[] p, prev;
    private float segment, ropeLength, floorY;
    private int gripIndex;
    private bool awake, thrown;
    private float restTimer;
    private Vector3 lastPin;
    private float across = 1f;

    private struct Part { public Transform t; public float s; public Vector3 offset; public Quaternion rotation; }
    private readonly List<Part> parts = new List<Part>();
    private Mesh tube;
    private Transform softRoot;

    private void Awake()
    {
        escape = FindFirstObjectByType<CellEscape>();
        haveRodField = typeof(CellEscape).GetField("haveRod", Private);
        rodInUseField = typeof(CellEscape).GetField("rodInUse", Private);
        liftingRodField = typeof(CellEscape).GetField("liftingRod", Private);

        Transform sheet = transform.Find("Sheet rope");
        Vector3 axis = transform.right.normalized, origin = transform.position;
        Renderer core = sheet != null ? sheet.Find("Rolled sheet core")?.GetComponent<Renderer>() : null;
        float min = float.MaxValue, max = float.MinValue, centreY = origin.y;
        var found = new List<Transform>();
        if (sheet != null)
            foreach (Transform child in sheet)
            {
                if (child.GetComponent<Renderer>() == null || (core != null && child == core.transform)) continue;
                found.Add(child);
                float along = Vector3.Dot(child.position - origin, axis);
                min = Mathf.Min(min, along); max = Mathf.Max(max, along);
            }
        if (found.Count == 0) { enabled = false; return; }
        if (core != null) centreY = core.bounds.center.y;
        ropeLength = max - min;
        segment = ropeLength / (points - 1);
        p = new Vector3[points]; prev = new Vector3[points];
        Vector3 flat = new Vector3(origin.x, centreY, origin.z);
        for (int i = 0; i < points; i++)
            p[i] = prev[i] = flat + axis * (min + segment * i);
        gripIndex = Mathf.Clamp(Mathf.RoundToInt((gripAlong * transform.lossyScale.x - min) / segment), 1, points - 2);

        floorY = 0f;
        if (Physics.Raycast(flat + Vector3.up, Vector3.down, out RaycastHit hit, 4f, ~0, QueryTriggerInteraction.Ignore))
            floorY = hit.point.y;

        // Re-seat the dressed pieces on an unscaled root so they can bend freely.
        softRoot = new GameObject("Sheet rope (soft)").transform;
        Quaternion rest = Quaternion.LookRotation(axis, Vector3.up);
        foreach (Transform t in found)
        {
            float s = Mathf.InverseLerp(min, max, Vector3.Dot(t.position - origin, axis));
            Vector3 onLine = Sample(s, out _);
            t.SetParent(softRoot, true);
            parts.Add(new Part
            {
                t = t, s = s,
                offset = Quaternion.Inverse(rest) * (t.position - onLine),
                rotation = Quaternion.Inverse(rest) * t.rotation
            });
        }

        // The straight core is replaced by a tube along the chain.
        tube = new Mesh { name = "Sheet rope tube" };
        tube.MarkDynamic();
        var tubeObject = new GameObject("Sheet rope tube", typeof(MeshFilter), typeof(MeshRenderer));
        tubeObject.transform.SetParent(softRoot, false);
        tubeObject.GetComponent<MeshFilter>().sharedMesh = tube;
        var tubeRenderer = tubeObject.GetComponent<MeshRenderer>();
        if (core != null)
        {
            tubeRenderer.sharedMaterial = core.sharedMaterial;
            core.enabled = false;
        }
    }

    private void Start()
    {
        var bridge = FindFirstObjectByType<PrisonerAnimatorBridge>();
        if (bridge == null) return;
        var animator = bridge.GetComponent<Animator>();
        hand = animator != null ? animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
        if (hand != null) socket = hand.Find("Socket_Rod_R");
        if (animator != null)
            for (var b = HumanBodyBones.RightIndexProximal; b <= HumanBodyBones.RightLittleDistal; b++)
            {
                Transform f = animator.GetBoneTransform(b);
                if (f != null) fingers.Add(f);
            }
        Rebuild();
    }

    private bool Field(FieldInfo f) => f != null && escape != null && (bool)f.GetValue(escape);

    private void LateUpdate()
    {
        bool haveRod = Field(haveRodField), inUse = Field(rodInUseField), lifting = Field(liftingRodField);
        bool released = GetComponent<Rigidbody>() != null;
        bool holding = !released && (haveRod || lifting);
        bool tossing = !released && !haveRod && !lifting && inUse && awake;
        bool hooking = holding && inUse && haveRod && !lifting;

        if (holding) awake = true;
        if (released && awake && !thrown)
        {
            // CellEscape lets the rod go: the rope leaves the hand with the rod's toss velocity.
            thrown = true;
            restTimer = 0f;
            Vector3 v = GetComponent<Rigidbody>().linearVelocity * (1f / 120f);   // one substep
            for (int i = 0; i < points; i++) prev[i] = p[i] - v;
        }
        if (!awake)
            return;

        float dt = Mathf.Min(Time.deltaTime, 1f / 20f);
        int steps = Mathf.Max(1, Mathf.CeilToInt(dt * 120f));
        float h = dt / steps;
        // While tossing the rope is still in the fist; it leaves the hand when the rod gets its Rigidbody.
        Vector3 gripPin = (holding || tossing) && socket != null ? socket.position : transform.TransformPoint(gripAlong, 0f, 0f);
        Vector3 fistAxis = hand != null ? hand.right : Vector3.right;
        // Keep the rope running through the fist the same way round as it already does.
        float side = Vector3.Dot(p[gripIndex + 1] - p[gripIndex - 1], fistAxis);
        if (Mathf.Abs(side) > 0.001f) across = Mathf.Sign(side);
        Vector3 hookPin = transform.TransformPoint(hookLocal);
        Vector3 pinFrom = lastPin == Vector3.zero ? gripPin : lastPin;

        for (int k = 0; k < steps; k++)
        {
            float t = (k + 1f) / steps;
            Vector3 pin = Vector3.Lerp(pinFrom, gripPin, t);
            Integrate(h);
            for (int it = 0; it < iterations; it++)
            {
                if (holding || tossing)
                {
                    p[gripIndex] = pin;
                    p[gripIndex - 1] = pin - fistAxis * (across * segment * 0.9f);
                    p[gripIndex + 1] = pin + fistAxis * (across * segment * 0.9f);
                }
                if (hooking)
                    p[points - 1] = hookPin;
                Constrain();
                Floor();
            }
        }
        // On release the chain simply stops being pinned: Verlet keeps the velocity of the toss.
        lastPin = holding || tossing ? gripPin : Vector3.zero;

        if (thrown)
        {
            float speed = 0f;
            for (int i = 0; i < points; i++) speed = Mathf.Max(speed, (p[i] - prev[i]).magnitude / h);
            restTimer = speed < 0.02f ? restTimer + dt : 0f;
            if (restTimer > 1.2f) { awake = false; thrown = false; }
        }

        if (holding)
            CurlFingers();
        Rebuild();
    }

    private void Integrate(float h)
    {
        Vector3 g = Physics.gravity * (h * h);
        for (int i = 0; i < points; i++)
        {
            Vector3 v = (p[i] - prev[i]) * damping;
            prev[i] = p[i];
            p[i] += v + g;
        }
    }

    private void Constrain()
    {
        for (int i = 0; i < points - 1; i++)
        {
            Vector3 d = p[i + 1] - p[i];
            float len = d.magnitude;
            if (len < 1e-6f) continue;
            Vector3 fix = d * (0.5f * (len - segment) / len);
            p[i] += fix; p[i + 1] -= fix;
        }
        // light bending stiffness: a twisted sheet does not fold on itself
        for (int i = 1; i < points - 1; i++)
        {
            Vector3 mid = (p[i - 1] + p[i + 1]) * 0.5f;
            p[i] += (mid - p[i]) * 0.04f;
        }
    }

    private void Floor()
    {
        float y = floorY + radius;
        for (int i = 0; i < points; i++)
        {
            p[i].z = Mathf.Clamp(p[i].z, laneZ.x, laneZ.y);
            if (p[i].y < y)
            {
                p[i].y = y;
                // friction: slide less along the floor
                Vector3 slide = p[i] - prev[i]; slide.y = 0f;
                prev[i] += slide * floorFriction * 0.5f;
                prev[i].y = Mathf.Max(prev[i].y, y);
            }
        }
    }

    private void CurlFingers()
    {
        // Close the fist around the rope (the palm faces the hand's local -Z).
        foreach (Transform f in fingers)
            f.localRotation *= Quaternion.AngleAxis(-fingerCurl * (f.name.Contains("Proximal") ? 0.85f : 1f), Vector3.right);
    }

    private Vector3 Sample(float s, out Vector3 tangent)
    {
        float x = Mathf.Clamp01(s) * (points - 1);
        int i = Mathf.Min(points - 2, Mathf.FloorToInt(x));
        tangent = (p[i + 1] - p[i]).normalized;
        return Vector3.Lerp(p[i], p[i + 1], x - i);
    }

    private Vector3 lastUp = Vector3.up;

    private void Rebuild()
    {
        if (p == null) return;
        foreach (Part part in parts)
        {
            Vector3 at = Sample(part.s, out Vector3 tangent);
            if (tangent.sqrMagnitude < 1e-6f) continue;
            Vector3 up = Mathf.Abs(Vector3.Dot(tangent, Vector3.up)) > 0.98f ? Vector3.forward : Vector3.up;
            Quaternion frame = Quaternion.LookRotation(tangent, up);
            part.t.SetPositionAndRotation(at + frame * part.offset, frame * part.rotation);
        }
        BuildTube();
    }

    private Vector3[] verts;
    private int[] tris;
    const int Sides = 8;

    private void BuildTube()
    {
        if (verts == null)
        {
            verts = new Vector3[points * Sides];
            tris = new int[(points - 1) * Sides * 6];
            int n = 0;
            for (int i = 0; i < points - 1; i++)
                for (int j = 0; j < Sides; j++)
                {
                    int a = i * Sides + j, b = i * Sides + (j + 1) % Sides, c = a + Sides, d = b + Sides;
                    tris[n++] = a; tris[n++] = c; tris[n++] = b;
                    tris[n++] = b; tris[n++] = c; tris[n++] = d;
                }
        }
        Vector3 normal = Vector3.up;
        for (int i = 0; i < points; i++)
        {
            Vector3 t = (p[Mathf.Min(points - 1, i + 1)] - p[Mathf.Max(0, i - 1)]).normalized;
            normal = Vector3.ProjectOnPlane(normal, t);
            if (normal.sqrMagnitude < 1e-6f) normal = Vector3.ProjectOnPlane(Vector3.forward, t);
            normal.Normalize();
            Vector3 bin = Vector3.Cross(t, normal);
            for (int j = 0; j < Sides; j++)
            {
                float a = j * Mathf.PI * 2f / Sides;
                verts[i * Sides + j] = softRoot.InverseTransformPoint(p[i] + (normal * Mathf.Cos(a) + bin * Mathf.Sin(a)) * radius);
            }
        }
        tube.vertices = verts;
        if (tube.triangles.Length == 0) tube.triangles = tris;
        tube.RecalculateNormals();
        tube.RecalculateBounds();
    }
}
