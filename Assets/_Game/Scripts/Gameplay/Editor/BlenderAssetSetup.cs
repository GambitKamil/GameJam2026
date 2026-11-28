using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// DRAFT: import settings for the Blender guard and props, plus the guard Animator Controller.
// Idempotent; run after re-exporting from Blender (scripts/export_blender_integration.py).
public static class BlenderAssetSetup
{
    const string GuardRoot = "Assets/_Game/Art/Characters/Guard";
    public const string GuardModel = GuardRoot + "/Guard.fbx";
    const string GuardMaterial = GuardRoot + "/M_Guard.mat";
    const string GuardControllerDir = "Assets/_Game/Animations/Guard";
    public const string GuardController = GuardControllerDir + "/Guard.controller";
    const string PropsRoot = "Assets/_Game/Art/Props";

    static readonly string[] GuardLoops = { "Idle", "Walk" };
    static readonly string[] GuardStates = { "Idle", "Walk", "Turn_L", "Turn_R", "Turn_Feint_L", "Turn_Feint_R",
        "Look_Back_L", "Look_Back_R" };

    [MenuItem("Tools/Prisoner/Setup Guard And Props")]
    public static void Setup()
    {
        SetupGuard();
        SetupProps();
        AssetDatabase.SaveAssets();
        Debug.Log("Blender setup: guard and props are configured.");
    }

    static void SetupGuard()
    {
        if (!File.Exists(GuardModel))
        {
            Debug.LogError($"Blender setup: {GuardModel} is missing.");
            return;
        }

        string albedo = GuardRoot + "/Textures/T_Guard_Albedo.png";
        var texture = (TextureImporter)AssetImporter.GetAtPath(albedo);
        if (texture != null)
        {
            texture.sRGBTexture = true;
            texture.maxTextureSize = 2048;
            texture.SaveAndReimport();
        }

        var material = AssetDatabase.LoadAssetAtPath<Material>(GuardMaterial);
        if (material == null)
        {
            material = new Material(Shader.Find("Standard")) { name = "M_Guard" };
            AssetDatabase.CreateAsset(material, GuardMaterial);
        }
        material.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(albedo));
        material.color = Color.white;
        material.SetFloat("_Glossiness", 0.2f);
        EditorUtility.SetDirty(material);

        var model = (ModelImporter)AssetImporter.GetAtPath(GuardModel);
        Common(model);
        model.animationType = ModelImporterAnimationType.Human;
        model.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        model.importAnimation = false;
        model.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        model.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Guard_Uniform"), material);
        model.SaveAndReimport();

        foreach (string file in Directory.GetFiles(GuardRoot + "/Animations", "Guard@*.fbx"))
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(file.Replace('\\', '/'));
            Common(importer);
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            string clipName = Path.GetFileNameWithoutExtension(file).Substring("Guard@".Length);
            var clips = importer.defaultClipAnimations;
            foreach (var clip in clips)
            {
                clip.name = clipName;
                bool loop = GuardLoops.Contains(clipName);
                clip.loopTime = loop;
                clip.loopPose = loop;
                clip.lockRootRotation = true;
                clip.lockRootHeightY = true;
                clip.keepOriginalPositionY = true;
                // Walk stays in place: the patrol script moves the guard.
                clip.lockRootPositionXZ = clipName != "Walk";
            }
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }

        BuildGuardController();
    }

    static void BuildGuardController()
    {
        if (!AssetDatabase.IsValidFolder(GuardControllerDir))
            AssetDatabase.CreateFolder("Assets/_Game/Animations", "Guard");
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(GuardController)
            ?? AnimatorController.CreateAnimatorControllerAtPath(GuardController);
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        foreach (var child in machine.states)
            machine.RemoveState(child.state);
        // No transitions: GuardAnimatorBridge cross-fades by state name.
        for (int i = 0; i < GuardStates.Length; i++)
        {
            string name = GuardStates[i];
            AnimatorState state = machine.AddState(name, new Vector3(300f, i * 60f));
            state.motion = AssetDatabase.LoadAllAssetsAtPath($"{GuardRoot}/Animations/Guard@{name}.fbx")
                .OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (state.motion == null)
                Debug.LogWarning($"Blender setup: guard clip '{name}' not found.");
            if (name == "Idle")
                machine.defaultState = state;
        }
        EditorUtility.SetDirty(controller);
    }

    static void SetupProps()
    {
        foreach (string dir in Directory.GetDirectories(PropsRoot))
        {
            string name = Path.GetFileName(dir);
            string path = $"{PropsRoot}/{name}/{name}.fbx";
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null)
                continue;
            Common(importer);
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.addCollider = false;
            // Keep the Blender root as a child: some roots are animated (cart, keyring fall body),
            // and the scene places the prefab root.
            importer.preserveHierarchy = true;
            var takes = importer.importedTakeInfos;
            bool animated = takes.Length > 0 && takes[0].name != "Static";
            importer.importAnimation = animated;
            importer.animationType = animated ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            if (animated)
            {
                var clips = importer.defaultClipAnimations;
                foreach (var clip in clips)
                {
                    clip.name = clip.takeName;
                    clip.loopTime = false;
                }
                importer.clipAnimations = clips;
            }
            importer.SaveAndReimport();
        }
    }

    static void Common(ModelImporter importer)
    {
        importer.globalScale = 1f;
        importer.useFileScale = true;
        importer.importBlendShapes = false;
        importer.importCameras = false;
        importer.importLights = false;
        importer.importVisibility = false;
        importer.meshCompression = ModelImporterMeshCompression.Off;
    }
}
