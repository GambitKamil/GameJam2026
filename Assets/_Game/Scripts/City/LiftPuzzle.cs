using System.Collections;
using UnityEngine;

// The apartment block's freight lift. The stairs above the first floor have collapsed; the lift is the way
// up, but the building is dead. In the switch room on the first floor:
//   MAIN      — the building's supply lever.
//   LIGHTS    — the stairwell lighting breaker (on when he finds it).
//   LIFT      — the lift motor breaker (off).
// The old supply cannot carry both: with LIGHTS and LIFT on together, the main trips with a bang and
// everything dies again. So the lift only runs in the dark. Powered, the call button by the shaft brings the
// cabin down from the top floor; inside, the cabin button takes him up — creaking, jolting, stopping once
// between floors when the supply dips, then on to the top. Every switch is a tap (or E), each lit by a lamp.
public sealed class LiftPuzzle : MonoBehaviour, ICityRestore
{
    [SerializeField] private SideViewPlayer hero;
    [Header("Switch room")]
    [SerializeField] private Transform mainLever;
    [SerializeField] private Transform lightsBreaker;
    [SerializeField] private Transform liftBreaker;
    [SerializeField] private Renderer mainLamp, lightsLamp, liftLamp;
    [SerializeField] private Transform needle;
    [SerializeField] private ParticleSystem sparks;
    [Header("Building")]
    [SerializeField] private LampFlicker[] stairLights = new LampFlicker[0];
    [SerializeField] private Behaviour[] cameraBlinkers = new Behaviour[0];
    [SerializeField] private Renderer[] cameraLenses = new Renderer[0];
    [Header("Lift")]
    [SerializeField] private Transform callButton;
    [SerializeField] private Transform cabinButton;
    [SerializeField] private Renderer callLamp;
    [SerializeField] private Transform cabin;
    [SerializeField] private Collider cabinFloor;
    [Tooltip("Landing gates: [0] at the call floor, [1] at the top floor. Shut unless the cabin waits there.")]
    [SerializeField] private Collider[] doorBlockers = new Collider[0];
    [SerializeField] private float[] floorY = { 0f, 3.2f, 6.4f, 9.6f, 12.8f };
    [SerializeField] private int callFloor = 1;
    [SerializeField] private int topFloor = 4;
    [SerializeField] private float shaftX = 123.75f;
    [SerializeField] private AudioSource motor;
    [SerializeField] private AudioSource creak;
    [SerializeField] private AudioClip clunk, bang, click;

    public bool MainOn { get; private set; }
    public bool LightsOn { get; private set; } = true;
    public bool LiftOn { get; private set; }
    public bool Riding { get; private set; }
    public int CabinFloor { get; private set; }

    private Transform[] controls;
    private bool moving;
    private MaterialPropertyBlock block;
    private static readonly int Emission = Shader.PropertyToID("_EmissionColor");

    private bool LightsPowered => MainOn && LightsOn;
    private bool LiftPowered => MainOn && LiftOn;

    private void Start()
    {
        block = new MaterialPropertyBlock();
        controls = new[] { mainLever, lightsBreaker, liftBreaker, callButton, cabinButton };
        if (clunk == null) clunk = PrisonSfx.Load("GateLower");
        if (bang == null) bang = CitySfx.Load("GrateClang");
        if (click == null) click = PrisonSfx.Load("PlateClick");
        if (motor != null && motor.clip == null) motor.clip = PrisonSfx.Load("GateLift");
        if (creak != null && creak.clip == null) creak.clip = CitySfx.Load("LiftCreak");
        if (CabinFloor == 0) CabinFloor = topFloor;
        PlaceCabin(floorY[CabinFloor]);
        Gates(false);
        Apply();
    }

    private void Gates(bool allShut)
    {
        if (doorBlockers.Length > 0 && doorBlockers[0] != null) doorBlockers[0].enabled = allShut || CabinFloor != callFloor;
        if (doorBlockers.Length > 1 && doorBlockers[1] != null) doorBlockers[1].enabled = allShut || CabinFloor != topFloor;
    }

    public void RestoreTo(int checkpoint)
    {
        if (checkpoint < 4) return;
        // He already rode it up: the cabin waits at the top, the power as he left it.
        MainOn = true; LightsOn = false; LiftOn = true;
        CabinFloor = topFloor;
    }

    private void Update()
    {
        if (moving || hero == null || !hero.enabled) return;
        Vector3 h = hero.transform.position;
        foreach (Transform c in controls)
            if (c != null && Mathf.Abs(c.position.x - h.x) < 1.3f && Mathf.Abs(c.position.y - h.y) < 1.6f && c.gameObject.activeInHierarchy)
                GameInput.OfferUse(c);
        if (CityUse.Pressed(mainLever, controls, h, 1.3f)) Toggle(mainLever);
        else if (CityUse.Pressed(lightsBreaker, controls, h, 1.3f)) Toggle(lightsBreaker);
        else if (CityUse.Pressed(liftBreaker, controls, h, 1.3f)) Toggle(liftBreaker);
        else if (CityUse.Pressed(callButton, controls, h, 1.3f)) Call();
        else if (CityUse.Pressed(cabinButton, controls, h, 1.3f)) Ride();
    }

    private void Toggle(Transform control)
    {
        if (control == mainLever) MainOn = !MainOn;
        else if (control == lightsBreaker) LightsOn = !LightsOn;
        else if (control == liftBreaker) LiftOn = !LiftOn;
        Play(control == mainLever ? clunk : click, control.position, 0.7f);
        Haptics.Play(Haptics.Strength.Light);
        Apply();
        if (MainOn && LightsOn && LiftOn) StartCoroutine(Overload());
    }

    private IEnumerator Overload()
    {
        moving = true;
        // The needle swings into the red, the lights surge, sparks, and the main trips.
        for (float t = 0f; t < 0.7f; t += Time.deltaTime)
        {
            SetNeedle(1.2f + Mathf.Sin(t * 40f) * 0.1f);
            foreach (LampFlicker l in stairLights) if (l != null) l.Powered = Random.value < 0.6f;
            yield return null;
        }
        if (sparks != null) sparks.Play();
        Play(bang, mainLever.position, 1f);
        Haptics.Play(Haptics.Strength.Rigid);
        if (CityCamera.Instance != null) CityCamera.Instance.Punch(0.03f, 0.25f);
        MainOn = false;
        Apply();
        yield return new WaitForSeconds(0.4f);
        moving = false;
    }

    private void Apply()
    {
        SetLever(mainLever, MainOn, 70f);
        SetLever(lightsBreaker, LightsOn, 50f);
        SetLever(liftBreaker, LiftOn, 50f);
        Lamp(mainLamp, MainOn ? new Color(0.2f, 1.6f, 0.4f) : new Color(1.2f, 0.1f, 0.05f) * 0.6f);
        Lamp(lightsLamp, LightsPowered ? new Color(1.6f, 1.2f, 0.4f) : Color.black);
        Lamp(liftLamp, LiftPowered ? new Color(1.6f, 1.2f, 0.4f) : Color.black);
        Lamp(callLamp, LiftPowered ? new Color(0.3f, 1.6f, 0.5f) : Color.black);
        foreach (LampFlicker l in stairLights) if (l != null) l.Powered = LightsPowered;
        // When the building comes alive, the cameras on the block opposite wake up too.
        foreach (Behaviour b in cameraBlinkers) if (b != null) b.enabled = MainOn;
        foreach (Renderer r in cameraLenses) Lamp(r, MainOn ? new Color(1.5f, 0.1f, 0.05f) : Color.black);
        SetNeedle((LightsPowered ? 0.45f : 0f) + (LiftPowered ? 0.55f : 0f));
    }

    private void SetLever(Transform t, bool on, float angle)
    {
        if (t == null) return;
        t.localRotation = Quaternion.Euler(on ? -angle * 0.5f : angle * 0.5f, 0f, 0f);
    }

    private void SetNeedle(float load)
    {
        if (needle != null) needle.localRotation = Quaternion.Euler(0f, 0f, 60f - Mathf.Clamp(load, 0f, 1.3f) * 100f);
    }

    private void Lamp(Renderer r, Color c)
    {
        if (r == null) return;
        block.SetColor(Emission, c);
        r.SetPropertyBlock(block);
    }

    private void Call()
    {
        if (!LiftPowered) { Play(click, callButton.position, 0.5f); return; }
        Play(click, callButton.position, 0.8f);
        if (CabinFloor != callFloor) StartCoroutine(MoveCabin(callFloor, false));
    }

    private void Ride()
    {
        if (!LiftPowered || CabinFloor != callFloor) { Play(click, cabinButton.position, 0.5f); return; }
        Vector3 h = hero.transform.position;
        if (Mathf.Abs(h.x - shaftX) > 1.2f) return;
        Play(click, cabinButton.position, 0.8f);
        StartCoroutine(MoveCabin(topFloor, true));
    }

    private IEnumerator MoveCabin(int floor, bool withHero)
    {
        moving = true;
        Riding = withHero;
        Gates(true);
        if (withHero)
        {
            hero.SetDoorwayWalk(true);
            var m = hero.GetComponent<CellMotion>();
            if (m != null) m.Face(1f);
        }
        float from = floorY[CabinFloor], to = floorY[floor];
        if (motor != null) { motor.loop = true; motor.Play(); }
        if (creak != null) { creak.loop = true; creak.Play(); }
        Play(clunk, cabin.position, 0.8f);
        float y = from;
        bool stopped = false;
        float speed = 0.9f;
        while (!Mathf.Approximately(y, to))
        {
            // Halfway up with him aboard: the supply dips, the cabin drops a hand's width and hangs there.
            if (withHero && !stopped && Mathf.Abs(y - from) > Mathf.Abs(to - from) * 0.5f)
            {
                stopped = true;
                if (motor != null) motor.Pause();
                Play(bang, cabin.position, 0.7f);
                Haptics.Play(Haptics.Strength.Heavy);
                if (CityCamera.Instance != null) CityCamera.Instance.Punch(0.06f, 0.4f);
                for (float t = 0f; t < 0.25f; t += Time.deltaTime) { PlaceCabin(y - t * 0.6f, true); yield return null; }
                y -= 0.15f;
                yield return new WaitForSeconds(1.8f);
                Play(clunk, cabin.position, 0.8f);
                if (motor != null) motor.UnPause();
            }
            y = Mathf.MoveTowards(y, to, speed * Time.deltaTime);
            float shake = Mathf.PerlinNoise(Time.time * 18f, 0.3f) * 0.015f;
            PlaceCabin(y + shake, withHero);
            if (motor != null) motor.pitch = 0.75f + Mathf.PerlinNoise(Time.time * 2f, 1f) * 0.1f;
            yield return null;
        }
        PlaceCabin(to, withHero);
        if (motor != null) motor.Stop();
        if (creak != null) creak.Stop();
        Play(clunk, cabin.position, 1f);
        Haptics.Play(Haptics.Strength.Medium);
        CabinFloor = floor;
        Gates(false);
        if (withHero)
        {
            hero.SetDoorwayWalk(false);
            CityCheckpoints.Reach(4);
        }
        Riding = false;
        moving = false;
    }

    private void PlaceCabin(float floor, bool carryHero = false)
    {
        if (cabin == null) return;
        Vector3 p = cabin.position;
        p.y = floor;
        cabin.position = p;
        if (carryHero)
        {
            Vector3 h = hero.transform.position;
            hero.PlaceInDoorway(new Vector3(h.x, floor + 0.92f, h.z), hero.transform.rotation);
        }
    }

    private static void Play(AudioClip clip, Vector3 at, float volume)
    {
        if (clip != null) AudioSource.PlayClipAtPoint(clip, at, volume);
    }
}
