using UnityEngine;

// Soaked after the water: the Blender prisoner's uniform and skin go darker and glossy, then dry over
// time. Replaces dripping particles, which read as fake. Lives on the prisoner model (added at runtime).
[RequireComponent(typeof(PrisonerAnimatorBridge))]
public sealed class PrisonerWetness : MonoBehaviour
{
    [SerializeField, Range(0.2f, 1f)] private float wetDarkening = 0.6f;
    [SerializeField, Range(0f, 1f)] private float wetGloss = 1f;
    [SerializeField, Min(1f)] private float dryingSeconds = 40f;

    private SkinnedMeshRenderer[] renderers = new SkinnedMeshRenderer[0];
    private Color[][] baseColors;
    private float[][] baseGloss;
    private MaterialPropertyBlock block;
    private float wet;
    private float applied = -1f;
    private SwimmingController swimmer;

    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int GlossScaleId = Shader.PropertyToID("_GlossMapScale");
    private static readonly int GlossId = Shader.PropertyToID("_Glossiness");

    public float Wetness => wet;

    public static PrisonerWetness On(PrisonerAnimatorBridge model)
    {
        if (model == null) return null;
        var wetness = model.GetComponent<PrisonerWetness>();
        return wetness != null ? wetness : model.gameObject.AddComponent<PrisonerWetness>();
    }

    public void Soak() => wet = 1f;

    private void Awake()
    {
        block = new MaterialPropertyBlock();
        renderers = GetComponentsInChildren<SkinnedMeshRenderer>(true);
        baseColors = new Color[renderers.Length][];
        baseGloss = new float[renderers.Length][];
        for (int r = 0; r < renderers.Length; r++)
        {
            Material[] materials = renderers[r].sharedMaterials;
            baseColors[r] = new Color[materials.Length];
            baseGloss[r] = new float[materials.Length];
            for (int m = 0; m < materials.Length; m++)
            {
                Material mat = materials[m];
                baseColors[r][m] = mat != null && mat.HasProperty(ColorId) ? mat.GetColor(ColorId) : Color.white;
                baseGloss[r][m] = mat != null && mat.HasProperty(GlossScaleId) ? mat.GetFloat(GlossScaleId)
                    : mat != null && mat.HasProperty(GlossId) ? mat.GetFloat(GlossId) : 0.5f;
            }
        }
        swimmer = FindFirstObjectByType<SwimmingController>();
    }

    private void Update()
    {
        if (swimmer != null && swimmer.IsSwimming)
            wet = 1f;
        else if (wet > 0f)
            wet = Mathf.Max(0f, wet - Time.deltaTime / dryingSeconds);
        // Dries unevenly fast at first, slowly at the end.
        float look = Mathf.Sqrt(wet);
        if (Mathf.Abs(look - applied) < 0.004f) return;
        applied = look;
        for (int r = 0; r < renderers.Length; r++)
        {
            if (renderers[r] == null) continue;
            for (int m = 0; m < baseColors[r].Length; m++)
            {
                renderers[r].GetPropertyBlock(block, m);
                Color c = baseColors[r][m];
                Color dark = new Color(c.r * wetDarkening, c.g * wetDarkening, c.b * wetDarkening, c.a);
                block.SetColor(ColorId, Color.Lerp(c, dark, look));
                float gloss = Mathf.Lerp(baseGloss[r][m], wetGloss, look);
                block.SetFloat(GlossScaleId, gloss);
                block.SetFloat(GlossId, gloss);
                renderers[r].SetPropertyBlock(block, m);
            }
        }
    }
}
