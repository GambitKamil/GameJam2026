using UnityEngine;

// The city's air: rain (louder in the open, a patter on the roof when he is inside), wind between the
// buildings (stronger the higher he is), a far electrical hum, and distant sirens drifting past from
// different sides now and then. Clips are Inspector slots (real recordings drop straight in); empty slots
// fall back to the generated set in Resources/CitySfx.
public sealed class CityAmbience : MonoBehaviour
{
    [SerializeField] private Transform listenerAnchor;
    [SerializeField] private AudioClip rain;
    [SerializeField] private AudioClip rainOnRoof;
    [SerializeField] private AudioClip wind;
    [SerializeField] private AudioClip hum;
    [SerializeField] private AudioClip[] sirens = new AudioClip[0];
    [SerializeField, Range(0f, 1f)] private float rainVolume = 0.5f;
    [SerializeField, Range(0f, 1f)] private float windVolume = 0.28f;
    [SerializeField, Range(0f, 1f)] private float humVolume = 0.08f;
    [SerializeField] private Vector2 sirenEvery = new Vector2(22f, 48f);
    [Tooltip("Indoors: x from, x to, and the height below which the hero is inside (rain becomes a roof patter).")]
    [SerializeField] private Vector3[] indoors = new Vector3[0];
    [SerializeField] private Transform hero;
    [SerializeField] private float groundY;

    private AudioSource rainSource, roofSource, windSource, humSource, sirenSource;
    private float nextSiren;
    private float indoorMix;

    public float RainScale { get; set; } = 1f;

    private void Awake()
    {
        if (rain == null) rain = CitySfx.Load("RainLoop");
        if (rainOnRoof == null) rainOnRoof = CitySfx.Load("RainRoof");
        if (wind == null) wind = CitySfx.Load("WindLoop");
        if (hum == null) hum = CitySfx.Load("HumLoop");
        if (sirens == null || sirens.Length == 0)
        {
            var s = CitySfx.Load("SirenFar");
            sirens = s != null ? new[] { s } : Resources.LoadAll<AudioClip>("CueClips/Siren");
        }
        rainSource = Loop("Rain", rain);
        roofSource = Loop("Rain on roof", rainOnRoof);
        windSource = Loop("Wind", wind);
        humSource = Loop("Hum", hum);
        sirenSource = gameObject.AddComponent<AudioSource>();
        sirenSource.playOnAwake = false;
        sirenSource.spatialBlend = 0f;
        nextSiren = Time.time + Random.Range(6f, 14f);
    }

    private AudioSource Loop(string name, AudioClip clip)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var s = go.AddComponent<AudioSource>();
        s.clip = clip;
        s.loop = true;
        s.playOnAwake = false;
        s.spatialBlend = 0f;
        s.volume = 0f;
        s.time = clip != null ? Random.Range(0f, clip.length * 0.9f) : 0f;
        if (clip != null) s.Play();
        return s;
    }

    private void Update()
    {
        Transform a = listenerAnchor != null ? listenerAnchor : transform;
        float x = a.position.x;
        bool inside = false;
        Vector3 h = hero != null ? hero.position : a.position;
        foreach (Vector3 span in indoors)
            if (h.x > span.x && h.x < span.y && h.y < span.z) inside = true;
        indoorMix = Mathf.MoveTowards(indoorMix, inside ? 1f : 0f, Time.deltaTime * 0.8f);
        float height = Mathf.Max(0f, h.y - groundY);
        rainSource.volume = rainVolume * RainScale * (1f - indoorMix * 0.85f);
        roofSource.volume = rainVolume * RainScale * indoorMix * 0.6f;
        float gust = 0.7f + 0.3f * Mathf.PerlinNoise(Time.time * 0.08f, 1.7f) + Mathf.Pow(Mathf.PerlinNoise(Time.time * 0.21f, 4.2f), 3f) * 0.6f;
        windSource.volume = windVolume * gust * (1f + Mathf.Clamp01(height / 25f) * 1.4f) * (1f - indoorMix * 0.6f);
        windSource.pitch = 0.9f + gust * 0.12f;
        humSource.volume = humVolume;

        if (Time.time >= nextSiren && sirens.Length > 0)
        {
            nextSiren = Time.time + Random.Range(sirenEvery.x, sirenEvery.y);
            AudioClip c = sirens[Random.Range(0, sirens.Length)];
            if (c != null)
            {
                sirenSource.panStereo = Random.Range(-0.8f, 0.8f);
                sirenSource.pitch = Random.Range(0.9f, 1.05f);
                sirenSource.PlayOneShot(c, Random.Range(0.12f, 0.22f) * (1f - indoorMix * 0.5f));
            }
        }
    }
}
