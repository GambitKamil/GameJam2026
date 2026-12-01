using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Puts the redesigned Prisoner 048 skin on the existing prisoner skeleton in the open scene.
// The new FBX was skinned to the same Prisoner_Rig (same bone names and rest pose), so its mesh is
// rebound bone-by-name onto the scene's skeleton: Animator, avatar, clips, IK and hand sockets stay.
public static class PrisonerSkinSwap
{
    private const string Folder = "Assets/_Game/Art/Characters/Prisoner048/";
    private const string ModelPath = Folder + "Prisoner048.fbx";
    private const string SkinName = "Prisoner048 Skin";

    [MenuItem("Tools/Look/Prisoner 048: Swap Skin In Open Scene")]
    private static void Menu() => Debug.Log(Apply());

    public static string Apply()
    {
        ConfigureImport();
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        SkinnedMeshRenderer source = model != null ? model.GetComponentInChildren<SkinnedMeshRenderer>() : null;
        if (source == null)
            return "Prisoner048: no skinned mesh in " + ModelPath;

        int swapped = 0;
        foreach (PrisonerAnimatorBridge bridge in Object.FindObjectsByType<PrisonerAnimatorBridge>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Transform root = bridge.transform;
            var byName = new Dictionary<string, Transform>();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (!byName.ContainsKey(t.name))
                    byName.Add(t.name, t);

            var bones = new Transform[source.bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                if (!byName.TryGetValue(source.bones[i].name, out bones[i]))
                    return "Prisoner048: bone " + source.bones[i].name + " is missing under " + root.name;
            }

            Transform old = root.Find(SkinName);
            if (old != null)
                Object.DestroyImmediate(old.gameObject);
            foreach (SkinnedMeshRenderer smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Undo.RecordObject(smr, "Hide old prisoner skin");
                smr.enabled = false;
            }

            var go = new GameObject(SkinName);
            Undo.RegisterCreatedObjectUndo(go, "Prisoner048 skin");
            go.transform.SetParent(root, false);
            go.layer = root.gameObject.layer;
            var skin = go.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = source.sharedMesh;
            skin.bones = bones;
            skin.rootBone = byName.TryGetValue(source.rootBone != null ? source.rootBone.name : "Hips", out Transform rb) ? rb : bones[0];
            skin.localBounds = source.localBounds;
            skin.sharedMaterials = Materials(source.sharedMaterials);
            skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            swapped++;
        }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        return "Prisoner048: skin swapped on " + swapped + " prisoner(s)";
    }

    private static void ConfigureImport()
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
        if (importer == null || (importer.animationType == ModelImporterAnimationType.Generic && !importer.importAnimation && importer.materialImportMode == ModelImporterMaterialImportMode.ImportStandard))
            return;
        // Generic keeps the skinning; no avatar or clips are needed, the scene skeleton has them.
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
        importer.importAnimation = false;
        importer.importBlendShapes = false;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;   // keeps slot names (Robe, Skin, Dark) for mapping
        importer.SaveAndReimport();
    }

    // Matte, flat colours from the art bible; the robe keeps a faint glow so it reads in the dark.
    private static Material[] Materials(Material[] slots)
    {
        var result = new Material[slots.Length];
        for (int i = 0; i < slots.Length; i++)
        {
            string name = slots[i] != null ? slots[i].name : "";
            if (name.Contains("Robe")) result[i] = Ensure("M_P048_Robe", Hex("#e0642a"), 0.14f, new Color(0.16f, 0.085f, 0.045f));
            else if (name.Contains("Skin")) result[i] = Ensure("M_P048_Skin", Hex("#8a7a70"), 0.2f, Color.black);
            else result[i] = Ensure("M_P048_Dark", Hex("#1b1f22"), 0.18f, Color.black);
        }
        return result;
    }

    private static Material Ensure(string name, Color color, float smoothness, Color emission)
    {
        string path = Folder + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null)
            return mat;   // tuned as an asset after creation
        mat = new Material(Shader.Find("Standard"));
        mat.SetColor("_Color", color);
        mat.SetFloat("_Glossiness", smoothness);
        if (emission.maxColorComponent > 0f)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    private static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;
}
