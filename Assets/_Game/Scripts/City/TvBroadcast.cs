using System.Collections;
using UnityEngine;

// The old television left on in an abandoned flat. Its blue flicker shows from the stairs; inside, the
// announcer's muffled voice and the hiss of a bad signal. The first time the hero walks in front of it he
// stops and turns to it: on screen is the notice for escaped prisoner 048 — his own silhouette. A few
// seconds, the camera closes in, then he goes on. (The moment he understands the whole city hunts him.)
public sealed class TvBroadcast : MonoBehaviour, ICityRestore
{
    [SerializeField] private SideViewPlayer hero;
    [SerializeField] private SystemScreen screen;
    [SerializeField] private AudioSource hiss;
    [SerializeField] private AudioSource voice;
    [SerializeField] private float triggerX;
    [SerializeField] private float floorY;
    [SerializeField, Min(1f)] private float watchSeconds = 3.6f;

    public bool Seen { get; private set; }

    private void Start()
    {
        if (screen != null) screen.SetMode(SystemScreen.Mode.Wanted);
        if (hiss != null && hiss.clip == null) hiss.clip = CitySfx.Load("TvStatic");
        if (voice != null && voice.clip == null) voice.clip = CitySfx.Load("Announcer");
        if (hiss != null && hiss.clip != null) { hiss.loop = true; hiss.Play(); }
        if (voice != null && voice.clip != null) { voice.loop = true; voice.Play(); }
    }

    public void RestoreTo(int checkpoint)
    {
        if (checkpoint >= 4) Seen = true;
    }

    private void Update()
    {
        if (screen != null) screen.Flicker = 0.25f + Mathf.PerlinNoise(Time.time * 2f, 0.4f) * 0.3f;
        if (Seen || hero == null) return;
        Vector3 h = hero.transform.position;
        if (Mathf.Abs(h.x - triggerX) < 0.5f && Mathf.Abs(h.y - 0.9f - floorY) < 0.5f && hero.enabled)
            StartCoroutine(Watch());
    }

    private IEnumerator Watch()
    {
        Seen = true;
        hero.SetDoorwayWalk(true);
        var bridge = hero.GetComponentInChildren<PrisonerAnimatorBridge>();
        var motion = hero.GetComponent<CellMotion>();
        if (motion != null) motion.enabled = false;
        if (bridge != null)
        {
            bridge.BeginOverride("Idle", 1f, true, 0.4f);
            // Half turned to the set on the back wall.
            bridge.SetOverrideRotation(Quaternion.Euler(0f, 160f, 0f));
        }
        var cam = CityCamera.Instance;
        if (cam != null)
        {
            var f = cam.Evaluate(h0());
            f.fromX = (triggerX + transform.position.x) * 0.5f;
            f.distance *= 0.62f;
            f.height = 0.9f;
            f.lookHeight = 0.5f;
            f.lookDepth = 2.5f;
            f.followHeight = 1f;
            cam.Hold(f, 1.6f);
        }
        if (voice != null) voice.volume *= 1.5f;
        yield return new WaitForSeconds(watchSeconds);
        if (voice != null) voice.volume /= 1.5f;
        if (cam != null) cam.ReleaseHold(1.8f);
        if (bridge != null) bridge.EndOverride();
        if (motion != null) motion.enabled = true;
        hero.SetDoorwayWalk(false);
        CityCheckpoints.Reach(3);
    }

    private float h0() => hero.transform.position.x;
}
