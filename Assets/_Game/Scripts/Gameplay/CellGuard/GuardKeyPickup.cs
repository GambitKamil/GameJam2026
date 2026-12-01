using System.Collections;
using UnityEngine;

// The guard's own ring of keys: a separate item from the gate key (made from a copy of the cell's key
// model, never the same object). It hangs out of sight on the guard, drops beside him when he goes down,
// and catches a little light so it can be found. Near it the context action reads "Pick up keys".
public sealed class GuardKeyPickup : MonoBehaviour
{
    [SerializeField] private SideViewPlayer player;
    [Tooltip("A key model to copy for the guard's ring (the cell's wall-hung key).")]
    [SerializeField] private Transform keyTemplate;
    [SerializeField] private float pickupReach = 0.8f;
    [SerializeField] private Color glintColor = new Color(1f, 0.92f, 0.76f);
    [SerializeField, Min(0f)] private float glintIntensity = 1.3f;

    private CellMotion motion;
    private PrisonerAnimatorBridge prisoner;
    private Transform ring;
    private Light glint;
    private PrisonSfx sound;
    private AudioClip keyDrop, keyRattle;
    private bool onFloor;
    private bool busy;

    public bool Held { get; private set; }
    public Transform Ring => ring;

    private void Awake()
    {
        motion = player.GetComponent<CellMotion>();
        prisoner = player.GetComponentInChildren<PrisonerAnimatorBridge>();
        sound = PrisonSfx.Create(transform, "Guard keys", 12f);
        keyDrop = PrisonSfx.Load("KeyDrop");
        keyRattle = PrisonSfx.Load("KeyRattle");
        if (keyTemplate != null)
        {
            // Visual copy only: no colliders, no scripts from the original.
            ring = Instantiate(keyTemplate.gameObject).transform;
            ring.name = "Guard Key Ring";
            foreach (var c in ring.GetComponentsInChildren<Component>(true))
                if (!(c is Transform) && !(c is MeshFilter) && !(c is Renderer))
                    Destroy(c);
            ring.localScale = keyTemplate.lossyScale * 1.05f;
            ring.gameObject.SetActive(false);
        }
    }

    public void Jingle(float volume = 0.55f) => sound.Play(keyRattle, volume);

    // Falls from the guard's belt to the floor at 'landing'.
    public IEnumerator Drop(Vector3 from, Vector3 landing)
    {
        if (ring == null) yield break;
        ring.gameObject.SetActive(true);
        ring.SetPositionAndRotation(from, Quaternion.Euler(0f, 30f, 80f));
        Quaternion rest = Quaternion.Euler(90f, 20f, 0f);
        const float fall = 0.38f;
        for (float t = 0f; t < fall; t += Time.deltaTime)
        {
            float k = t / fall;
            Vector3 p = Vector3.Lerp(from, landing, k);
            p.y = Mathf.Lerp(from.y, landing.y, k * k);
            ring.SetPositionAndRotation(p, Quaternion.Slerp(ring.rotation, rest, k * 0.5f) * Quaternion.Euler(0f, 0f, 400f * Time.deltaTime));
            yield return null;
        }
        ring.SetPositionAndRotation(landing, rest);
        sound.Play(keyDrop, 0.75f);
        onFloor = true;

        // A small glint so the ring reads on a phone screen; it breathes slowly until picked up.
        var go = new GameObject("Key Ring Glint");
        go.transform.SetParent(ring, false);
        go.transform.position = landing + new Vector3(0f, 0.18f, -0.25f);
        glint = go.AddComponent<Light>();
        glint.type = LightType.Point;
        glint.color = glintColor;
        glint.range = 0.75f;
        glint.shadows = LightShadows.None;
        glint.renderMode = LightRenderMode.ForcePixel;
    }

    private void Update()
    {
        if (glint != null)
        {
            glint.intensity = glintIntensity * (0.75f + 0.25f * Mathf.Sin(Time.time * 2.4f));
            glint.transform.position = ring.position + new Vector3(0f, 0.18f, -0.25f);
        }
        if (!onFloor || Held || busy || !SideViewPlayer.CanReadInput || GameOverScreen.Showing || motion.Busy)
            return;
        if (Mathf.Abs(player.transform.position.x - ring.position.x) > pickupReach || !player.IsGrounded)
            return;
        GameInput.OfferUse(ring.position, 0.3f);
        if (GameInput.GetKeyDown(KeyCode.E))
            StartCoroutine(PickUp());
    }

    private IEnumerator PickUp()
    {
        busy = true;
        player.SetDoorwayWalk(true);
        motion.Face(ring.position.x - player.transform.position.x);
        if (prisoner != null && prisoner.HasState("PickUpKey"))
            prisoner.PlayAction("PickUpKey", 1.2f);
        else
            motion.PlayLibraryGesture(CellAnimationLibrary.Motion.FloorPickup, 1.1f);
        yield return new WaitForSeconds(0.55f);
        Transform palm = prisoner != null ? prisoner.KeySocket : null;
        Vector3 start = ring.position;
        for (float t = 0f; t < 0.22f; t += Time.deltaTime)
        {
            Vector3 hand = palm != null ? palm.position : motion.HandPosition;
            ring.position = Vector3.Lerp(start, hand, Mathf.SmoothStep(0f, 1f, t / 0.22f));
            yield return null;
        }
        if (palm != null)
        {
            ring.SetParent(palm, true);
            ring.localPosition = Vector3.zero;
        }
        sound.Play(keyRattle, 0.7f);
        Haptics.Play(Haptics.Strength.Light);
        if (glint != null) Destroy(glint.gameObject);
        onFloor = false;
        Held = true;
        yield return new WaitForSeconds(0.5f);
        motion.EndAction();
        player.SetDoorwayWalk(false);
        busy = false;
    }
}
