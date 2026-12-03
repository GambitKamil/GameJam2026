using System.Collections;
using UnityEngine;

// An old steel walkway between two roofs. It groans under the hero and starts to tear loose behind him,
// section after section dropping away (a run stays ahead of the tear; the jump off its far end is his), the
// pieces fall into the
// street with a long crash, dust rises, the camera shakes and down in the street the guards' torches swing
// up at the noise. Control is never taken: the run and the jump off its far end are the player's.
public sealed class CollapsingWalkway : MonoBehaviour, ICityRestore
{
    [SerializeField] private SideViewPlayer hero;
    [SerializeField] private Collider deck;
    [SerializeField] private Transform[] pieces = new Transform[0];
    [SerializeField] private Vector2 spanX = new Vector2(182f, 190f);
    [SerializeField] private float deckY = 20f;
    [SerializeField, Min(0.2f)] private float holdSeconds = 0.6f;
    [Tooltip("How fast the tear runs along the walkway, m/s (a run outpaces it, a walk barely does).")]
    [SerializeField, Min(0.5f)] private float frontSpeed = 3f;
    [SerializeField] private ParticleSystem dust;
    [SerializeField] private AudioSource groan;
    [SerializeField] private AudioClip crash;
    [SerializeField] private Searchlight[] lookUp = new Searchlight[0];
    [SerializeField] private int restoredFrom = 5;

    public bool Fallen { get; private set; }
    private bool started;

    public void RestoreTo(int checkpoint)
    {
        if (checkpoint < restoredFrom) return;
        Fallen = true;
        started = true;
        if (deck != null) deck.enabled = false;
        foreach (Transform p in pieces) if (p != null) p.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (started || hero == null) return;
        Vector3 h = hero.transform.position;
        if (h.x > spanX.x + 0.3f && h.x < spanX.y && Mathf.Abs(h.y - 0.9f - deckY) < 0.4f)
            StartCoroutine(Collapse());
    }

    private IEnumerator Collapse()
    {
        started = true;
        if (crash == null) crash = CitySfx.Load("MetalCrash");
        if (groan != null) groan.Play();
        Haptics.Play(Haptics.Strength.Light);
        if (CityCamera.Instance != null) CityCamera.Instance.Punch(0.03f, 0.4f);
        // The tear runs along the walkway behind him, section by section: running keeps ahead of it.
        var rest = new Vector3[pieces.Length];
        var falling = new bool[pieces.Length];
        var vel = new Vector3[pieces.Length];
        var spin = new Vector3[pieces.Length];
        var cols = new Collider[pieces.Length];
        for (int i = 0; i < pieces.Length; i++)
        {
            rest[i] = pieces[i].position;
            cols[i] = pieces[i].GetComponentInChildren<Collider>();
            vel[i] = new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(-0.3f, 0.4f), Random.Range(0f, 1.2f));
            spin[i] = Random.insideUnitSphere * 90f;
        }
        bool crashed = false;
        float t = 0f;
        int down = 0;
        while (down < pieces.Length || t < holdSeconds + 4f)
        {
            t += Time.deltaTime;
            float front = spanX.x + Mathf.Max(0f, t - holdSeconds) * frontSpeed;
            for (int i = 0; i < pieces.Length; i++)
            {
                if (pieces[i] == null) continue;
                if (!falling[i])
                {
                    // Ahead of the tear: it trembles and sags more the closer the tear comes.
                    float near = Mathf.Clamp01(1f - (rest[i].x - front) / 3f);
                    pieces[i].position = rest[i] + Vector3.down * near * 0.18f + Random.insideUnitSphere * 0.01f * near;
                    if (rest[i].x < front)
                    {
                        falling[i] = true;
                        down++;
                        if (cols[i] != null) cols[i].enabled = false;
                        if (!crashed && crash != null)
                        {
                            crashed = true;
                            AudioSource.PlayClipAtPoint(crash, rest[i], 1f);
                            Haptics.Play(Haptics.Strength.Heavy);
                            foreach (Searchlight s in lookUp)
                                if (s != null) s.AimAt(new Vector3((spanX.x + spanX.y) * 0.5f, deckY, 0f), 0.8f);
                        }
                        if (CityCamera.Instance != null) CityCamera.Instance.Punch(0.06f, 0.35f);
                        if (dust != null) { dust.transform.position = rest[i]; dust.Emit(25); }
                    }
                    continue;
                }
                vel[i] += Physics.gravity * Time.deltaTime;
                pieces[i].position += vel[i] * Time.deltaTime;
                pieces[i].rotation = Quaternion.Euler(spin[i] * Time.deltaTime) * pieces[i].rotation;
                if (pieces[i].position.y < deckY - 25f) pieces[i].gameObject.SetActive(false);
            }
            yield return null;
        }
        Fallen = true;
        if (deck != null) deck.enabled = false;
        if (crash != null) AudioSource.PlayClipAtPoint(crash, transform.position + Vector3.down * 18f, 0.6f);
    }
}
