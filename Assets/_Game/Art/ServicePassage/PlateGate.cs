using UnityEngine;

// A floor plate that lifts the service gate while something heavy stands on it.
// The prisoner can test it with his own weight; only the cart keeps it down when he walks away.
public sealed class PlateGate : MonoBehaviour
{
    [SerializeField] private Transform plate;
    [SerializeField] private Transform tread;
    [SerializeField] private Transform leaf;
    [SerializeField] private BoxCollider blocker;
    [SerializeField] private Transform player;
    [SerializeField] private ServiceCart cart;
    [SerializeField] private ParticleSystem closingDust;
    [SerializeField] private float plateHalfWidth = 0.85f;
    [SerializeField] private float treadDepth = 0.03f;
    [SerializeField] private float liftHeight = 2.35f;
    [SerializeField] private float liftSpeed = 1.5f;
    [SerializeField] private float dropSpeed = 3.2f;

    private Vector3 treadRest;
    private Vector3 leafRest;
    private float open;
    private bool wasPressed;
    private int motionDirection;
    private PrisonSfx plateSound;
    private PrisonSfx gateSound;
    private AudioClip click;
    private AudioClip lift;
    private AudioClip lower;

    public bool Pressed { get; private set; }
    public bool CartOnPlate { get; private set; }
    public float Openness => open;
    public float PlateX => plate.position.x;
    public float GateX => leaf.position.x;

    private void Awake()
    {
        treadRest = tread.localPosition;
        leafRest = leaf.localPosition;
        plateSound = PrisonSfx.Create(plate, "Pressure plate sound", 14f);
        gateSound = PrisonSfx.Create(leaf.parent, "Gate motor", 18f);
        gateSound.transform.position = leaf.position;
        click = PrisonSfx.Load("PlateClick");
        lift = PrisonSfx.Load("GateLift");
        lower = PrisonSfx.Load("GateLower");
    }

    public void ResetGate(bool cartHolds)
    {
        open = cartHolds ? 1f : 0f;
        Pressed = wasPressed = CartOnPlate = cartHolds;
        motionDirection = 0;
        gateSound.Stop();
        plateSound.Stop();
        Apply();
    }

    private void Update()
    {
        if (Time.deltaTime <= 0f)
            return;

        float plateX = plate.position.x;
        CartOnPlate = cart != null && Mathf.Abs(cart.X - plateX) <= plateHalfWidth - cart.HalfLength * 0.45f;
        bool standing = player != null && Mathf.Abs(player.position.x - plateX) <= plateHalfWidth - 0.1f
            && player.position.y < plate.position.y + 1.2f;
        Pressed = CartOnPlate || standing;
        if (Pressed != wasPressed)
        {
            plateSound.Play(click, Pressed ? 0.52f : 0.30f);
            wasPressed = Pressed;
        }

        // Never close on the prisoner standing under the raised leaf. Leaning on the shut gate does not count.
        bool underLeaf = blocker == null || !blocker.enabled;
        float doorway = (blocker != null ? blocker.size.x * 0.5f : 0.2f) + 0.45f;
        bool inDoorway = player != null && underLeaf && Mathf.Abs(player.position.x - leaf.position.x) < doorway;
        float goal = Pressed || (inDoorway && open > 0.05f) ? 1f : 0f;
        float before = open;
        open = Mathf.MoveTowards(open, goal, Time.deltaTime * (goal > open ? liftSpeed : dropSpeed) / liftHeight);
        int direction = open > before ? 1 : open < before ? -1 : 0;
        if (direction != 0 && direction != motionDirection)
        {
            gateSound.Stop();
            gateSound.Play(direction > 0 ? lift : lower, 0.72f);
        }
        motionDirection = direction;
        Apply();
        if (direction < 0 && open == 0f && closingDust != null)
            closingDust.Play();
    }

    private void Apply()
    {
        tread.localPosition = treadRest + Vector3.down * (Pressed ? treadDepth : 0f);
        float eased = open * open * (3f - 2f * open);
        leaf.localPosition = leafRest + Vector3.up * (liftHeight * eased);
        if (blocker != null) blocker.enabled = open < 0.72f;
    }
}
