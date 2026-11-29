using UnityEngine;

// Warm kitchen, cold freezer: the scene's global mood (ambient, fog, back light and the camera grade)
// follows where the prisoner is. Left of the cold-store door everything is warm and yellowish; past the
// door it eases into the scene's own cold palette, which the laundry keeps too.
[DefaultExecutionOrder(300)]
public sealed class ZoneAtmosphere : MonoBehaviour
{
    public static ZoneAtmosphere Instance { get; private set; }

    [SerializeField] private Transform player;
    [SerializeField] private Light backLight;
    [SerializeField] private KitchenGrade grade;

    [Header("Where the mood changes (world X)")]
    [SerializeField] private float warmUntil = 11.8f;
    [SerializeField] private float coldFrom = 13.9f;

    [Header("Kitchen warmth")]
    [SerializeField] private Color warmSky = new Color(0.16f, 0.12f, 0.075f);
    [SerializeField] private Color warmEquator = new Color(0.115f, 0.085f, 0.052f);
    [SerializeField] private Color warmGround = new Color(0.048f, 0.034f, 0.022f);
    [SerializeField] private Color warmFog = new Color(0.12f, 0.09f, 0.058f);
    [SerializeField] private Color warmBackLight = new Color(0.88f, 0.68f, 0.44f);
    [SerializeField, Min(0.1f)] private float blendSeconds = 0.6f;

    [Header("Sewer under the laundry")]
    [SerializeField] private Color sewerSky = new Color(0.05f, 0.08f, 0.09f);
    [SerializeField] private Color sewerEquator = new Color(0.038f, 0.058f, 0.066f);
    [SerializeField] private Color sewerGround = new Color(0.01f, 0.016f, 0.02f);
    [SerializeField] private Color sewerFog = new Color(0.02f, 0.045f, 0.055f);
    [SerializeField] private Color underwaterFog = new Color(0.02f, 0.1f, 0.11f);
    [Tooltip("Linear fog start / end in the sewer and with the head under water.")]
    [SerializeField] private Vector2 sewerFogRange = new Vector2(13f, 34f);
    [SerializeField] private Vector2 underwaterFogRange = new Vector2(9f, 21f);

    // Set by the power cut: scales the ambient light (1 = normal).
    public float Scale { get; set; } = 1f;
    // Set by UnderwaterEffectsController.
    public float SewerBlend { get; set; }
    public float UnderwaterBlend { get; set; }

    private Color coldSky, coldEquator, coldGround, coldFog, coldBack;
    private float warmth = -1f;
    private float fogStart, fogEnd, fogDensity;

    private void Awake()
    {
        Instance = this;
        coldSky = RenderSettings.ambientSkyColor;
        coldEquator = RenderSettings.ambientEquatorColor;
        coldGround = RenderSettings.ambientGroundColor;
        coldFog = RenderSettings.fogColor;
        if (backLight != null) coldBack = backLight.color;
        fogStart = RenderSettings.fogStartDistance;
        fogEnd = RenderSettings.fogEndDistance;
        fogDensity = RenderSettings.fogDensity;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void LateUpdate()
    {
        float x = player != null ? player.position.x : 0f;
        float target = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(warmUntil, coldFrom, x));
        warmth = warmth < 0f ? target : Mathf.MoveTowards(warmth, target, Time.deltaTime / blendSeconds);

        RenderSettings.ambientSkyColor = Color.Lerp(coldSky, warmSky, warmth) * Scale;
        RenderSettings.ambientEquatorColor = Color.Lerp(coldEquator, warmEquator, warmth) * Scale;
        RenderSettings.ambientGroundColor = Color.Lerp(coldGround, warmGround, warmth) * Scale;
        RenderSettings.fogColor = Color.Lerp(coldFog, warmFog, warmth) * Mathf.Lerp(0.5f, 1f, Scale);
        if (backLight != null) backLight.color = Color.Lerp(coldBack, warmBackLight, warmth);
        if (grade != null) grade.Warmth = warmth;

        float sewer = SewerBlend;
        if (sewer <= 0.001f)
        {
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;
            RenderSettings.fogDensity = fogDensity;
            return;
        }
        float under = UnderwaterBlend;
        RenderSettings.ambientSkyColor = Color.Lerp(RenderSettings.ambientSkyColor, sewerSky, sewer);
        RenderSettings.ambientEquatorColor = Color.Lerp(RenderSettings.ambientEquatorColor, sewerEquator, sewer);
        RenderSettings.ambientGroundColor = Color.Lerp(RenderSettings.ambientGroundColor, sewerGround, sewer);
        RenderSettings.fogColor = Color.Lerp(Color.Lerp(RenderSettings.fogColor, sewerFog, sewer), underwaterFog, under);
        Vector2 range = Vector2.Lerp(sewerFogRange, underwaterFogRange, under);
        RenderSettings.fogStartDistance = Mathf.Lerp(fogStart, range.x, sewer);
        RenderSettings.fogEndDistance = Mathf.Lerp(fogEnd, range.y, sewer);
        RenderSettings.fogDensity = Mathf.Lerp(fogDensity, Mathf.Lerp(0.035f, 0.08f, under), sewer);
    }
}
