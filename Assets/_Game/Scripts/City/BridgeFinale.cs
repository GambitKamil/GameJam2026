using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// The end of the chapter. Across the last jump the old steel behind him gives way: girders and deck slabs
// shear off and drop into the ravine with a long roar, dust boils up, the camera shakes. The guards and the
// truck stop at the torn edge; their lights find him across the gap and can do nothing. The camera draws far
// back — the hero small on the far side, the whole controlled city behind, and on the horizon the lit
// complex where the next chapter waits — while the alarm and the music die away. Then black.
public sealed class BridgeFinale : MonoBehaviour, ICityRestore
{
    [SerializeField] private SideViewPlayer hero;
    [SerializeField] private CityChase chase;
    [SerializeField] private Transform[] fallingPieces = new Transform[0];
    [SerializeField] private Collider[] fallingColliders = new Collider[0];
    [SerializeField] private float landingX = 348.5f;
    [SerializeField] private ParticleSystem dust;
    [SerializeField] private AudioClip crash;
    [SerializeField] private SquareControl square;
    [SerializeField] private CityCamera.Framing finalShot;
    [SerializeField, Min(1f)] private float endSeconds = 9f;

    public bool Done { get; private set; }

    public void RestoreTo(int checkpoint) { }

    private void Update()
    {
        if (Done || hero == null) return;
        if (hero.transform.position.x > landingX && hero.transform.position.y > -1f)
            StartCoroutine(Finale());
    }

    private IEnumerator Finale()
    {
        Done = true;
        if (crash == null) crash = CitySfx.Load("MetalCrash");
        yield return new WaitForSeconds(0.35f);
        foreach (Collider c in fallingColliders) if (c != null) c.enabled = false;
        if (crash != null) AudioSource.PlayClipAtPoint(crash, hero.transform.position + Vector3.left * 8f, 1f);
        Haptics.Play(Haptics.Strength.Heavy);
        var cam = CityCamera.Instance;
        if (cam != null) cam.Punch(0.18f, 1.4f);
        if (dust != null) dust.Play();
        if (chase != null) chase.HaltAtEdge();
        StartCoroutine(Fall());

        // He steps away from the edge and the frame opens out.
        yield return new WaitForSeconds(1.2f);
        hero.SetDoorwayWalk(true);
        var motion = hero.GetComponent<CellMotion>();
        if (motion != null) motion.Face(-1f);
        if (cam != null) cam.Hold(finalShot, 5f);
        // Let everything fade: alarm, music, the city's noise.
        float start = AudioListener.volume;
        for (float t = 0f; t < endSeconds; t += Time.deltaTime)
        {
            AudioListener.volume = Mathf.Lerp(start, start * 0.25f, t / endSeconds);
            yield return null;
        }
        AudioListener.volume = start;
        GameManager game = GameManager.Instance;
        if (game != null && game.State == GameState.Playing)
        {
            // The game's own route takes it from here: its fade to black, then its ending screen with buttons.
            game.CompleteCurrentLevel();
            yield break;
        }
        // Opened on its own (editor): just fade out.
        yield return FadeOut(2.5f);
    }

    private IEnumerator Fall()
    {
        var vel = new Vector3[fallingPieces.Length];
        var spin = new Vector3[fallingPieces.Length];
        var delay = new float[fallingPieces.Length];
        for (int i = 0; i < fallingPieces.Length; i++)
        {
            vel[i] = new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(-0.5f, 0.5f), Random.Range(-0.3f, 0.6f));
            spin[i] = new Vector3(Random.Range(-40f, 40f), Random.Range(-20f, 20f), Random.Range(-60f, 60f));
            // The sections tear loose one after another from the far end back towards the guards.
            delay[i] = (landingX - fallingPieces[i].position.x) * 0.05f + Random.Range(0f, 0.25f);
        }
        for (float t = 0f; t < 7f; t += Time.deltaTime)
        {
            for (int i = 0; i < fallingPieces.Length; i++)
            {
                if (fallingPieces[i] == null || t < delay[i]) continue;
                vel[i] += Physics.gravity * Time.deltaTime;
                fallingPieces[i].position += vel[i] * Time.deltaTime;
                fallingPieces[i].rotation = Quaternion.Euler(spin[i] * Time.deltaTime) * fallingPieces[i].rotation;
            }
            yield return null;
        }
        foreach (Transform p in fallingPieces) if (p != null) p.gameObject.SetActive(false);
    }

    private IEnumerator FadeOut(float seconds)
    {
        var go = new GameObject("Chapter end", typeof(Canvas), typeof(Image));
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 800;
        var img = go.GetComponent<Image>();
        img.raycastTarget = false;
        img.color = new Color(0f, 0f, 0f, 0f);
        img.rectTransform.anchorMin = Vector2.zero;
        img.rectTransform.anchorMax = Vector2.one;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            img.color = new Color(0f, 0f, 0f, Mathf.SmoothStep(0f, 1f, t / seconds));
            yield return null;
        }
        img.color = Color.black;
    }
}
