using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Ventilation look pass: the eight identical steam lamps get different characters (dim, failing, narrow
// hooded, wide flood, caged), and the back wall goes darker and dirtier so the grilles and cones stand out.
// The lighting cycle is untouched: base intensities and material colours are what it scales.
// Re-runnable: the previous pass is undone first (LampLookRecord, "Vent grime" root).
public static class VentilationLook
{
    private const string Folder = "Assets/_Game/Art/Depth/Ventilation/";
    private enum Kind { Caged, Dim, Narrow, Failing, Wide, Plain }

    // Left to right along the corridor.
    private static readonly Kind[] Plan = { Kind.Caged, Kind.Dim, Kind.Narrow, Kind.Failing, Kind.Wide, Kind.Dim, Kind.Narrow, Kind.Plain };

    [MenuItem("Tools/Look/Ventilation: Lamps And Grime")]
    private static void Menu() => Debug.Log(Apply());

    public static string Apply()
    {
        if (EditorSceneManager.GetActiveScene().name != "Kitchen_Ventilation")
            return "open Kitchen_Ventilation first";
        if (!AssetDatabase.IsValidFolder("Assets/_Game/Art/Depth/Ventilation"))
            AssetDatabase.CreateFolder("Assets/_Game/Art/Depth", "Ventilation");
        var lamps = Object.FindObjectsByType<SteamGlow>(FindObjectsSortMode.None).OrderBy(l => l.transform.position.x).ToList();
        string report = "";
        for (int i = 0; i < lamps.Count; i++)
        {
            Transform lamp = lamps[i].transform;
            Revert(lamp);
            Kind kind = Plan[Mathf.Min(i, Plan.Length - 1)];
            Shape(lamp, kind);
            report += lamp.position.x.ToString("0.0") + ":" + kind + " ";
        }
        report += "| " + Grime();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        return report;
    }

    // ---------- lamps ----------

    private static void Revert(Transform lamp)
    {
        var rec = lamp.GetComponent<LampLookRecord>();
        if (rec == null)
        {
            rec = lamp.gameObject.AddComponent<LampLookRecord>();
            Remember(lamp, rec);
            return;
        }
        for (int i = 0; i < rec.renderers.Count; i++)
            if (rec.renderers[i] != null) { rec.renderers[i].sharedMaterial = rec.materials[i]; rec.renderers[i].transform.localScale = rec.scales[i]; }
        for (int i = 0; i < rec.lights.Count; i++)
            if (rec.lights[i] != null) { rec.lights[i].intensity = rec.intensities[i]; rec.lights[i].spotAngle = rec.angles[i]; }
        Transform extra = lamp.Find("Lamp variant");
        if (extra != null) Object.DestroyImmediate(extra.gameObject);
        var fault = lamp.GetComponent<LampFault>();
        if (fault != null) Object.DestroyImmediate(fault);
    }

    private static void Remember(Transform lamp, LampLookRecord rec)
    {
        foreach (Renderer r in lamp.GetComponentsInChildren<Renderer>(true))
        {
            rec.renderers.Add(r);
            rec.materials.Add(r.sharedMaterial);
            rec.scales.Add(r.transform.localScale);
        }
        foreach (Light l in lamp.GetComponentsInChildren<Light>(true))
        {
            rec.lights.Add(l);
            rec.intensities.Add(l.intensity);
            rec.angles.Add(l.spotAngle);
        }
    }

    private static void Shape(Transform lamp, Kind kind)
    {
        Transform beam = Child(lamp, "Dust beam"), pool = Child(lamp, "Floor pool"), haze = Child(lamp, "Steam light haze");
        Light spot = Child(lamp, "Steam light pool")?.GetComponent<Light>();
        Light flare = Child(lamp, "Steam flare")?.GetComponent<Light>();
        Transform nozzle = Child(lamp, "Nozzle glow");
        var extra = new GameObject("Lamp variant").transform;
        extra.SetParent(lamp, false);
        Material steel = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Corridor/DarkMachineSteel.mat");

        switch (kind)
        {
            case Kind.Dim:
                // A tired lamp: under half the light, a fainter cone.
                Scale(spot, 0.4f); Scale(flare, 0.45f);
                foreach (Transform t in new[] { beam, pool, haze })
                    if (t != null) Dim(t.GetComponent<Renderer>(), 0.5f);
                break;
            case Kind.Narrow:
                // A hood over the outlet: a tight, hard cone.
                if (spot != null) spot.spotAngle = 38f;
                Stretch(beam, 0.55f); Stretch(pool, 0.6f); Stretch(haze, 0.62f);
                Scale(spot, 1.2f);
                var hood = Part(PrimitiveType.Cylinder, "Hood", extra, nozzle.localPosition + new Vector3(0.05f, 0.05f, 0f), new Vector3(0.34f, 0.05f, 0.34f), steel);
                Part(PrimitiveType.Cylinder, "Hood neck", extra, nozzle.localPosition + new Vector3(0.05f, 0.12f, 0f), new Vector3(0.12f, 0.06f, 0.12f), steel);
                hood.transform.localRotation = Quaternion.identity;
                break;
            case Kind.Wide:
                // A flood reflector: broad and soft, a little weaker.
                if (spot != null) spot.spotAngle = 92f;
                Stretch(beam, 1.45f); Stretch(pool, 1.5f); Stretch(haze, 1.35f);
                Scale(spot, 0.85f);
                Part(PrimitiveType.Cube, "Reflector", extra, nozzle.localPosition + new Vector3(0.02f, 0.06f, 0f), new Vector3(0.55f, 0.04f, 0.32f), steel);
                Part(PrimitiveType.Cube, "Reflector lip L", extra, nozzle.localPosition + new Vector3(-0.27f, 0.0f, 0f), new Vector3(0.03f, 0.12f, 0.32f), steel);
                Part(PrimitiveType.Cube, "Reflector lip R", extra, nozzle.localPosition + new Vector3(0.31f, 0.0f, 0f), new Vector3(0.03f, 0.12f, 0.32f), steel);
                break;
            case Kind.Caged:
                // A wire cage round the outlet: the bars break up the glow.
                for (int i = 0; i < 6; i++)
                {
                    float a = i * Mathf.PI / 3f;
                    Part(PrimitiveType.Cube, "Cage bar", extra, nozzle.localPosition + new Vector3(0f, -0.06f, 0f) + new Vector3(Mathf.Cos(a) * 0.12f, 0f, Mathf.Sin(a) * 0.12f), new Vector3(0.012f, 0.2f, 0.012f), steel);
                }
                for (int k = 0; k < 2; k++)
                    Part(PrimitiveType.Cylinder, "Cage ring", extra, nozzle.localPosition + new Vector3(0f, -0.15f + k * 0.17f, 0f), new Vector3(0.25f, 0.006f, 0.25f), steel);
                Scale(spot, 0.9f);
                break;
            case Kind.Failing:
                var fault = lamp.gameObject.AddComponent<LampFault>();
                var so = new SerializedObject(fault);
                var lights = lamp.GetComponentsInChildren<Light>(true);
                var glows = new[] { beam, pool, nozzle }.Where(t => t != null).Select(t => t.GetComponent<Renderer>()).ToArray();
                SetArray(so.FindProperty("lights"), lights);
                SetArray(so.FindProperty("glows"), glows);
                so.ApplyModifiedPropertiesWithoutUndo();
                break;
        }
        if (extra.childCount == 0)
            Object.DestroyImmediate(extra.gameObject);
    }

    private static Transform Child(Transform root, string name) =>
        root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

    private static void Scale(Light l, float k) { if (l != null) l.intensity *= k; }

    private static void Stretch(Transform t, float k)
    {
        if (t == null) return;
        Vector3 s = t.localScale;
        t.localScale = new Vector3(s.x * k, s.y, s.z);
    }

    private static void Dim(Renderer r, float k)
    {
        if (r == null || r.sharedMaterial == null) return;
        Material src = r.sharedMaterial;
        string path = Folder + src.name + " dim.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(src);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.CopyPropertiesFromMaterial(src);
        Shader sh = src.shader;
        for (int i = 0; i < sh.GetPropertyCount(); i++)
            if (sh.GetPropertyType(i) == UnityEngine.Rendering.ShaderPropertyType.Color)
            {
                string n = sh.GetPropertyName(i);
                Color c = src.GetColor(n);
                mat.SetColor(n, new Color(c.r * k, c.g * k, c.b * k, c.a * k));
            }
        EditorUtility.SetDirty(mat);
        r.sharedMaterial = mat;
    }

    private static void SetArray<T>(SerializedProperty p, T[] items) where T : Object
    {
        p.arraySize = items.Length;
        for (int i = 0; i < items.Length; i++)
            p.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
    }

    private static GameObject Part(PrimitiveType type, string name, Transform parent, Vector3 local, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = local;
        go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    // ---------- wall: darker concrete, streaks and soot ----------

    private static string Grime()
    {
        GameObject old = GameObject.Find("Vent grime");
        if (old != null) Object.DestroyImmediate(old);
        var root = new GameObject("Vent grime").transform;

        // A darker, dirtier copy of the shared concrete, for this level's back plane only.
        Material shared = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Kitchen/Damp concrete.mat");
        string wallPath = Folder + "Vent wall grimy.mat";
        var wall = AssetDatabase.LoadAssetAtPath<Material>(wallPath);
        if (wall == null)
        {
            wall = new Material(shared);
            AssetDatabase.CreateAsset(wall, wallPath);
        }
        wall.CopyPropertiesFromMaterial(shared);
        wall.SetColor("_Color", new Color(0.11f, 0.116f, 0.118f));
        wall.SetColor("_Stain", new Color(0.03f, 0.034f, 0.037f));
        wall.SetFloat("_Wear", 0.95f);
        EditorUtility.SetDirty(wall);
        int swapped = 0;
        var faces = new List<Bounds>();
        foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (r.sharedMaterial != shared && r.sharedMaterial != wall) continue;
            if (r.bounds.center.z < 2.5f || r.bounds.size.y < 0.3f) continue;
            r.sharedMaterial = wall;
            swapped++;
            if (r.enabled && r.bounds.size.x > 1f && r.bounds.size.y > 2f) faces.Add(r.bounds);
        }

        // The level's haze card in front of the wall: half as thick here, so the wall reads dark.
        Material hazeShared = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Look/Haze card.mat");
        string hazePath = Folder + "Vent haze thin.mat";
        var thin = AssetDatabase.LoadAssetAtPath<Material>(hazePath);
        if (thin == null)
        {
            thin = new Material(hazeShared);
            AssetDatabase.CreateAsset(thin, hazePath);
        }
        thin.CopyPropertiesFromMaterial(hazeShared);
        Color tint = hazeShared.GetColor("_TintColor");
        thin.SetColor("_TintColor", new Color(tint.r, tint.g, tint.b, tint.a * 0.45f));
        EditorUtility.SetDirty(thin);
        foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (r.name.StartsWith("Look Haze Back") && (r.sharedMaterial == hazeShared || r.sharedMaterial == thin))
                r.sharedMaterial = thin;

        // Streaks: water and rust running down from the pipe run, soot above the steam outlets.
        Material streak = StreakMaterial();
        var rng = new System.Random(5);
        int n = 0;
        foreach (Bounds f in faces)
        {
            for (float x = f.min.x + 0.3f; x < f.max.x - 0.3f; x += 0.6f + (float)rng.NextDouble() * 1.4f)
            {
                if (rng.NextDouble() < 0.35) continue;
                float top = f.min.y + Mathf.Min(f.size.y - 0.3f, 2.4f + (float)rng.NextDouble() * 0.6f);
                float len = 0.8f + (float)rng.NextDouble() * 1.8f;
                float w = 0.15f + (float)rng.NextDouble() * 0.45f;
                var q = Part(PrimitiveType.Quad, "Streak", root, Vector3.zero, new Vector3(w, len, 1f), streak);
                q.transform.position = new Vector3(x, top - len * 0.5f, f.min.z - 0.012f - n % 5 * 0.002f);
                n++;
            }
        }
        foreach (SteamGlow lamp in Object.FindObjectsByType<SteamGlow>(FindObjectsSortMode.None))
        {
            Vector3 p = lamp.transform.position;
            float backZ = faces.Where(f => p.x > f.min.x && p.x < f.max.x).Select(f => f.min.z).DefaultIfEmpty(3f).Min();
            var soot = Part(PrimitiveType.Quad, "Soot", root, Vector3.zero, new Vector3(1.5f, 0.9f, 1f), streak);
            soot.transform.position = new Vector3(p.x - 0.35f, p.y - 0.4f, backZ - 0.015f);   // from the nozzle up to the ceiling
            soot.transform.rotation = Quaternion.Euler(0f, 0f, 180f);   // dark at the top, fading down
            n++;
        }
        return "wall pieces " + swapped + ", stains " + n;
    }

    private static Material StreakMaterial()
    {
        string path = Folder + "Wall streak.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Standard"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetTexture("_MainTex", StreakTexture());
        mat.SetColor("_Color", new Color(0.02f, 0.018f, 0.016f, 1f));
        mat.SetFloat("_Glossiness", 0.35f);
        mat.SetFloat("_Mode", 2f);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", 0);
        mat.EnableKeyword("_ALPHABLEND_ON");
        mat.renderQueue = 3000;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // Heavy at the top, thinning to drips at the bottom, ragged sides.
    private static Texture2D StreakTexture()
    {
        string path = Folder + "Wall streak.png";
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing != null) return existing;
        const int w = 64, h = 256;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var rng = new System.Random(3);
        var drip = new float[w];
        for (int x = 0; x < w; x++) drip[x] = 0.15f + (float)rng.NextDouble() * 0.85f;
        for (int x = 1; x < w - 1; x++) drip[x] = (drip[x - 1] + drip[x] + drip[x + 1]) / 3f;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = x / (w - 1f) * 2f - 1f, v = y / (h - 1f);   // v = 1 at the top
                float side = Mathf.Clamp01(1f - Mathf.Abs(u) * 1.15f);
                float run = Mathf.Clamp01((v - (1f - drip[x])) * 3f);
                float a = side * side * run * (0.55f + 0.45f * v);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.alphaIsTransparency = true;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
}
