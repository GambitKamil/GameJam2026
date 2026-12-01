using System.Collections.Generic;
using UnityEngine;

// Editor bookkeeping on a ventilation lamp: its original materials, scales and light settings, so the
// lamp look pass (Tools > Look > Ventilation) can be undone and run again. No runtime behaviour.
public sealed class LampLookRecord : MonoBehaviour
{
    public List<Renderer> renderers = new List<Renderer>();
    public List<Material> materials = new List<Material>();
    public List<Vector3> scales = new List<Vector3>();
    public List<Light> lights = new List<Light>();
    public List<float> intensities = new List<float>();
    public List<float> angles = new List<float>();
}
