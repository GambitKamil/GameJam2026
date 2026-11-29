using UnityEngine;

// Everything that changes when the prisoner is below the laundry and when his head goes under:
// the camera drops to follow him through the sewer (tighter limits, flatter angle), the grade turns
// teal and wobbles under water, the fog closes in and every sound is muffled by a low-pass filter.
[DefaultExecutionOrder(260)]
public sealed class UnderwaterEffectsController : MonoBehaviour
{
    [SerializeField] private SideViewPlayer player;
    [SerializeField] private SwimmingController swimmer;
    [SerializeField] private WaterController water;
    [SerializeField] private SideViewCamera rig;
    [SerializeField] private KitchenGrade grade;
    [SerializeField] private AudioLowPassFilter lowPass;
    [SerializeField] private ZoneAtmosphere atmosphere;

    [Header("Sewer camera")]
    [Tooltip("Body centre below this Y counts as being in the sewer.")]
    [SerializeField] private float sewerBelowY = -0.45f;
    [SerializeField] private Vector2 sewerLimits = new Vector2(31.2f, 47.3f);
    [SerializeField] private float sewerHeightOffset = 0.95f;
    [SerializeField] private float sewerPitch = 5f;
    [SerializeField, Min(0.02f)] private float fallSmoothTime = 0.12f;
    [SerializeField, Min(0.02f)] private float swimSmoothTime = 0.42f;

    [Header("Under water")]
    [SerializeField, Min(10f)] private float muffledCutoff = 750f;
    [SerializeField, Min(0.1f)] private float blendSpeed = 3.5f;

    public bool InSewer { get; private set; }
    public float Underwater { get; private set; }

    private Rigidbody body;
    private bool defaultFollow;
    private float defaultOffset, defaultSmooth;
    private Vector2 defaultLimits;
    private bool defaultKeepFrame;
    private Quaternion defaultRotation;
    private float sewerBlend;

    private void Awake()
    {
        body = player.GetComponent<Rigidbody>();
        defaultRotation = rig.transform.rotation;
    }

    private void Start()
    {
        defaultFollow = rig.FollowHeight;
        defaultOffset = rig.HeightOffset;
        defaultSmooth = rig.HeightSmoothTime;
        defaultLimits = rig.HorizontalLimits;
        defaultKeepFrame = rig.KeepFrameInsideLevel;
        SewerKeys.HeroInSewer = false;
    }

    private void OnDestroy() => SewerKeys.HeroInSewer = false;

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        Vector3 p = body.position;
        bool inSewer = p.y < sewerBelowY && water.InRoom(p);
        if (inSewer != InSewer)
        {
            InSewer = inSewer;
            SewerKeys.HeroInSewer = inSewer;
            if (inSewer)
            {
                rig.FollowHeight = true;
                rig.HeightOffset = sewerHeightOffset;
                rig.HorizontalLimits = sewerLimits;
                // The sewer runs past the kitchen's right wall: the kitchen frame bounds do not apply here.
                rig.KeepFrameInsideLevel = false;
            }
            else
            {
                rig.FollowHeight = defaultFollow;
                rig.HeightOffset = defaultOffset;
                rig.HorizontalLimits = defaultLimits;
                rig.KeepFrameInsideLevel = defaultKeepFrame;
                rig.HeightSmoothTime = defaultSmooth;
            }
        }
        if (InSewer)
        {
            bool falling = !swimmer.IsSwimming && !body.isKinematic && body.linearVelocity.y < -2.5f;
            rig.HeightSmoothTime = Mathf.MoveTowards(rig.HeightSmoothTime, falling ? fallSmoothTime : swimSmoothTime, dt * (falling ? 4f : 0.5f));
        }

        // A flatter look while down there; the laundry keeps its high three-quarter angle.
        sewerBlend = Mathf.MoveTowards(sewerBlend, InSewer ? 1f : 0f, dt * 1.2f);
        Quaternion flat = Quaternion.Euler(sewerPitch, defaultRotation.eulerAngles.y, 0f);
        rig.transform.rotation = Quaternion.Slerp(defaultRotation, flat, Mathf.SmoothStep(0f, 1f, sewerBlend));

        float under = swimmer.IsSwimming && swimmer.HeadUnder ? 1f : 0f;
        Underwater = Mathf.MoveTowards(Underwater, under, dt * blendSpeed);
        if (grade != null) grade.Underwater = Underwater;
        if (lowPass != null)
        {
            lowPass.enabled = Underwater > 0.01f;
            lowPass.cutoffFrequency = Mathf.Lerp(22000f, muffledCutoff, Mathf.Pow(Underwater, 0.5f));
        }
        if (atmosphere != null)
        {
            atmosphere.SewerBlend = sewerBlend;
            atmosphere.UnderwaterBlend = Underwater;
        }
    }
}
