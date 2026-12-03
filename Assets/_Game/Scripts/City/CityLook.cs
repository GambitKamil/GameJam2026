using UnityEngine;

// Per-scene render settings the city needs on top of the quality level: a longer shadow distance (the
// searchlight's cover shadows must reach the far camera on the street) and a few more lights per pixel on
// desktop. Restored when the scene ends.
public sealed class CityLook : MonoBehaviour
{
    [SerializeField, Min(10f)] private float shadowDistance = 55f;
    [SerializeField, Range(0, 8)] private int desktopPixelLights = 4;

    private float previousShadowDistance;
    private int previousPixelLights;

    private void OnEnable()
    {
        previousShadowDistance = QualitySettings.shadowDistance;
        previousPixelLights = QualitySettings.pixelLightCount;
        QualitySettings.shadowDistance = shadowDistance;
        if (!PhoneView.Active) QualitySettings.pixelLightCount = Mathf.Max(previousPixelLights, desktopPixelLights);
    }

    private void OnDisable()
    {
        QualitySettings.shadowDistance = previousShadowDistance;
        QualitySettings.pixelLightCount = previousPixelLights;
    }
}
