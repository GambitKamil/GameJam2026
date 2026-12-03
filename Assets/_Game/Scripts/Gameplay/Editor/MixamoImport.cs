using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Import settings for the Mixamo motion-capture clips under Art/Characters/Prisoner/Mixamo: humanoid,
// in place (horizontal root motion is not baked into the pose, so the body stays over the capsule), the
// vertical rise kept in the pose (the bridge holds the feet on the capsule for jump states). Each file is
// cut into the phases the hero's animator plays (frame numbers at 30 fps, found by sampling foot and hip
// heights on the hero's own skeleton).
public sealed class MixamoImport : AssetPostprocessor
{
    private const string Folder = "Assets/_Game/Art/Characters/Prisoner/Mixamo/";

    // file → (clip name, first frame, last frame, loop); -1 = the whole take
    private static readonly Dictionary<string, (string name, float first, float last, bool loop)[]> Cuts =
        new Dictionary<string, (string, float, float, bool)[]>
        {
            { "Running", new[] { ("Mx_Running", -1f, -1f, true) } },
            { "FastRun", new[] { ("Mx_FastRun", -1f, -1f, true) } },
            { "Run", new[] { ("Mx_PoliceRun", -1f, -1f, true) } },   // the city police's run (CityPoliceRun)
            { "FallingIdle", new[] { ("Mx_FallingIdle", -1f, -1f, true) } },
            { "RunToStop", new[] { ("Mx_RunToStop", -1f, -1f, false) } },
            // Standing jump: crouch 0-12, push 12-18, air 18-38 (peak 28), contact ~40, absorb to 50, up by 62.
            { "StandingJump", new[] { ("Mx_Jump_Takeoff", 4f, 18f, false), ("Mx_Jump_Air", 16f, 37f, false), ("Mx_Jump_Land", 38f, 62f, false) } },
            // Running jump: stride into take-off ~22, rising to the peak at the end (32).
            { "StandingJumpRunning", new[] { ("Mx_RunJump_Air", 20f, 32f, false) } },
            // Its landing: falling from the peak 0-10, contact ~11, absorb to 18, running on to 40.
            { "StandingJumpRunningLanding", new[] { ("Mx_RunJump_Fall", 0f, 10f, false), ("Mx_RunJump_Land", 10f, 40f, false) } },
            // A drop from height: contact at 2, deep squat to 30, back up by 46.
            { "HardLanding", new[] { ("Mx_HardLand", 1f, 46f, false) } },
            { "Jumping", new[] { ("Mx_DropDown", -1f, -1f, false) } },
            // The ledge climb (whole takes; CityClimb picks the phases): leap and catch, pull up with the feet
            // braced on the wall, stand up from the crouch on top.
            { "JumpToHang", new[] { ("Mx_JumpToHang", -1f, -1f, false) } },
            { "BracedHangToCrouch", new[] { ("Mx_HangToCrouch", -1f, -1f, false) } },
            { "CrouchToStanding", new[] { ("Mx_CrouchToStand", -1f, -1f, false) } },
        };

    // Takes whose whole travel stays in the pose (the script places the body at the clip's origin), so the
    // climb really moves up the wall and over the edge.
    private static readonly HashSet<string> BakeAll = new HashSet<string> { "JumpToHang", "BracedHangToCrouch", "CrouchToStanding" };

    private void OnPreprocessModel()
    {
        if (!assetPath.StartsWith(Folder)) return;
        var importer = (ModelImporter)assetImporter;
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation = true;
        importer.materialImportMode = ModelImporterMaterialImportMode.None;
        importer.importBlendShapes = false;
        importer.animationCompression = ModelImporterAnimationCompression.Optimal;
    }

    private void OnPreprocessAnimation()
    {
        if (!assetPath.StartsWith(Folder)) return;
        var importer = (ModelImporter)assetImporter;
        string file = System.IO.Path.GetFileNameWithoutExtension(assetPath).Replace("Mixamo@", "");
        if (!Cuts.TryGetValue(file, out var cuts)) return;
        ModelImporterClipAnimation source = importer.defaultClipAnimations.Length > 0 ? importer.defaultClipAnimations[0] : null;
        if (source == null) return;
        bool bakeAll = BakeAll.Contains(file);
        var list = new List<ModelImporterClipAnimation>();
        foreach (var cut in cuts)
        {
            list.Add(new ModelImporterClipAnimation
            {
                takeName = source.takeName,
                name = cut.name,
                firstFrame = cut.first < 0f ? source.firstFrame : cut.first,
                lastFrame = cut.last < 0f ? source.lastFrame : cut.last,
                loopTime = cut.loop,
                loopPose = false,
                lockRootRotation = true,
                keepOriginalOrientation = false,   // face along the body (several takes are turned 30-60°)
                lockRootHeightY = true,
                keepOriginalPositionY = true,
                lockRootPositionXZ = bakeAll,
                keepOriginalPositionXZ = bakeAll,
            });
        }
        importer.clipAnimations = list.ToArray();
    }
}
