using System.Collections;
using UnityEngine;

// The steel double door at the end of the laundry. E in front of it: the prisoner takes the handle
// (Kamil's OpenDoor clip), both leaves swing away from him, he walks through and the level ends
// (FreezerEscape's exit marker sits just inside the doorway).
public sealed class LaundryExitDoor : MonoBehaviour
{
    [SerializeField] private SideViewPlayer player;
    [Tooltip("Hinge pivots; each leaf swings by its own angle (degrees about Y).")]
    [SerializeField] private Transform backLeaf;
    [SerializeField] private Transform frontLeaf;
    [SerializeField] private float backOpenAngle = -92f;
    [SerializeField] private float frontOpenAngle = 92f;
    [SerializeField] private Collider blocker;
    [SerializeField] private Transform approach;
    [SerializeField] private Transform through;
    [SerializeField] private Transform handle;
    [SerializeField, Min(0.2f)] private float reach = 0.85f;
    [SerializeField, Min(0.3f)] private float openSeconds = 1.3f;
    [SerializeField] private AudioSource latch;
    [SerializeField] private AudioSource hinge;

    public bool Opened { get; private set; }

    private Rigidbody body;
    private Quaternion backRest, frontRest;
    private bool busy;

    private void Awake()
    {
        body = player.GetComponent<Rigidbody>();
        backRest = backLeaf.localRotation;
        frontRest = frontLeaf.localRotation;
        VentilationAudio.Fill(latch, VentilationAudio.Cue.Click);
        VentilationAudio.Fill(hinge, VentilationAudio.Cue.Creak);
    }

    private bool InFront
    {
        get
        {
            if (!player.enabled || body.isKinematic) return false;
            Vector3 p = body.position;
            return Mathf.Abs(p.x - approach.position.x) < reach && p.y > -0.5f && p.y < 2.5f;
        }
    }

    private void Update()
    {
        if (Opened || busy || !InFront) return;
        SewerPrompt.Offer("E  Open the door", 3);
        GameInput.OfferUse(transform);
        if (SideViewPlayer.CanReadInput && SewerKeys.Pressed(KeyCode.E))
            StartCoroutine(Open());
    }

    private IEnumerator Open()
    {
        busy = true;
        player.SetDoorwayWalk(true);
        var motion = player.GetComponent<CellMotion>();
        var model = player.GetComponentInChildren<PrisonerAnimatorBridge>();
        motion.Face(1f);
        // Step up to the handle only if he is short of it (never backwards).
        if (approach.position.x > body.position.x)
            yield return Walk(approach.position, 1.6f);

        model?.PlayAction("OpenDoor", openSeconds);
        if (model == null) motion.PlayLibraryGesture(CellAnimationLibrary.Motion.Interact, 0.3f);
        bool latched = false;
        for (float t = 0f; t < openSeconds; t += Time.deltaTime)
        {
            float k = t / openSeconds;
            // Reach for the handle, then push the leaves away from him.
            motion.SetHandTarget(handle.position, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 0.35f, k)) *
                (1f - Mathf.InverseLerp(0.7f, 0.95f, k)));
            if (!latched && k > 0.32f)
            {
                latched = true;
                if (latch != null && latch.clip != null) latch.PlayOneShot(latch.clip, 0.8f);
                if (hinge != null && hinge.clip != null) hinge.PlayOneShot(hinge.clip, 0.55f);
            }
            float swing = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, k));
            backLeaf.localRotation = backRest * Quaternion.Euler(0f, backOpenAngle * swing, 0f);
            frontLeaf.localRotation = frontRest * Quaternion.Euler(0f, frontOpenAngle * swing * 0.92f, 0f);
            if (k > 0.6f && blocker != null) blocker.enabled = false;
            yield return null;
        }
        if (blocker != null) blocker.enabled = false;
        motion.SetHandTarget(handle.position, 0f);
        motion.EndAction();
        Opened = true;

        // Through the doorway and straight to black; the level exit just inside it hands over to the
        // next scene (no empty room behind the door, no pause).
        if (SewerPrompt.Hud != null)
            StartCoroutine(SewerPrompt.Hud.FadeTo(1f, 0.4f));
        yield return Walk(through.position, 1.8f);
        busy = false;
    }

    private IEnumerator Walk(Vector3 target, float speed)
    {
        Vector3 start = body.position;
        target.y = start.y;
        target.z = start.z;
        float duration = Mathf.Abs(target.x - start.x) / speed;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            player.PlaceInDoorway(Vector3.Lerp(start, target, t / duration), Quaternion.identity, stepping: true);
            yield return null;
        }
        player.PlaceInDoorway(target, Quaternion.identity);
    }
}
