using UnityEngine;

[AddComponentMenu("")]
internal sealed class PrisonAmbience : MonoBehaviour
{
    private PrisonSfx drips;
    private PrisonSfx tension;
    private AudioClip[] drops;
    private ParticleSystem dripRipple;
    private float nextDrip;
    private int nextDrop;
    private float tensionLevel;
    private float tensionGain = 1f;
    private bool ducked;

    internal static PrisonAmbience Play(Transform owner, float ventilationLevel, float tensionLevel,
        ParticleSystem dripRipple = null)
    {
        var ambience = owner.gameObject.AddComponent<PrisonAmbience>();
        var ventilation = PrisonSfx.Create(owner, "Prison ventilation");
        ventilation.PlayLoop(PrisonSfx.Load("Ventilation"), ventilationLevel);

        ambience.tension = PrisonSfx.Create(owner, "Tension bed");
        ambience.tensionLevel = tensionLevel;
        ambience.tension.PlayLoop(PrisonSfx.Load("TensionBed"), tensionLevel);

        ambience.drips = PrisonSfx.Create(owner, "Water drips");
        ambience.drops = PrisonSfx.LoadAll("WaterDrops");
        ambience.dripRipple = dripRipple;
        ambience.nextDrip = Random.Range(2.5f, 5f);
        return ambience;
    }

    internal void DuckTension(bool value) => ducked = value;

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f)
            return;

        float gain = Mathf.MoveTowards(tensionGain, ducked ? 0.32f : 1f, dt * (ducked ? 7f : 2f));
        if (gain != tensionGain)
        {
            tensionGain = gain;
            tension.SetLevel(tensionLevel * tensionGain);
        }

        nextDrip -= dt;
        if (nextDrip <= 0f && !ducked)
        {
            drips.PlayNext(drops, ref nextDrop, Random.Range(0.30f, 0.46f));
            if (dripRipple != null)
                dripRipple.Play();
            nextDrip = Random.Range(4.5f, 9f);
        }
    }
}
