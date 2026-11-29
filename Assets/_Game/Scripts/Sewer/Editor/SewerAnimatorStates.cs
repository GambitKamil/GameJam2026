using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Adds the sewer's scripted states to Kamil's Prisoner controller, using his Blender clips.
// They have no transitions: PrisonerAnimatorBridge.BeginOverride cross-fades into them and the sewer
// scripts end them. Idempotent; Kamil's own Setup leaves extra states alone.
//   Swim        <- Run_Loop   (body tilted flat: arms and legs stroke)
//   Tread       <- Jump_Air   (upright at the surface, treading water)
//   PullRod     <- PullRod    (heaving the rusted valve wheel)
//   LadderClimb <- ClimbUp    (rungs and the pull out of the hatch, scrubbed by the ladder script)
//   CatchBreath <- CrouchIdle (bent over, gasping, after the climb out)
//   Fear        <- Fear       (the grate gives way)
//   JumpStart   <- Jump_Start (take-off of the hop onto the low crate)
//   ClimbOnto   <- ClimbUp    (hands on the edge, mantle onto a crate / out of the water)
public static class SewerAnimatorStates
{
    private const string ControllerPath = "Assets/_Game/Animations/Prisoner/Prisoner.controller";
    private const string AnimationDir = "Assets/_Game/Art/Characters/Prisoner/Animations";
    private const string ModelPath = "Assets/_Game/Art/Characters/Prisoner/Prisoner_Final.fbx";

    private static readonly (string state, string clip)[] States =
    {
        ("Swim", "Run_Loop"), ("Tread", "Jump_Air"), ("PullRod", "PullRod"),
        ("LadderClimb", "ClimbUp"), ("CatchBreath", "CrouchIdle"), ("Fear", "Fear"),
        ("JumpStart", "Jump_Start"), ("ClimbOnto", "ClimbUp"),
        // Kamil's newer Blender clips (gameplay/prisoner-water), under their own names.
        ("Water_ClimbOut", "Water_ClimbOut"), ("JumpOutOfBasket", "JumpOutOfBasket"), ("PushCrate", "PushCrate"),
        ("ColdShiver_Loop", "ColdShiver_Loop"), ("ColdReaction", "ColdReaction"), ("PullLever_TwoHands", "PullLever_TwoHands"),
    };

    [MenuItem("Game Jam/Sewer animator states")]
    public static void EnsureFromMenu() => Debug.Log(Ensure());

    public static string Ensure()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null) return "No Prisoner controller - skipped.";
        if (!controller.parameters.Any(p => p.name == "ActionMul")) return "Prisoner controller has no ActionMul - skipped.";
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        int added = 0;
        for (int i = 0; i < States.Length; i++)
        {
            var (name, clipName) = States[i];
            var clip = FindClip(ModelPath, clipName) ?? FindClip($"{AnimationDir}/Prisoner@{clipName}.fbx", clipName);
            if (clip == null)
            {
                Debug.LogWarning($"Sewer animator states: clip {clipName} not found.");
                continue;
            }
            var existing = machine.states.FirstOrDefault(s => s.state.name == name).state;
            if (existing != null)
            {
                if (existing.motion != clip) { existing.motion = clip; added++; }
                continue;
            }
            AnimatorState state = machine.AddState(name, new Vector3(1100f, i * 70f));
            state.motion = clip;
            state.speedParameterActive = true;
            state.speedParameter = "ActionMul";
            state.writeDefaultValues = true;
            // Kamil authored the climb-out with Foot IK on so the feet stay planted on the deck.
            state.iKOnFeet = name == "Water_ClimbOut";
            added++;
        }
        if (added > 0)
        {
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
        }
        return $"Sewer animator states: {added} added or updated.";
    }

    private static AnimationClip FindClip(string path, string name) =>
        AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
            .FirstOrDefault(c => c.name == name && !c.name.StartsWith("__preview__"));
}
