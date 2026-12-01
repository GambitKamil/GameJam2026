using UnityEngine;

[RequireComponent(typeof(Camera))]
public sealed class KitchenGrade : MonoBehaviour
{
    [SerializeField] private Shader grade;
    [SerializeField, Range(0f, 1f)] private float cellDesaturation;
    private Material material;
    private static readonly int WarmthId = Shader.PropertyToID("_Warmth");
    private static readonly int UnderwaterId = Shader.PropertyToID("_Underwater");
    private static readonly int SuffocationId = Shader.PropertyToID("_Suffocation");
    private static readonly int CellDesaturationId = Shader.PropertyToID("_CellDesaturation");

    // 0 = cold grade, 1 = warm kitchen grade. Driven by ZoneAtmosphere.
    public float Warmth { get; set; }
    // 0..1, driven by the sewer: head under water / running out of air.
    public float Underwater { get; set; }
    public float Suffocation { get; set; }

    private void OnEnable()
    {
        if (cellDesaturation > 0f)
            GetComponent<Camera>().depthTextureMode |= DepthTextureMode.Depth;
    }

    private void OnRenderImage(RenderTexture source, RenderTexture destination)
    {
        if (grade == null || !grade.isSupported)
        {
            Graphics.Blit(source, destination);
            return;
        }

        if (material == null)
            material = new Material(grade) { hideFlags = HideFlags.HideAndDontSave };
        // The phone look is an overcast neutral grey: neither the cold store's blue nor the kitchen's
        // amber, so the wood and painted things keep their colour.
        material.SetFloat(WarmthId, PhoneView.Active ? 0.45f + 0.15f * Warmth : Warmth);
        material.SetFloat(UnderwaterId, Underwater);
        material.SetFloat(SuffocationId, Suffocation);
        material.SetFloat(CellDesaturationId, cellDesaturation);
        Graphics.Blit(source, destination, material);
    }

    private void OnDisable()
    {
        if (material != null)
            Destroy(material);
    }
}
