using System.Collections;
using UnityEngine;

// DRAIN CONTROL on the dry platform. While the drain is open the water leaves as fast as the inlet
// brings it in (the swirl shows it). Pulling the lever closes the flap: the swirl stops, the lamp goes green.
public sealed class DrainControlLever : MonoBehaviour
{
    [SerializeField] private SideViewPlayer player;
    [SerializeField] private Transform handle;
    [SerializeField] private Transform flap;
    [SerializeField, Min(0.3f)] private float reach = 0.85f;
    [SerializeField, Min(0.2f)] private float pullSeconds = 1.5f;
    [SerializeField] private ParticleSystem swirl;
    [SerializeField] private ParticleSystem drainBubbles;
    [SerializeField] private Renderer indicator;
    [SerializeField] private Light indicatorLight;
    [SerializeField] private AudioSource leverSound;
    [SerializeField] private AudioSource drainSound;

    public bool IsClosed { get; private set; }

    // Loops down here are heard from where they are, not across the whole level.
    internal static void MakePositional(AudioSource source, float near, float far)
    {
        if (source == null) return;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = near;
        source.maxDistance = far;
        source.dopplerLevel = 0f;
    }
    public event System.Action Closed;

    private Coroutine pulling;
    private Quaternion handleRest, flapRest;
    private MaterialPropertyBlock block;
    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private void Awake()
    {
        if (handle != null) handleRest = handle.localRotation;
        if (flap != null) flapRest = flap.localRotation;
        block = new MaterialPropertyBlock();
        VentilationAudio.Fill(leverSound, VentilationAudio.Cue.Thump);
        VentilationAudio.Fill(drainSound, VentilationAudio.Cue.WaterRush);
        MakePositional(drainSound, 2.5f, 16f);
        SetClosed(false, true);
    }

    private bool InReach
    {
        get
        {
            if (player == null || !player.enabled) return false;
            Vector3 p = player.transform.position;
            return Mathf.Abs(p.x - transform.position.x) < reach && Mathf.Abs(p.y - transform.position.y) < 1.4f;
        }
    }

    private void Update()
    {
        if (drainSound != null)
            drainSound.volume = Mathf.MoveTowards(drainSound.volume, IsClosed || !SewerKeys.HeroInSewer ? 0f : 0.22f, Time.deltaTime * 0.6f);
        if (IsClosed || pulling != null || !InReach) return;
        SewerPrompt.Offer("E  Pull DRAIN CONTROL", 2);
        GameInput.OfferUse(transform);
        if (SideViewPlayer.CanReadInput && SewerKeys.Pressed(KeyCode.E))
            pulling = StartCoroutine(Pull());
    }

    private IEnumerator Pull()
    {
        player.enabled = false;
        var body = player.GetComponent<Rigidbody>();
        if (!body.isKinematic) body.linearVelocity = new Vector3(0f, body.linearVelocity.y, 0f);
        var motion = player.GetComponent<CellMotion>();
        if (motion != null) motion.Face(transform.position.x - player.transform.position.x);
        // Kamil's PullLeverOverhead: the handle comes down from head height.
        var bridge = player.GetComponentInChildren<PrisonerAnimatorBridge>();
        if (bridge != null) bridge.PlayAction("PullLeverOverhead", pullSeconds * 1.6f);
        for (float t = 0f; t < pullSeconds; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / pullSeconds);
            if (handle != null) handle.localRotation = handleRest * Quaternion.Euler(0f, 0f, -80f * k);
            if (motion != null) motion.SetHandTarget(handle != null ? handle.position + handle.up * 0.35f : transform.position, 0.9f);
            yield return null;
        }
        if (motion != null) motion.SetHandTarget(Vector3.zero, 0f);
        player.enabled = true;
        pulling = null;
        SetClosed(true, false);
        Closed?.Invoke();
    }

    public void SetClosed(bool closed, bool instant)
    {
        if (pulling != null) { StopCoroutine(pulling); pulling = null; if (player != null) player.enabled = true; }
        IsClosed = closed;
        if (handle != null && (instant || closed)) handle.localRotation = closed ? handleRest * Quaternion.Euler(0f, 0f, -80f) : handleRest;
        if (flap != null) flap.localRotation = closed ? flapRest * Quaternion.Euler(-88f, 0f, 0f) : flapRest;
        if (closed && !instant && leverSound != null && leverSound.clip != null) leverSound.PlayOneShot(leverSound.clip, 0.8f);
        Color lamp = closed ? new Color(0.25f, 1f, 0.45f) : new Color(1f, 0.12f, 0.06f);
        if (indicator != null)
        {
            indicator.GetPropertyBlock(block);
            block.SetColor(ColorId, lamp * 0.4f);
            block.SetColor(EmissionId, lamp * 2.2f);
            indicator.SetPropertyBlock(block);
        }
        if (indicatorLight != null) indicatorLight.color = lamp;
        if (swirl != null) { if (closed) swirl.Stop(true, ParticleSystemStopBehavior.StopEmitting); else swirl.Play(); }
        if (drainBubbles != null) { if (closed) drainBubbles.Stop(true, ParticleSystemStopBehavior.StopEmitting); else drainBubbles.Play(); }
        if (drainSound != null && drainSound.clip != null && !drainSound.isPlaying) drainSound.Play();
        if (instant && drainSound != null) drainSound.volume = 0f;
    }
}
