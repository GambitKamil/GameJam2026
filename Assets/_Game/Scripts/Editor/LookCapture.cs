using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Renders the gameplay camera of every route level at three points (left, middle, right)
// into .studioigor/captures/<label>/ — used to compare the look before and after changes.
public static class LookCapture
{
    private const int Width = 1280;
    private const int Height = 720;

    public static string CaptureAll(string label)
    {
        string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".studioigor", "captures", label));
        Directory.CreateDirectory(root);
        string report = "";
        foreach (EditorBuildSettingsScene entry in EditorBuildSettings.scenes)
        {
            if (!entry.enabled || entry.path.EndsWith("Main.unity"))
                continue;
            report += CaptureScene(entry.path, root) + "\n";
        }
        return report;
    }

    public static string CaptureScene(string scenePath, string root)
    {
        EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        SideViewCamera rig = Object.FindFirstObjectByType<SideViewCamera>();
        Camera cam = rig != null ? rig.GetComponent<Camera>() : Camera.main;
        if (cam == null)
            return scenePath + ": no camera";

        Vector3 start = cam.transform.position;
        float left = start.x;
        float right = start.x;
        if (rig != null)
        {
            var so = new SerializedObject(rig);
            Vector2 limits = so.FindProperty("frameLimits").vector2Value;
            if (so.FindProperty("keepFrameInside").boolValue && limits.y - limits.x > 1f)
            {
                float halfWidth = Mathf.Abs(start.z) * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * Width / Height;
                left = Mathf.Min(limits.x + halfWidth, start.x);
                right = Mathf.Max(limits.y - halfWidth, start.x);
            }
            else
            {
                left = start.x - 6f;
                right = start.x + 6f;
            }
        }

        string name = Path.GetFileNameWithoutExtension(scenePath);
        float[] xs = { left, (left + right) * 0.5f, right };
        var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        RenderTexture previousTarget = cam.targetTexture;
        for (int i = 0; i < xs.Length; i++)
        {
            cam.transform.position = new Vector3(xs[i], start.y, start.z);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(root, name + "_" + i + ".png"), tex.EncodeToPNG());
        }
        cam.targetTexture = previousTarget;
        RenderTexture.active = null;
        cam.transform.position = start;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        return name + ": x " + left.ToString("0.0") + " .. " + right.ToString("0.0");
    }
}
