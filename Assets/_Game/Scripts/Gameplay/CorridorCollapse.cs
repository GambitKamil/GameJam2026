using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// The technical corridor behind the lift gate gives way.
// Past the gate (checkpoint 1) a scripted accident plays: creak, shaking pipes, dust, flickering lamps, a burst
// steam main, a heavy impact, part of the ceiling falls, red emergency light. Then the collapse chases the hero
// to the right with the guard running behind it: a falling pipe (jump), a steam jet (time it), a fallen beam
// (duck or slide), a floor that drops into a shaft (checkpoint 2 before it), a chain over the shaft (ChainSwing),
// and a final collapse that seals the way behind him before the KITCHEN door.
// The hero keeps control throughout. Dying here never sends him back through the cart puzzle: the scene is put
// back to the last checkpoint (objects, lamps, sounds, guard, chain, triggers).
// Built by Tools > Corridor > Build Collapse Zone.
[DefaultExecutionOrder(60)]
public sealed class CorridorCollapse : MonoBehaviour
{
    [Header("Scene")]
    [SerializeField] private SideViewPlayer player;
    [SerializeField] private PassageEscape escape;
    [SerializeField] private PassagePatrol guard;
    [SerializeField] private SideViewCamera view;
    [SerializeField] private ChainSwing chain;

    [Header("Checkpoints and triggers")]
    [SerializeField] private float checkpoint1X = 33.7f;
    [SerializeField] private float triggerX = 34.8f;
    [SerializeField] private float checkpoint2X = 95.5f;
    [SerializeField] private float checkpoint2FrontGap = 9.5f;
    [SerializeField] private float guardRestartX = 14f;
    [Tooltip("After a respawn the collapse holds still this long so he can get his bearings.")]
    [SerializeField] private float respawnGrace = 1.5f;

    [Header("Chase")]
    [SerializeField] private float runMultiplier = 1.85f;
    [SerializeField] private float jumpSpeed = 5.4f;
    [Tooltip("Collapse speed in m/s while the hero keeps ahead.")]
    [SerializeField] private float collapseSpeed = 3.1f;
    [Tooltip("Gap the collapse closes to when he gets further ahead.")]
    [SerializeField] private float collapseLead = 9f;
    [SerializeField] private float frontStartX = 33.4f;
    [SerializeField] private float frontEndX = 101.6f;
    [SerializeField] private float guardSpeed = 4.3f;
    [SerializeField] private float guardStopX = 101.2f;

    [Header("Falling objects (seconds)")]
    [SerializeField] private float pipeFallTime = 0.5f;
    [SerializeField] private float beamFallTime = 0.55f;
    [SerializeField] private float rubbleFallTime = 0.4f;
    [SerializeField] private float finalStagger = 0.09f;

    [Header("Steam jet (seconds)")]
    [SerializeField] private float steamPause = 1.6f;
    [SerializeField] private float steamWarningTime = 0.8f;
    [SerializeField] private float steamBlastTime = 1.3f;

    [Header("Look and feel")]
    [SerializeField, Range(0f, 2f)] private float shakeIntensity = 1f;
    [SerializeField, Range(0f, 2f)] private float particleIntensity = 1f;
    [SerializeField, Range(0f, 3f)] private float emergencyBrightness = 1f;
    [SerializeField] private float pitZoomOut = 2.2f;
    [SerializeField] private float chainZoomOut = 4f;

    [Header("Accident")]
    [SerializeField] private Transform[] shakingPipes;
    [SerializeField] private Transform[] swinging;
    [SerializeField] private Transform[] fans;
    [SerializeField] private Light[] lamps;
    [SerializeField] private Light[] beacons;
    [SerializeField] private Light[] emergencyFill;
    [SerializeField] private Transform burstPipe;
    [SerializeField] private ParticleSystem burstSteam;
    [SerializeField] private Transform[] fallingCeiling;
    [SerializeField] private Transform[] rubble;
    [SerializeField] private Transform[] finalPieces;

    [Header("Obstacles")]
    [SerializeField] private Transform fallingPipe;
    [SerializeField] private float pipeTriggerX = 49.4f;
    [SerializeField] private float steamX = 68f;
    [SerializeField] private float steamHalfWidth = 0.7f;
    [SerializeField] private ParticleSystem steamJet;
    [SerializeField] private ParticleSystem steamWarning;
    [SerializeField] private Light steamLight;
    [SerializeField] private Light steamWarningLight;
    [SerializeField] private Transform beam;
    [SerializeField] private Collider[] beamColliders;
    [SerializeField] private float beamTriggerX = 79f;
    [SerializeField] private float beamHalfWidth = 0.6f;
    [SerializeField] private Transform[] pitChunks;
    [SerializeField] private Collider[] pitColliders;
    [SerializeField] private float pitStartX = 102f;
    [SerializeField] private float pitEndX = 111f;
    [SerializeField] private float pitTriggerX = 98.4f;
    [SerializeField] private float kitchenDoorX = 122f;

    [Header("Effects")]
    [SerializeField] private ParticleSystem dust;
    [SerializeField] private ParticleSystem sparks;
    [SerializeField] private ParticleSystem steamPuffs;
    [SerializeField] private Material[] debrisMaterials;

    private const float CeilingY = 3.65f;

    private enum Phase { Waiting, Accident, Chase, Final }

    private struct Pose
    {
        public Vector3 position;
        public Quaternion rotation;
        public static Pose Of(Transform t) => new Pose { position = t.position, rotation = t.rotation };
        public void Apply(Transform t) => t.SetPositionAndRotation(position, rotation);
    }

    private sealed class Faller
    {
        public Transform target;
        public Vector3 from, to;
        public Quaternion fromRotation, toRotation;
        public float start, duration, bounce;
        public System.Action landed;
        public bool hideAtEnd;
    }

    private Phase phase;
    private int checkpoint;
    private Rigidbody body;
    private Collider heroCollider;
    private float front;
    private float guardX;
    private int nextRubble;
    private float shake;
    private float vibration;
    private bool flicker, emergency, dead;
    private bool pipeDropped, beamDropped, pitOpened, beamPassable;
    private bool chainHintDone;
    private float steamClock;
    private int steamStage;
    private bool steamRunning;
    private float runHintUntil;
    private string note;
    private float noteUntil;
    private float debrisClock, drizzleClock, dropClock, trickleClock;
    private float dimFactor = 1f;
    private float dimUntil;
    private float zoom, zoomVelocity;
    private float fade;
    private string deathReason;
    private float finalAt;
    private float initialRun, initialJump;
    private Vector3 heroStart;
    private float frontHoldUntil;

    private Vector3[] pipeBase;
    private Quaternion[] swingBase;
    private float[] lampBase;
    private bool[] lampDead;
    private float[] lampFlashUntil;
    private float[] beaconBase, fillBase;
    private float steamLightBase;

    private Pose burstFrom, burstTo, pipeFrom, pipeTo, beamFrom, beamTo;
    private Pose[] ceilingFrom, ceilingTo, rubbleTo, finalTo, pitFrom;

    private PrisonSfx oneShots, creakSound, rumbleSound, sirenSound, musicSound, hissSound, sparkSound, breathSound, humSound;
    private AudioClip[] waterDrops;
    private int nextDrop;
    private readonly List<Faller> fallers = new List<Faller>();
    private readonly List<GameObject> spawned = new List<GameObject>();
    private GUIStyle caption, warning, big;
    private readonly GUIContent content = new GUIContent();

    private float HeroX => body.position.x;

    // ---------------------------------------------------------------- setup

    private void Awake()
    {
        body = player.GetComponent<Rigidbody>();
        heroCollider = player.GetComponent<Collider>();
        heroStart = body.position;
        if (view == null && Camera.main != null) view = Camera.main.GetComponent<SideViewCamera>();

        pipeBase = new Vector3[shakingPipes.Length];
        for (int i = 0; i < shakingPipes.Length; i++) pipeBase[i] = shakingPipes[i].localPosition;
        swingBase = new Quaternion[swinging.Length];
        for (int i = 0; i < swinging.Length; i++) swingBase[i] = swinging[i].localRotation;
        lampBase = new float[lamps.Length];
        lampDead = new bool[lamps.Length];
        lampFlashUntil = new float[lamps.Length];
        for (int i = 0; i < lamps.Length; i++) lampBase[i] = lamps[i].intensity;
        beaconBase = new float[beacons.Length];
        for (int i = 0; i < beacons.Length; i++) beaconBase[i] = beacons[i].intensity;
        fillBase = new float[emergencyFill.Length];
        for (int i = 0; i < emergencyFill.Length; i++) fillBase[i] = emergencyFill[i].intensity;
        if (steamLight != null) steamLightBase = steamLight.intensity;

        // Everything that falls is authored where it lands. Remember both ends of every move.
        burstFrom = Pose.Of(burstPipe);
        burstTo = new Pose { position = burstPipe.position + Vector3.down * 0.35f, rotation = burstPipe.rotation * Quaternion.Euler(0f, 0f, -14f) };
        pipeTo = Pose.Of(fallingPipe);
        pipeFrom = new Pose { position = new Vector3(pipeTo.position.x, CeilingY - 0.45f, pipeTo.position.z), rotation = pipeTo.rotation };
        beamTo = Pose.Of(beam);
        beamFrom = new Pose { position = beamTo.position + Vector3.up * 1.0f, rotation = beamTo.rotation };
        ceilingTo = Capture(fallingCeiling);
        ceilingFrom = new Pose[fallingCeiling.Length];
        for (int i = 0; i < ceilingTo.Length; i++)
            ceilingFrom[i] = new Pose { position = new Vector3(ceilingTo[i].position.x, CeilingY, ceilingTo[i].position.z), rotation = Quaternion.Euler(0f, ceilingTo[i].rotation.eulerAngles.y, 0f) };
        System.Array.Sort(rubble, (a, b) => a.position.x.CompareTo(b.position.x));
        rubbleTo = Capture(rubble);
        finalTo = Capture(finalPieces);
        pitFrom = Capture(pitChunks);

        initialRun = player.RunMultiplier;
        initialJump = player.JumpSpeed;
        chain.Landed += OnChainLanded;
        chain.Released += () => chainHintDone = true;
        ResetScene(0);
    }

    private static Pose[] Capture(Transform[] items)
    {
        var poses = new Pose[items.Length];
        for (int i = 0; i < items.Length; i++) poses[i] = Pose.Of(items[i]);
        return poses;
    }

    private void Start()
    {
        oneShots = PrisonSfx.Create(transform, "Collapse one-shots");
        creakSound = PrisonSfx.Create(transform, "Collapse creak");
        rumbleSound = PrisonSfx.Create(transform, "Collapse rumble");
        sirenSound = PrisonSfx.Create(transform, "Emergency siren");
        musicSound = PrisonSfx.Create(transform, "Chase music");
        sparkSound = PrisonSfx.Create(transform, "Sparks");
        breathSound = PrisonSfx.Create(transform, "Hero breathing");
        humSound = PrisonSfx.Create(transform, "Pipe hum");
        if (steamJet != null) hissSound = PrisonSfx.Create(steamJet.transform, "Steam jet hiss", 16f);
        waterDrops = PrisonSfx.LoadAll("WaterDrops");
    }

    private void OnDisable()
    {
        if (view != null) view.Shake = Vector3.zero;
    }

    // ---------------------------------------------------------------- frame

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        UpdatePipes(dt);
        UpdateFallers();
        UpdateLamps(dt);
        UpdateSteam(dt);
        if (!dead)
        {
            if (checkpoint < 1 && HeroX > checkpoint1X)
            {
                // Past the gate the guard already knows: no more stealth defeat from here on.
                checkpoint = 1;
                escape.ChaseActive = true;
            }
            if (phase == Phase.Waiting && checkpoint >= 1 && HeroX > triggerX && SideViewPlayer.CanReadInput)
                StartCoroutine(Accident());
            if (phase == Phase.Chase)
            {
                UpdateFront(dt);
                UpdateGuard(dt);
                UpdateObstacles();
                if (checkpoint < 2 && HeroX > checkpoint2X && !pitOpened)
                {
                    checkpoint = 2;
                    Note("Checkpoint", 1.4f);
                }
            }
            else if (phase == Phase.Final)
                UpdateAftermath(dt);
        }
        UpdateAudio();
        UpdateCamera(dt);
    }

    // ---------------------------------------------------------------- accident

    private IEnumerator Accident()
    {
        phase = Phase.Accident;
        creakSound.Play(CollapseSounds.Creak, 0.5f);
        yield return new WaitForSeconds(0.6f);
        vibration = 0.012f;
        humSound.PlayLoop(CollapseSounds.Hum, 0.18f);
        yield return new WaitForSeconds(0.6f);
        for (int i = 0; i < 5; i++)
            Dust(new Vector3(HeroX + Random.Range(-2f, 7f), CeilingY - 0.1f, Random.Range(-0.8f, 1.6f)), 14, falling: true);
        oneShots.Play(CollapseSounds.Crack, 0.35f);
        yield return new WaitForSeconds(0.6f);
        flicker = true;
        sparkSound.Play(CollapseSounds.Sparks, 0.4f);
        yield return new WaitForSeconds(0.9f);

        // The steam main bursts a few metres ahead of him.
        vibration = 0.03f;
        Fall(burstPipe, burstTo, 0.25f, 0f);
        oneShots.Play(CollapseSounds.Burst, 1f);
        Kick(0.32f);
        if (burstSteam != null) burstSteam.Play();
        yield return new WaitForSeconds(0.35f);

        oneShots.Play(CollapseSounds.HeavyImpact, 1f);
        Kick(0.55f);
        for (int i = 0; i < fallingCeiling.Length; i++)
        {
            int index = i;
            Fall(fallingCeiling[i], ceilingTo[i], 0.42f + 0.07f * i, 0.06f, () => Landed(fallingCeiling[index].position, 0.4f, 18));
        }
        yield return new WaitForSeconds(0.35f);

        // Emergency: the white lamps sag, red beacons start turning, the siren and the music come in.
        SetEmergency(true);
        StartChaseAudio();
        player.SetMoves(runMultiplier, jumpSpeed);
        player.SlideAllowed = true;
        runHintUntil = Time.time + 3f;
        // However slowly he walked in, the collapse starts well behind him.
        front = Mathf.Min(frontStartX, HeroX - collapseLead);
        guardX = guard.transform.position.x;
        phase = Phase.Chase;
        steamRunning = true;
    }

    private void SetEmergency(bool on)
    {
        emergency = on;
        for (int i = 0; i < beacons.Length; i++) beacons[i].enabled = on;
        for (int i = 0; i < emergencyFill.Length; i++) emergencyFill[i].enabled = on;
    }

    private void StartChaseAudio()
    {
        sirenSound.PlayLoop(PrisonSfx.Load("FacilityFailureAlarm"), 0.16f);
        AudioClip music = Resources.Load<AudioClip>("PauseMenu/TensionMusic");
        if (music != null) musicSound.PlayLoop(music, 0.35f);
        rumbleSound.PlayLoop(CollapseSounds.Rumble, 0.4f);
        breathSound.PlayLoop(CollapseSounds.Breath, 0.2f);
        humSound.PlayLoop(CollapseSounds.Hum, 0.12f);
    }

    // ---------------------------------------------------------------- chase

    private bool OnChain => chain.Hanging || chain.Climbing || chain.InFlight;

    private void UpdateFront(float dt)
    {
        float gap = HeroX - front;
        if (front < frontEndX && Time.time >= frontHoldUntil)
        {
            // Steady, but it closes in when the hero gets far ahead: always close enough to hear.
            float speed = Mathf.Min(9f, collapseSpeed + Mathf.Max(0f, gap - collapseLead) * 0.7f);
            front = Mathf.Min(frontEndX, front + speed * dt);
            while (nextRubble < rubble.Length && rubbleTo[nextRubble].position.x < front + 0.4f)
                DropRubble(nextRubble++);
            for (int i = 0; i < lamps.Length; i++)
                if (!lampDead[i] && lampFlashUntil[i] == 0f && lamps[i].transform.position.x < front + 0.6f)
                    BreakLamp(i);
        }

        debrisClock -= dt;
        if (debrisClock <= 0f)
        {
            bool atEdge = front >= frontEndX;
            debrisClock = atEdge ? Random.Range(0.3f, 0.7f) : Random.Range(0.08f, 0.2f);
            SpawnDebris(new Vector3(front + Random.Range(-0.6f, atEdge ? 0.3f : 1.6f), CeilingY - 0.2f, Random.Range(-1.3f, 1.8f)));
            if (!atEdge && Random.value < 0.6f)
                Dust(new Vector3(front + Random.Range(-0.6f, 0.8f), Random.Range(0.3f, 2.6f), Random.Range(-1f, 1.8f)), 3, falling: false);
        }
        // Grit drizzles from the ceiling around him; over the shaft small pieces keep falling.
        drizzleClock -= dt;
        if (drizzleClock <= 0f)
        {
            drizzleClock = Random.Range(0.15f, 0.4f);
            Dust(new Vector3(HeroX + Random.Range(-3f, 6f), CeilingY - 0.05f, Random.Range(-0.6f, 1.6f)), 4, falling: true);
            if (OnChain && Random.value < 0.5f)
                SpawnDebris(new Vector3(HeroX + Random.Range(-2.5f, 2.5f), 7.5f, Random.Range(-0.5f, 1.5f)));
        }

        float near = Mathf.Clamp01(1f - (gap - 1f) / 10f);
        shake = Mathf.Max(shake, (OnChain ? 0.006f : 0.012f + 0.05f * near) * shakeIntensity);

        if (!OnChain)
        {
            if (gap < 0.35f) Die("Crushed by the collapse");
            else if (body.position.y < -1.6f) Die("Fell into the shaft");
        }
        else if (body.position.y < -2.5f && !chain.Hanging && !chain.Climbing)
            Die("Fell into the shaft");
    }

    private void UpdateGuard(float dt)
    {
        guardX = Mathf.Min(guardX + guardSpeed * dt, front - 1.4f, guardStopX);
        guard.Chase(guardX, player.transform.position + Vector3.up * 1.0f);
        if (!OnChain && HeroX - guardX < 0.8f && guardX < guardStopX - 0.01f)
            Die("Caught");
    }

    private void UpdateObstacles()
    {
        float x = HeroX;

        // 1. A cross pipe drops in front of him: jump it.
        if (!pipeDropped && x > pipeTriggerX)
        {
            pipeDropped = true;
            creakSound.Play(CollapseSounds.Creak, 0.5f);
            Fall(fallingPipe, pipeTo, pipeFallTime, 0.1f, () =>
            {
                oneShots.Play(CollapseSounds.Impact, 1f);
                Kick(0.45f);
                Landed(fallingPipe.position, 0.6f, 26);
                Sparks(fallingPipe.position + new Vector3(0f, 0.1f, -0.6f), 40);
                for (int i = 0; i < 4; i++)
                    SpawnDebris(fallingPipe.position + new Vector3(Random.Range(-0.6f, 0.6f), 0.8f, Random.Range(-1f, 1f)));
                if (Mathf.Abs(HeroX - pipeTo.position.x) < 0.75f && body.position.y < 1.6f)
                    Die("Crushed by the pipe");
            });
        }

        // 3. A beam with the slab on it comes down and leaves a crawl gap: duck or slide under.
        if (!beamDropped && x > beamTriggerX)
        {
            beamDropped = true;
            creakSound.Play(CollapseSounds.Creak, 0.7f);
            Fall(beam, beamTo, beamFallTime, 0.05f, () =>
            {
                oneShots.Play(CollapseSounds.HeavyImpact, 1f);
                oneShots.Play(CollapseSounds.Crack, 0.7f);
                Kick(0.7f);
                Landed(beam.position + Vector3.down * 0.4f, 1.2f, 40);
                Sparks(beam.position + new Vector3(-0.4f, 0.6f, -0.8f), 50);
                if (Mathf.Abs(HeroX - beamTo.position.x) < beamHalfWidth + 0.3f && !player.Crouching)
                    Die("Crushed by the beam");
            });
        }
        if (beamDropped && beamColliders != null)
        {
            float d = Mathf.Abs(x - beamTo.position.x);
            bool inside = d < beamHalfWidth + 0.45f;
            if (!beamPassable && player.Crouching && d < beamHalfWidth + 1.1f)
                SetBeamPassable(true);
            if (beamPassable)
            {
                player.ForceCrouch = inside;
                if (!inside && !player.Crouching) SetBeamPassable(false);
            }
        }
        if (player.Sliding && player.IsGrounded && Random.value < 0.6f * particleIntensity)
            Dust(player.transform.position + new Vector3(-0.2f, -0.82f, 0f), 2, falling: false);

        // 4. The floor ahead drops into the cable shaft: a running jump reaches the chain, nothing reaches the far side.
        if (!pitOpened && x > pitTriggerX)
        {
            pitOpened = true;
            oneShots.Play(CollapseSounds.Crack, 1f);
            oneShots.Play(CollapseSounds.Debris, 1f);
            oneShots.Play(CollapseSounds.HeavyImpact, 0.9f);
            Kick(0.6f);
            StartCoroutine(OpenPit());
        }
    }

    private void SetBeamPassable(bool value)
    {
        beamPassable = value;
        foreach (Collider c in beamColliders)
            if (c != null) Physics.IgnoreCollision(heroCollider, c, value);
        if (!value) player.ForceCrouch = false;
    }

    private IEnumerator OpenPit()
    {
        for (int i = 0; i < pitChunks.Length; i++)
        {
            Transform chunk = pitChunks[i];
            var to = new Pose
            {
                position = chunk.position + new Vector3(Random.Range(-0.3f, 0.3f), -9f, Random.Range(-0.3f, 0.3f)),
                rotation = chunk.rotation * Quaternion.Euler(Random.Range(-40f, 40f), Random.Range(-20f, 20f), Random.Range(-50f, 50f))
            };
            Fall(chunk, to, 1.2f + Random.Range(0f, 0.3f), 0f, null, hide: true);
            Dust(chunk.position + Vector3.up * 0.1f, 10, falling: false);
            if (i == 1) foreach (Collider c in pitColliders) if (c != null) c.enabled = false;
            yield return new WaitForSeconds(0.05f);
        }
        foreach (Collider c in pitColliders) if (c != null) c.enabled = false;
        Sparks(new Vector3(pitStartX + 0.2f, 0f, -0.4f), 30);
    }

    // 2. A broken riser blasts steam down across the path in a steady rhythm; a sputter and an amber blink warn first.
    private void UpdateSteam(float dt)
    {
        if (!steamRunning || steamJet == null) return;
        steamClock -= dt;
        if (steamClock <= 0f)
        {
            steamStage = (steamStage + 1) % 3;
            var emission = steamJet.emission;
            switch (steamStage)
            {
                case 0:
                    steamClock = steamPause;
                    emission.enabled = false;
                    hissSound?.SetLevel(0.08f);
                    break;
                case 1:
                    steamClock = steamWarningTime;
                    if (steamWarning != null) steamWarning.Play();
                    hissSound?.Play(CollapseSounds.Sputter, 0.8f);
                    break;
                case 2:
                    steamClock = steamBlastTime;
                    emission.enabled = true;
                    if (!steamJet.isPlaying) steamJet.Play();
                    hissSound?.PlayLoop(CollapseSounds.Hiss, 0.95f);
                    break;
            }
        }

        bool blasting = steamStage == 2;
        if (steamWarningLight != null)
        {
            steamWarningLight.enabled = steamStage == 1 || blasting;
            steamWarningLight.intensity = steamStage == 1 ? (Mathf.Repeat(Time.time * 6f, 1f) < 0.5f ? 2.2f : 0.3f) : 1.2f;
        }
        if (steamLight != null)
            steamLight.intensity = Mathf.MoveTowards(steamLight.intensity,
                blasting ? steamLightBase * (0.85f + 0.15f * Mathf.PerlinNoise(Time.time * 9f, 0f)) : 0f, dt * 8f);

        // The jet needs a moment to reach the floor before it can scald.
        if (blasting && phase == Phase.Chase && !dead && steamClock < steamBlastTime - 0.12f)
        {
            if (Mathf.Abs(HeroX - steamX) < steamHalfWidth + 0.3f && body.position.y < 2.2f)
            {
                Steam(player.transform.position + Vector3.up * 0.4f, 16);
                Die("Scalded by the steam");
            }
        }
    }

    // ---------------------------------------------------------------- final collapse

    private void OnChainLanded(bool farSide)
    {
        oneShots.Play(CollapseSounds.Land, 1f);
        Dust(player.transform.position + Vector3.down * 0.85f, 8, falling: false);
        Kick(0.25f);
        if (farSide && phase == Phase.Chase && !dead)
            StartCoroutine(FinalCollapse());
    }

    private IEnumerator FinalCollapse()
    {
        phase = Phase.Final;
        finalAt = Time.time;
        yield return new WaitForSeconds(0.35f);
        oneShots.Play(CollapseSounds.Crack, 1f);
        creakSound.Play(CollapseSounds.Creak, 0.9f);
        yield return new WaitForSeconds(0.3f);
        oneShots.Play(CollapseSounds.HeavyImpact, 1f);
        oneShots.Play(CollapseSounds.Debris, 1f);
        rumbleSound.SetLevel(1f);
        Kick(0.9f);
        dimUntil = Time.time + 3f;
        for (int i = 0; i < finalPieces.Length; i++)
        {
            Transform piece = finalPieces[i];
            Pose to = finalTo[i];
            piece.gameObject.SetActive(true);
            float drop = to.position.x > pitStartX ? 7f : Mathf.Max(0.5f, CeilingY - to.position.y + 0.2f);
            piece.SetPositionAndRotation(to.position + Vector3.up * drop,
                to.rotation * Quaternion.Euler(Random.Range(-25f, 25f), 0f, Random.Range(-25f, 25f)));
            Fall(piece, to, 0.45f + 0.04f * i, 0.04f, () => Landed(piece.position, 0.3f, 10));
            if (i % 3 == 0) yield return new WaitForSeconds(finalStagger);
        }
        // A wall of dust rolls over the edge he left; the guard backs away behind it.
        for (int i = 0; i < 6; i++)
            Dust(new Vector3(Random.Range(pitStartX - 3f, pitStartX + 3f), Random.Range(0.2f, 3f), Random.Range(-1.2f, 1.8f)), 18, falling: false);
        for (float t = 0f; t < 1.2f; t += Time.deltaTime)
        {
            guard.Chase(Mathf.MoveTowards(guard.transform.position.x, pitStartX - 4.5f, 3f * Time.deltaTime), player.transform.position);
            yield return null;
        }
    }

    private void UpdateAftermath(float dt)
    {
        guard.Chase(guard.transform.position.x, player.transform.position);
        // Only dust, water drops, the pipes and his breath are left.
        dropClock -= dt;
        if (dropClock <= 0f && waterDrops != null && waterDrops.Length > 0)
        {
            dropClock = Random.Range(1.1f, 3.2f);
            oneShots.PlayNext(waterDrops, ref nextDrop, 0.35f);
        }
        trickleClock -= dt;
        if (trickleClock <= 0f)
        {
            trickleClock = Random.Range(0.4f, 1.1f);
            Dust(new Vector3(Random.Range(pitEndX - 2f, HeroX + 4f), CeilingY - 0.05f, Random.Range(-0.6f, 1.6f)), 3, falling: true);
            if (Random.value < 0.3f) oneShots.Play(CollapseSounds.Debris, 0.08f);
        }
    }

    // ---------------------------------------------------------------- death and checkpoints

    private void Die(string reason)
    {
        if (dead) return;
        dead = true;
        deathReason = reason;
        Debug.Log($"[CorridorCollapse] {reason} at x {HeroX:F1}, checkpoint {checkpoint}");
        player.ForceCrouch = false;
        Kick(0.5f);
        oneShots.Play(CollapseSounds.HeavyImpact, 0.7f);
        StartCoroutine(Respawn());
    }

    // Fade out, put the scene back to the last checkpoint; ResetScene's FadeHold fades back in.
    private IEnumerator Respawn()
    {
        if (chain.Hanging || chain.Climbing) chain.ResetChain();
        player.EndThrow();
        player.SetDoorwayWalk(true);
        yield return new WaitForSeconds(0.45f);
        for (float t = 0f; t < 0.6f; t += Time.deltaTime) { fade = t / 0.6f; yield return null; }
        fade = 1f;
        ResetScene(Mathf.Max(1, checkpoint));
    }

    // 0: level start (nothing happened yet), 1: just past the gate, 2: before the shaft, mid-chase.
    private void ResetScene(int point)
    {
        StopAllCoroutines();
        fallers.Clear();
        foreach (GameObject go in spawned) if (go != null) Destroy(go);
        spawned.Clear();
        ClearParticles();
        chain.ResetChain();
        SetBeamPassable(false);
        player.ForceCrouch = false;
        player.EndThrow();

        bool chase = point >= 2;
        phase = chase ? Phase.Chase : Phase.Waiting;
        pipeDropped = beamDropped = chase;
        pitOpened = false;
        front = chase ? checkpoint2X - checkpoint2FrontGap : frontStartX;
        guardX = front - 1.4f;
        nextRubble = 0;
        shake = 0f;
        vibration = chase ? 0.022f : 0f;
        flicker = chase;
        dimUntil = 0f;
        dimFactor = 1f;
        runHintUntil = 0f;
        noteUntil = 0f;

        (chase ? burstTo : burstFrom).Apply(burstPipe);
        (chase ? pipeTo : pipeFrom).Apply(fallingPipe);
        (chase ? beamTo : beamFrom).Apply(beam);
        for (int i = 0; i < fallingCeiling.Length; i++) (chase ? ceilingTo[i] : ceilingFrom[i]).Apply(fallingCeiling[i]);
        for (int i = 0; i < rubble.Length; i++)
        {
            bool down = chase && rubbleTo[i].position.x < front + 0.4f;
            rubble[i].gameObject.SetActive(down);
            rubbleTo[i].Apply(rubble[i]);
            if (down) nextRubble = i + 1;
        }
        for (int i = 0; i < finalPieces.Length; i++) finalPieces[i].gameObject.SetActive(false);
        for (int i = 0; i < pitChunks.Length; i++)
        {
            pitChunks[i].gameObject.SetActive(true);
            pitFrom[i].Apply(pitChunks[i]);
        }
        foreach (Collider c in pitColliders) if (c != null) c.enabled = true;

        for (int i = 0; i < lamps.Length; i++)
        {
            lampDead[i] = chase && lamps[i].transform.position.x < front + 0.6f;
            lampFlashUntil[i] = lampDead[i] ? -1f : 0f;
            lamps[i].intensity = lampDead[i] ? 0f : lampBase[i];
        }
        SetEmergency(chase);
        steamRunning = chase;
        steamStage = 0;
        steamClock = 0.6f;
        if (steamJet != null) { var e = steamJet.emission; e.enabled = false; }
        if (steamLight != null) steamLight.intensity = 0f;
        if (steamWarningLight != null) steamWarningLight.enabled = false;

        if (oneShots != null)
        {
            foreach (PrisonSfx s in new[] { creakSound, rumbleSound, sirenSound, musicSound, breathSound, humSound, sparkSound })
                s.Stop();
            if (hissSound != null) hissSound.Stop();
            if (chase) StartChaseAudio();
        }

        if (point == 0)
        {
            escape.ChaseActive = false;
            player.SetMoves(initialRun, initialJump);
            player.SlideAllowed = false;
            return;
        }

        // Put the hero back and give the guard a fresh start.
        escape.ChaseActive = true;
        float x = chase ? checkpoint2X : checkpoint1X;
        var at = new Vector3(x, heroStart.y, heroStart.z);
        if (view != null) view.transform.position += Vector3.right * (x - body.position.x);
        player.PlaceInDoorway(at, Quaternion.identity);
        player.GetComponent<CellMotion>()?.Face(1);
        if (chase)
        {
            player.SetMoves(runMultiplier, jumpSpeed);
            player.SlideAllowed = true;
            guard.Chase(guardX, at);
        }
        else
        {
            player.SetMoves(initialRun, initialJump);
            player.SlideAllowed = false;
            guard.RestartAt(guardRestartX);
        }
        Physics.SyncTransforms();
        frontHoldUntil = Time.time + 0.5f + respawnGrace;
        StartCoroutine(FadeIn());
    }

    private IEnumerator FadeIn()
    {
        fade = 1f;
        yield return new WaitForSeconds(0.5f);
        player.SetDoorwayWalk(false);
        dead = false;
        deathReason = null;
        for (float t = 0f; t < 0.6f; t += Time.deltaTime) { fade = 1f - t / 0.6f; yield return null; }
        fade = 0f;
    }

    private void ClearParticles()
    {
        foreach (ParticleSystem ps in new[] { dust, sparks, steamPuffs, burstSteam, steamJet, steamWarning })
            if (ps != null) ps.Clear(true);
        if (burstSteam != null) burstSteam.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    // ---------------------------------------------------------------- set dressing

    private void UpdatePipes(float dt)
    {
        if (emergency && phase != Phase.Final) vibration = Mathf.MoveTowards(vibration, 0.022f, dt * 0.02f);
        if (phase == Phase.Final) vibration = Mathf.MoveTowards(vibration, 0.004f, dt * 0.01f);
        float t = Time.time;
        for (int i = 0; i < shakingPipes.Length; i++)
        {
            Transform p = shakingPipes[i];
            if (p == null) continue;
            float k = phase == Phase.Chase && p.position.x < front - 1f ? 0f : vibration;
            p.localPosition = pipeBase[i] + new Vector3(
                (Mathf.PerlinNoise(t * 23f, i * 1.7f) - 0.5f) * k,
                (Mathf.PerlinNoise(i * 3.1f, t * 29f) - 0.5f) * k * 1.6f, 0f);
        }
        for (int i = 0; i < fans.Length; i++)
            if (fans[i] != null) fans[i].Rotate(0f, 0f, (emergency ? 70f : 140f) * dt, Space.Self);
        float sway = emergency ? 9f : 2.5f;
        for (int i = 0; i < swinging.Length; i++)
        {
            if (swinging[i] == null) continue;
            float a = Mathf.Sin(t * (1.3f + i * 0.17f) + i) * sway + (Mathf.PerlinNoise(t * 3f, i) - 0.5f) * sway;
            swinging[i].localRotation = swingBase[i] * Quaternion.Euler(a * 0.35f, 0f, a);
        }
    }

    private void UpdateLamps(float dt)
    {
        float t = Time.time;
        if (dimUntil > 0f)
            dimFactor = Time.time < dimUntil ? Mathf.MoveTowards(dimFactor, 0.22f, dt * 3f) : Mathf.MoveTowards(dimFactor, 1f, dt * 0.6f);
        for (int i = 0; i < lamps.Length; i++)
        {
            if (lampDead[i]) continue;
            if (lampFlashUntil[i] > 0f)
            {
                // The bulb pops: a bright flash, then dark.
                lamps[i].intensity = lampBase[i] * 3f;
                if (Time.time > lampFlashUntil[i]) { lampDead[i] = true; lamps[i].intensity = 0f; }
                continue;
            }
            float level = 1f;
            if (flicker)
            {
                float n = Mathf.PerlinNoise(t * 7f + i * 13.1f, i * 0.37f);
                float drop = n < (emergency ? 0.42f : 0.3f) ? Random.Range(0f, 0.25f) : 1f;
                level = (emergency ? 0.5f : 1f) * drop;
            }
            lamps[i].intensity = lampBase[i] * level * dimFactor;
        }
        if (!emergency) return;
        for (int i = 0; i < beacons.Length; i++)
        {
            beacons[i].transform.localRotation = Quaternion.Euler(0f, t * 220f + i * 70f, 0f) * Quaternion.Euler(18f, 0f, 0f);
            beacons[i].intensity = beaconBase[i] * emergencyBrightness * Mathf.Lerp(0.6f, 1f, dimFactor);
        }
        for (int i = 0; i < emergencyFill.Length; i++)
            emergencyFill[i].intensity = fillBase[i] * emergencyBrightness * (0.55f + 0.45f * Mathf.Sin(t * 4.4f + i)) * Mathf.Lerp(0.5f, 1f, dimFactor);
    }

    private void BreakLamp(int i)
    {
        lampFlashUntil[i] = Time.time + 0.06f;
        Sparks(lamps[i].transform.position, 25);
        oneShots.Play(CollapseSounds.Glass, 0.55f);
        sparkSound.Play(CollapseSounds.Sparks, 0.45f);
    }

    private void DropRubble(int i)
    {
        Transform piece = rubble[i];
        Pose to = rubbleTo[i];
        piece.gameObject.SetActive(true);
        piece.SetPositionAndRotation(new Vector3(to.position.x, CeilingY, to.position.z),
            to.rotation * Quaternion.Euler(Random.Range(-30f, 30f), 0f, Random.Range(-30f, 30f)));
        Fall(piece, to, rubbleFallTime * Random.Range(0.8f, 1.15f), 0.05f, () =>
        {
            Landed(piece.position, 0.5f, 8);
            if (Random.value < 0.3f) oneShots.Play(Random.value < 0.5f ? CollapseSounds.Impact : CollapseSounds.Crack, Random.Range(0.25f, 0.5f));
        });
    }

    private void Landed(Vector3 at, float kick, int puffs)
    {
        Dust(at + Vector3.up * 0.1f, puffs, falling: false);
        Kick(kick * Mathf.Clamp01(1.2f - Mathf.Abs(at.x - HeroX) / 18f));
    }

    private void Kick(float amount) => shake = Mathf.Max(shake, amount * 0.2f * shakeIntensity);

    private void UpdateCamera(float dt)
    {
        shake = Mathf.MoveTowards(shake, 0f, dt * 0.35f);
        if (view == null) return;
        float x = HeroX;
        float wanted = 0f;
        if (phase == Phase.Chase)
        {
            if (OnChain) wanted = chainZoomOut;
            else if (x > pitStartX - 7f && x < pitEndX + 1f) wanted = pitZoomOut;
        }
        else if (phase == Phase.Final && Time.time - finalAt < 2.5f && x < kitchenDoorX - 6f)
            wanted = pitZoomOut * 0.6f;
        zoom = Mathf.SmoothDamp(zoom, wanted, ref zoomVelocity, wanted > zoom ? 0.9f : 1.2f);
        float n = Time.time * 31f;
        Vector3 jitter = new Vector3(Mathf.PerlinNoise(n, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, n) - 0.5f, 0f) * (shake * 2f);
        Vector3 back = -view.transform.forward * zoom + Vector3.up * (zoom * 0.22f);
        view.Shake = back + jitter;
    }

    private void UpdateAudio()
    {
        if (oneShots == null) return;
        float x = HeroX;
        // Leaving for the kitchen: everything from this corridor fades out over the last metres.
        float leave = 1f - Mathf.InverseLerp(kitchenDoorX - 6f, kitchenDoorX - 0.5f, x);
        if (phase == Phase.Chase && !dead)
        {
            float progress = Mathf.InverseLerp(frontStartX + 8f, pitStartX, x);
            musicSound.SetLevel(Mathf.Lerp(0.35f, 0.85f, progress));
            float near = Mathf.Clamp01(1f - (x - front - 1f) / 10f);
            rumbleSound.SetLevel(OnChain ? 0.3f : 0.3f + 0.6f * near);
            breathSound.SetLevel(Mathf.Lerp(0.18f, 0.4f, progress));
        }
        else if (phase == Phase.Final)
        {
            float since = Time.time - finalAt;
            musicSound.SetLevel(Mathf.Lerp(0.85f, 0f, since / 4f) * leave);
            rumbleSound.SetLevel(Mathf.Lerp(1f, 0.04f, (since - 0.8f) / 4f) * leave);
            sirenSound.SetLevel(Mathf.Lerp(0.16f, 0.04f, since / 3f) * leave);
            breathSound.SetLevel(Mathf.Lerp(0.5f, 0.18f, (since - 2f) / 10f) * leave);
            humSound.SetLevel(0.2f * leave);
        }
    }

    // ---------------------------------------------------------------- fallers and particles

    private void Fall(Transform target, Pose to, float duration, float bounce, System.Action landed = null, bool hide = false)
    {
        fallers.RemoveAll(f => f.target == target);
        fallers.Add(new Faller
        {
            target = target, from = target.position, to = to.position, fromRotation = target.rotation, toRotation = to.rotation,
            start = Time.time, duration = duration, bounce = bounce, landed = landed, hideAtEnd = hide
        });
    }

    private void UpdateFallers()
    {
        for (int i = fallers.Count - 1; i >= 0; i--)
        {
            if (i >= fallers.Count) continue;
            Faller f = fallers[i];
            if (f.target == null) { fallers.RemoveAt(i); continue; }
            float u = (Time.time - f.start) / f.duration;
            if (u < 1f)
            {
                f.target.SetPositionAndRotation(Vector3.LerpUnclamped(f.from, f.to, u * u),
                    Quaternion.SlerpUnclamped(f.fromRotation, f.toRotation, Mathf.Sqrt(u)));
                continue;
            }
            if (f.landed != null)
            {
                f.target.SetPositionAndRotation(f.to, f.toRotation);
                System.Action landed = f.landed;
                f.landed = null;
                landed();
                if (dead) return;
            }
            float after = Time.time - f.start - f.duration;
            if (f.bounce > 0f && after < 0.28f)
            {
                f.target.position = f.to + Vector3.up * (f.bounce * Mathf.Sin(after / 0.28f * Mathf.PI) * (1f - after / 0.28f));
                continue;
            }
            f.target.SetPositionAndRotation(f.to, f.toRotation);
            if (f.hideAtEnd) f.target.gameObject.SetActive(false);
            fallers.Remove(f);
        }
    }

    private void SpawnDebris(Vector3 at)
    {
        if (particleIntensity <= 0f) return;
        spawned.RemoveAll(go => go == null);
        if (spawned.Count > 40) return;
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "Collapse debris";
        go.transform.SetPositionAndRotation(at, Random.rotation);
        go.transform.localScale = new Vector3(Random.Range(0.08f, 0.3f), Random.Range(0.06f, 0.18f), Random.Range(0.08f, 0.28f));
        var r = go.GetComponent<Renderer>();
        if (debrisMaterials != null && debrisMaterials.Length > 0)
            r.sharedMaterial = debrisMaterials[Random.Range(0, debrisMaterials.Length)];
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Physics.IgnoreCollision(go.GetComponent<Collider>(), heroCollider);
        var rb = go.AddComponent<Rigidbody>();
        rb.mass = 3f;
        rb.angularVelocity = Random.insideUnitSphere * 8f;
        rb.linearVelocity = new Vector3(Random.Range(-0.6f, 0.6f), -1f, 0f);
        spawned.Add(go);
        Destroy(go, 3.5f);
    }

    private void EmitAt(ParticleSystem ps, Vector3 at, int count, Vector3 velocity, float spread)
    {
        if (ps == null) return;
        count = Mathf.RoundToInt(count * particleIntensity);
        var e = new ParticleSystem.EmitParams();
        for (int i = 0; i < count; i++)
        {
            e.position = at + Random.insideUnitSphere * spread * 0.4f;
            e.velocity = velocity + Random.insideUnitSphere * spread;
            ps.Emit(e, 1);
        }
    }

    private void Dust(Vector3 at, int count, bool falling) =>
        EmitAt(dust, at, count, falling ? new Vector3(0f, -0.9f, 0f) : new Vector3(0f, 0.35f, 0f), falling ? 0.25f : 0.9f);

    private void Sparks(Vector3 at, int count) => EmitAt(sparks, at, count, new Vector3(0f, 1.5f, -0.6f), 2.6f);

    private void Steam(Vector3 at, int count) => EmitAt(steamPuffs, at, count, new Vector3(-0.8f, 0.6f, 0f), 0.8f);

    private void Note(string text, float seconds)
    {
        note = text;
        noteUntil = Time.time + seconds;
    }

    // ---------------------------------------------------------------- prompts

    private string Prompt(out bool alarm)
    {
        alarm = false;
        if (dead) return null;
        if (chain.Hint != null && Time.time < chain.HintUntil) { alarm = true; return chain.Hint; }
        if (Time.time < noteUntil) return note;
        if (phase != Phase.Chase) return null;
        float x = HeroX;
        if (chain.Hanging) return chainHintDone ? null : "A / D   Swing      SPACE   Jump";
        if (OnChain) return null;
        if (Time.time < runHintUntil) return "Shift   RUN";
        if (pipeDropped && x > pipeTo.position.x - 6f && x < pipeTo.position.x) return "Space   Jump";
        if (x > steamX - 6f && x < steamX) return "Wait for the steam to stop, then go";
        if (beamDropped && x > beamTo.position.x - 6f && x < beamTo.position.x) return "Ctrl   Duck under      Run + Ctrl   Slide";
        if (pitOpened && !chain.Used && x > pitStartX - 7f && x < pitStartX) return "Shift + Space   Jump to the chain      E   Grab";
        return null;
    }

    private void OnGUI()
    {
        if (caption == null)
        {
            caption = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            caption.normal.textColor = new Color(0.93f, 0.91f, 0.82f);
            warning = new GUIStyle(caption);
            warning.normal.textColor = new Color(1f, 0.62f, 0.45f);
            big = new GUIStyle(caption);
            big.normal.textColor = new Color(0.86f, 0.32f, 0.26f);
        }
        float scale = Mathf.Clamp(Screen.height / 780f, 0.72f, 1.7f);
        if (fade > 0f)
        {
            Color c = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, fade);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = c;
        }
        if (deathReason != null)
        {
            big.fontSize = Mathf.RoundToInt(30f * scale);
            GUI.Label(new Rect(0, Screen.height * 0.42f, Screen.width, 60f * scale), deathReason, big);
            return;
        }
        if (!SideViewPlayer.CanReadInput) return;
        string message = Prompt(out bool alarm);
        if (message == null) return;
        GUIStyle style = alarm || (Time.time < noteUntil && message == note && note != "Checkpoint") ? warning : caption;
        style.fontSize = Mathf.RoundToInt(16f * scale);
        content.text = message;
        float width = style.CalcSize(content).x + 36f * scale;
        var rect = new Rect((Screen.width - width) * 0.5f, Screen.height * 0.88f, width, 34f * scale);
        Color previous = GUI.color;
        GUI.color = new Color(0.02f, 0.025f, 0.03f, 0.82f);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previous;
        GUI.Label(rect, message, style);
    }
}
