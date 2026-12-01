using System.Collections.Generic;
using UnityEngine;

// Sits on the "Depth Layers" root: the wall marks the depth builder hid behind opened windows, so a
// rebuild can show them again. No runtime behaviour.
public sealed class DepthLayersRecord : MonoBehaviour
{
    public List<Renderer> hidden = new List<Renderer>();
}
