using System.Collections;
using UnityEngine;

// The cell's main door and the guard's arrival through it.
//   Gate open -> the door: "Interact". He tries the handle: it is locked (another key). A rattle, a caption.
//   A few seconds later boots in the corridor, louder and louder; torchlight under the door; quiet music.
//   The guard: keys jingle, the lock turns, the heavy door swings slowly in, white corridor light floods
//   the floor and throws his big shadow on the wall, the torch beam reaches into the cell; he steps in,
//   the door shuts behind him, he sees the open gate and starts searching (GuardSearchController).
//   After the guard is down and his keys are picked up: "Unlock". The key turns, the door opens slowly,
//   the corridor light comes in, the prisoner glances back at the guard on the floor and walks out into
//   the existing hand-over to the Corridor scene.
public sealed class CellExitDoorController : MonoBehaviour
{
    private enum Phase { BeforeGate, Ready, Approach, Entering, Search, GuardDown, Leaving }

    [SerializeField] private CellEscape cell;
    [SerializeField] private CellGuardController guard;
    [SerializeField] private GuardSearchController search;
    [SerializeField] private GuardNeutralizationController neutralizer;
    [SerializeField] private BedHidingController hiding;
    [SerializeField] private GuardKeyPickup keys;
    [SerializeField] private CellCameraDirector cameraDirector;

    [Header("Light from the corridor")]
    [Tooltip("One spot light outside the door: first low under the door, then high through the open doorway.")]
    [SerializeField] private Light corridorLight;
    [Tooltip("A bright card behind the doorway (seen only while the door is open).")]
    [SerializeField] private Renderer doorwayGlow;
    [SerializeField] private Vector3 underDoorLightPosition = new Vector3(7.75f, 0.12f, 0f);
    [SerializeField] private Vector3 doorwayLightPosition = new Vector3(8.9f, 2.4f, -1.2f);
    [SerializeField] private Vector3 doorwayLightTarget = new Vector3(3.6f, 1.0f, 1.8f);
    [SerializeField, Min(0f)] private float doorwayIntensity = 3.2f;

    [Header("Timing (seconds)")]
    [SerializeField, Min(0f)] private float footstepsAfter = 2.2f;
    [Tooltip("From the first footstep to the key in the lock: the time to get under the bunk.")]
    [SerializeField, Min(3f)] private float approachSeconds = 9f;
    [SerializeField, Min(0.5f)] private float doorOpenSeconds = 2.4f;
    [SerializeField, Min(0.5f)] private float exitDoorSeconds = 1.6f;

    [Header("Guard path")]
    [SerializeField] private Vector3 guardOutside = new Vector3(9.4f, 0f, 0f);
    [SerializeField] private float guardInsideX = 5.9f;

    [Header("Music")]
    [SerializeField] private AudioClip tensionMusic;
    [SerializeField, Range(0f, 1f)] private float musicLevel = 0.38f;

    private Phase phase;
    private bool busy;
    private Transform door;
    private Transform handle;
    private Transform keyhole;
    private Collider doorBlocker;
    private Quaternion doorClosed;
    private SideViewPlayer player;
    private CellMotion motion;
    private PrisonerAnimatorBridge prisoner;
    private PrisonSfx doorSound, corridorSound, music;
    private AudioClip doorOpen, doorClose, grateUnlock, keyRattle, bang;
    private AudioClip[] bootSteps;
    private int lastStep;
    private float musicNow, musicTarget;

    private void Awake()
    {
        cell.ExitHandledExternally = true;
        player = cell.Player;
        motion = player.GetComponent<CellMotion>();
        prisoner = player.GetComponentInChildren<PrisonerAnimatorBridge>();
        door = cell.ExitDoor;
        doorClosed = door.rotation;
        handle = door.Find("Handle");
        keyhole = door.Find("Keyhole");
        doorBlocker = door.GetComponent<Collider>();
        doorSound = PrisonSfx.Create(door, "Cell door", 18f);
        corridorSound = PrisonSfx.Create(transform, "Corridor boots");
        music = PrisonSfx.Create(transform, "Guard tension music");
        doorOpen = PrisonSfx.Load("SteelDoorOpen");
        doorClose = PrisonSfx.Load("SteelDoorClose");
        grateUnlock = PrisonSfx.Load("GrateUnlock");
        keyRattle = PrisonSfx.Load("KeyRattle");
        var bangs = Resources.LoadAll<AudioClip>("CueClips/Bang");
        bang = bangs.Length > 0 ? bangs[0] : null;
        bootSteps = PrisonSfx.LoadSteps(guard: true);
        if (corridorLight != null) corridorLight.enabled = false;
        if (doorwayGlow != null) doorwayGlow.enabled = false;
        guard.gameObject.SetActive(false);
        search.OnCaught += () => musicTarget = musicLevel * 1.3f;
        neutralizer.Finished += () =>
        {
            phase = Phase.GuardDown;
            musicTarget = musicLevel * 0.35f;
        };
    }

    private void Update()
    {
        UpdateMusic();
        if (phase == Phase.BeforeGate && cell.IsGateOpen)
            phase = Phase.Ready;
        if (busy || phase == Phase.BeforeGate || phase == Phase.Leaving || !SideViewPlayer.CanReadInput
            || GameOverScreen.Showing || motion.Busy || (hiding != null && (hiding.Hidden || hiding.Busy)))
            return;
        if (Mathf.Abs(player.transform.position.x - door.position.x) > 1.05f)
            return;

        // Nothing on screen says what the door does: a tap on it tries it (or unlocks it with his keys).
        bool unlock = phase == Phase.GuardDown && keys.Held;
        if (!unlock && phase == Phase.Entering)
            return;
        GameInput.OfferUse(door);
        if (!GameInput.GetKeyDown(KeyCode.E))
            return;
        if (unlock) StartCoroutine(Unlock());
        else StartCoroutine(TryLocked());
    }

    // ------------------------------------------------------------------ locked

    private IEnumerator TryLocked()
    {
        busy = true;
        bool first = phase == Phase.Ready;
        player.SetDoorwayWalk(true);
        motion.Face(1f);
        if (cameraDirector != null && first)
            cameraDirector.Look(door.position + Vector3.up * 1.1f, player.transform.position, 0.88f, 0.8f, 0.35f);
        motion.PlayLibraryGesture(CellAnimationLibrary.Motion.Interact, 1.1f);
        yield return motion.Reach(58f, 0f, 0.25f);
        Quaternion handleRest = handle != null ? handle.localRotation : Quaternion.identity;
        // Pull, pull again: the bolt knocks in the frame and the handle springs back.
        for (int pull = 0; pull < 2; pull++)
        {
            for (float t = 0f; t < 0.22f; t += Time.deltaTime)
            {
                float k = Mathf.Sin(t / 0.22f * Mathf.PI);
                if (handle != null)
                {
                    handle.localRotation = handleRest * Quaternion.Euler(0f, 0f, -16f * k);
                    motion.SetHandTarget(PalmOn(handle.position), 1f);
                }
                yield return null;
            }
            if (bang != null) doorSound.Play(bang, 0.18f);
            doorSound.Play(keyRattle, 0.22f);
            Haptics.Play(Haptics.Strength.Light);
            yield return new WaitForSeconds(0.12f);
        }
        if (handle != null) handle.localRotation = handleRest;
        ScreenCaption.Show("The door is locked", 2.4f);
        for (float t = 0f; t < 0.25f; t += Time.deltaTime)
        {
            motion.SetHandTarget(PalmOn(handle != null ? handle.position : door.position), 1f - t / 0.25f);
            yield return null;
        }
        motion.SetHandTarget(Vector3.zero, 0f);
        motion.EndAction();
        player.SetDoorwayWalk(false);
        if (cameraDirector != null && first)
            cameraDirector.Release(1.2f);
        busy = false;
        if (first)
        {
            phase = Phase.Approach;
            StartCoroutine(GuardArrives());
        }
    }

    private Vector3 PalmOn(Vector3 point)
    {
        Vector3 palm = point + Vector3.left * 0.08f;
        return prisoner != null ? prisoner.WristForGrip(palm) : palm;
    }

    // ------------------------------------------------------------------ the guard comes

    private IEnumerator GuardArrives()
    {
        yield return new WaitForSeconds(footstepsAfter);
        musicTarget = musicLevel;
        if (tensionMusic != null)
            music.PlayLoop(tensionMusic, 0f);

        // Boots in the corridor: far and soft, then near. Light grows under the door with the torch's swing.
        if (corridorLight != null)
        {
            corridorLight.transform.position = underDoorLightPosition;
            corridorLight.transform.rotation = Quaternion.LookRotation(new Vector3(-1f, -0.12f, 0f));
            corridorLight.shadows = LightShadows.None;
            corridorLight.spotAngle = 120f;
            corridorLight.range = 2.6f;
            corridorLight.intensity = 0f;
            corridorLight.enabled = true;
        }
        float stepEvery = 0.62f;
        for (float t = 0f; t < approachSeconds; t += stepEvery)
        {
            float k = t / approachSeconds;
            corridorSound.PlayStep(bootSteps, ref lastStep, Mathf.Lerp(0.08f, 0.85f, k * k));
            if (corridorLight != null)
                StartCoroutine(SwingUnderDoor(Mathf.Lerp(0.05f, 1.6f, Mathf.Clamp01((k - 0.25f) / 0.75f)), stepEvery));
            yield return new WaitForSeconds(stepEvery);
        }

        // At the door: the ring of keys, the lock.
        keys.Jingle(0.6f);
        yield return new WaitForSeconds(1.1f);
        doorSound.Play(grateUnlock, 0.75f);
        yield return new WaitForSeconds(0.5f);
        yield return GuardEnters();
    }

    private IEnumerator SwingUnderDoor(float level, float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            corridorLight.intensity = level * (0.8f + 0.2f * Mathf.Sin(t / seconds * Mathf.PI * 2f + 1f));
            yield return null;
        }
    }

    private IEnumerator GuardEnters()
    {
        phase = Phase.Entering;
        guard.gameObject.SetActive(true);
        guard.PlaceAt(guardOutside.x, -1);
        guard.transform.position = new Vector3(guardOutside.x, guardOutside.y, guardOutside.z);
        guard.AimAt(new Vector3(door.position.x - 3f, 0.6f, 0.4f));
        search.Watch();
        Haptics.Play(Haptics.Strength.Medium);
        if (cameraDirector != null)
            cameraDirector.Look(door.position + Vector3.up * 1.2f, player.transform.position, 0.94f, 1.8f, 0.55f);

        // The heavy door swings in slowly; the corridor light rises into the doorway and floods in.
        doorSound.Play(doorOpen, 0.85f);
        if (doorwayGlow != null) doorwayGlow.enabled = true;
        Vector3 lightFrom = underDoorLightPosition;
        for (float t = 0f; t < doorOpenSeconds; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / doorOpenSeconds);
            door.rotation = Quaternion.Slerp(doorClosed, Quaternion.AngleAxis(-100f, Vector3.up) * doorClosed, k);
            if (corridorLight != null)
            {
                corridorLight.transform.position = Vector3.Lerp(lightFrom, doorwayLightPosition, k);
                corridorLight.transform.rotation = Quaternion.LookRotation(doorwayLightTarget - corridorLight.transform.position);
                corridorLight.spotAngle = Mathf.Lerp(120f, 62f, k);
                corridorLight.range = Mathf.Lerp(2.6f, 11f, k);
                corridorLight.intensity = Mathf.Lerp(1.4f, doorwayIntensity, k);
                if (k > 0.3f) corridorLight.shadows = LightShadows.Hard;
            }
            SetGlow(k);
            yield return null;
        }
        if (doorBlocker != null) doorBlocker.enabled = false;

        // He steps in out of the light; his torch reaches across the floor.
        Vector3 inside = new Vector3(guardInsideX, guardOutside.y, guard.LaneZ);
        yield return guard.WalkPath(guard.transform.position, inside, 0.9f);

        // The door shuts behind him: no way out without his keys.
        doorSound.Play(doorClose, 0.7f);
        if (doorBlocker != null) doorBlocker.enabled = true;
        Quaternion open = door.rotation;
        for (float t = 0f; t < 1.2f; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / 1.2f);
            door.rotation = Quaternion.Slerp(open, doorClosed, k);
            if (corridorLight != null) corridorLight.intensity = Mathf.Lerp(doorwayIntensity, 0f, k);
            SetGlow(1f - k);
            yield return null;
        }
        door.rotation = doorClosed;
        if (corridorLight != null) corridorLight.enabled = false;
        if (doorwayGlow != null) doorwayGlow.enabled = false;
        if (cameraDirector != null) cameraDirector.Release(1.5f);

        // He sees the open gate and goes to look.
        guard.AimAt(cell.Gate.position + Vector3.up * 1.1f);
        yield return new WaitForSeconds(1.6f);
        phase = Phase.Search;
        search.Begin();
    }

    private void SetGlow(float amount)
    {
        if (doorwayGlow == null) return;
        var block = new MaterialPropertyBlock();
        block.SetColor("_Color", new Color(0.92f, 0.95f, 1f, 1f) * Mathf.Clamp01(amount));
        doorwayGlow.SetPropertyBlock(block);
    }

    // ------------------------------------------------------------------ out

    private IEnumerator Unlock()
    {
        busy = true;
        phase = Phase.Leaving;
        player.SetDoorwayWalk(true);
        motion.Face(1f);
        Transform ring = keys.Ring;
        Vector3 slot = keyhole != null ? keyhole.position : door.position + Vector3.up;
        if (cameraDirector != null)
            cameraDirector.Look(slot, player.transform.position, 0.9f, 0.8f, 0.35f);
        motion.PlayLibraryGesture(CellAnimationLibrary.Motion.Interact, 1.2f);
        yield return motion.Reach(58f, 0f, 0.25f);

        // The key to the lock, a turn, the bolt.
        Transform holder = ring != null ? ring.parent : null;
        Vector3 from = ring != null ? ring.position : slot;
        if (ring != null) ring.SetParent(null, true);
        for (float t = 0f; t < 0.35f; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / 0.35f);
            if (ring != null) ring.position = Vector3.Lerp(from, slot + Vector3.left * 0.05f, k);
            motion.SetHandTarget(PalmOn(ring != null ? ring.position : slot), 1f);
            yield return null;
        }
        Quaternion start = ring != null ? ring.rotation : Quaternion.identity;
        for (float t = 0f; t < 0.3f; t += Time.deltaTime)
        {
            if (ring != null) ring.rotation = Quaternion.AngleAxis(70f * t / 0.3f, Vector3.right) * start;
            yield return null;
        }
        doorSound.Play(grateUnlock, 0.8f);
        doorSound.Play(keyRattle, 0.4f);
        Haptics.Play(Haptics.Strength.Medium);
        yield return new WaitForSeconds(0.25f);
        if (ring != null)
        {
            ring.SetParent(holder, true);
            ring.gameObject.SetActive(false);   // pocketed
        }
        motion.SetHandTarget(Vector3.zero, 0f);
        motion.EndAction();

        // The corridor light comes in as he pushes the door open, slowly.
        if (corridorLight != null)
        {
            corridorLight.transform.position = doorwayLightPosition;
            corridorLight.transform.rotation = Quaternion.LookRotation(doorwayLightTarget - doorwayLightPosition);
            corridorLight.spotAngle = 62f;
            corridorLight.range = 11f;
            corridorLight.shadows = LightShadows.Hard;
            corridorLight.intensity = 0f;
            corridorLight.enabled = true;
        }
        if (doorwayGlow != null) doorwayGlow.enabled = true;
        StartCoroutine(FadeCorridorIn(exitDoorSeconds));
        yield return cell.OpenExitDoor(exitDoorSeconds);
        musicTarget = 0f;

        // A last look back at the guard on the floor and the torch still burning, then out.
        if (cameraDirector != null) cameraDirector.Release(1.2f);
        motion.Face(-1f);
        yield return new WaitForSeconds(1.1f);
        motion.Face(1f);
        yield return new WaitForSeconds(0.35f);
        busy = false;
        cell.LeaveThroughExit();
    }

    private IEnumerator FadeCorridorIn(float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / seconds);
            if (corridorLight != null) corridorLight.intensity = doorwayIntensity * k;
            SetGlow(k);
            yield return null;
        }
    }

    private void UpdateMusic()
    {
        if (Mathf.Approximately(musicNow, musicTarget))
            return;
        musicNow = Mathf.MoveTowards(musicNow, musicTarget, Time.deltaTime * 0.12f);
        music.SetLevel(musicNow);
    }
}
