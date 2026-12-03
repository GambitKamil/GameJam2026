using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Puts the Mixamo motion capture into the hero's animator: the run loop, the standing and running jumps,
// the long fall and the landings. Only the locomotion states change motion; states that borrowed the old
// clips for other moves (Swim uses Run_Loop, Tread uses Jump_Air) keep the old ones. A copy of the
// animator from before is kept as Prisoner_PreMocap.controller to go back.
// Menu: Game Jam > Hero > Use motion-capture run and jumps.
public static class PrisonerMocapSetup
{
    private const string ControllerPath = "Assets/_Game/Animations/Prisoner/Prisoner.controller";
    private const string BackupPath = "Assets/_Game/Animations/Prisoner/Prisoner_PreMocap.controller";
    private const string Folder = "Assets/_Game/Art/Characters/Prisoner/Mixamo/";

    [MenuItem("Game Jam/Hero/Use motion-capture run and jumps")]
    public static void Apply() => Debug.Log(Run());

    public static string Run()
    {
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(BackupPath) == null)
            AssetDatabase.CopyAsset(ControllerPath, BackupPath);
        var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        AnimatorStateMachine sm = c.layers[0].stateMachine;

        AnimatorState State(string name) => sm.states.FirstOrDefault(s => s.state.name == name).state;
        AnimatorState Ensure(string name, Vector3 at)
        {
            var s = State(name);
            if (s == null) s = sm.AddState(name, at);
            return s;
        }
        AnimationClip Clip(string file, string name) =>
            AssetDatabase.LoadAllAssetsAtPath(Folder + "Mixamo@" + file + ".fbx").OfType<AnimationClip>().First(x => x.name == name);

        var idle = State("Idle");
        var walk = State("Walk");
        var runLoop = State("Run_Loop");
        var jumpAir = State("Jump_Air");
        var runJumpAir = State("Run_Jump_Air");
        var jumpLand = State("Jump_Land");

        runLoop.motion = Clip("Running", "Mx_Running");
        jumpAir.motion = Clip("StandingJump", "Mx_Jump_Air");
        runJumpAir.motion = Clip("StandingJumpRunning", "Mx_RunJump_Air");
        jumpLand.motion = Clip("StandingJump", "Mx_Jump_Land");

        var runJumpFall = Ensure("Run_Jump_Fall", new Vector3(900, 250, 0));
        runJumpFall.motion = Clip("StandingJumpRunningLanding", "Mx_RunJump_Fall");
        var runJumpLand = Ensure("Run_Jump_Land", new Vector3(1100, 250, 0));
        runJumpLand.motion = Clip("StandingJumpRunningLanding", "Mx_RunJump_Land");
        var fallAir = Ensure("Fall_Air", new Vector3(900, 400, 0));
        fallAir.motion = Clip("FallingIdle", "Mx_FallingIdle");
        var hardLand = Ensure("Hard_Land", new Vector3(1100, 400, 0));
        hardLand.motion = Clip("HardLanding", "Mx_HardLand");

        // Running jump: up, then the fall half of the landing clip, then the landing that runs on.
        Retarget(runJumpAir, jumpLand, runJumpLand);
        Clear(runJumpAir, runJumpFall); Clear(runJumpFall, null); Clear(runJumpLand, null); Clear(fallAir, null); Clear(hardLand, null);
        Exit(runJumpAir, runJumpFall, 1f, 0.08f);
        Cond(runJumpFall, runJumpLand, 0.04f, ("Grounded", AnimatorConditionMode.If, 0f));
        Exit(runJumpFall, fallAir, 1f, 0.25f);
        // Standing jump that lasts longer than its clip: into the fall loop.
        Clear(jumpAir, fallAir);
        Exit(jumpAir, fallAir, 1f, 0.25f);
        // The air clips stretched to the hero's real airtime (~0.9 s), so an ordinary jump lands from them.
        jumpAir.speed = 0.75f;
        jumpLand.speed = 1.3f;   // the take's squat is deep and slow; the hero lands lighter
        runJumpFall.speed = 0.7f;
        // Only a long drop (LongFall, set by the bridge from the height fallen) ends in the deep landing;
        // a fall that started from a jump that ran long lands like a jump.
        if (!c.parameters.Any(p => p.name == "LongFall")) c.AddParameter("LongFall", AnimatorControllerParameterType.Bool);
        Cond(fallAir, hardLand, 0.04f, ("Grounded", AnimatorConditionMode.If, 0f), ("LongFall", AnimatorConditionMode.If, 0f));
        Cond(fallAir, runJumpLand, 0.05f, ("Grounded", AnimatorConditionMode.If, 0f), ("Run", AnimatorConditionMode.If, 0f));
        Cond(fallAir, jumpLand, 0.05f, ("Grounded", AnimatorConditionMode.If, 0f));
        // The air states land deep too after a long drop: that exit goes first on each.
        foreach (var air in new[] { jumpAir, runJumpAir, runJumpFall })
        {
            foreach (var t in air.transitions.ToArray())
                if (t.destinationState == hardLand) air.RemoveTransition(t);
            Cond(air, hardLand, 0.04f, ("Grounded", AnimatorConditionMode.If, 0f), ("LongFall", AnimatorConditionMode.If, 0f));
            air.transitions = air.transitions.OrderBy(t => t.destinationState == hardLand ? 0 : 1).ToArray();
        }
        Exit(hardLand, idle, 0.85f, 0.2f);
        // Landings roll straight into the run (or walk) instead of stopping first.
        Clear(jumpLand, runLoop); Clear(jumpLand, walk);
        Exit(jumpLand, runLoop, 0.42f, 0.15f, ("Run", AnimatorConditionMode.If, 0f));
        Exit(jumpLand, walk, 0.5f, 0.2f, ("Speed", AnimatorConditionMode.Greater, 0.3f));
        Exit(runJumpLand, runLoop, 0.45f, 0.18f, ("Run", AnimatorConditionMode.If, 0f));
        Exit(runJumpLand, walk, 0.45f, 0.2f, ("Speed", AnimatorConditionMode.Greater, 0.3f));
        Exit(runJumpLand, idle, 0.55f, 0.25f);
        // Prefer the conditional exits: order them first on Jump_Land.
        Reorder(jumpLand);

        // Ducking at a run (a low beam in the chase) goes straight down into the crouch, not through a walk.
        var sneak = State("SneakWalk");
        Clear(runLoop, sneak);
        Cond(runLoop, sneak, 0.1f, ("Crouch", AnimatorConditionMode.If, 0f));
        runLoop.transitions = runLoop.transitions.OrderBy(t => t.destinationState == sneak ? 0 : 1).ToArray();
        foreach (var t in walk.transitions) if (t.destinationState == sneak) { t.duration = 0.12f; t.hasFixedDuration = true; }

        // The ledge climb, played by CityClimb a phase at a time (scrubbed at ActionMul 0, placed at the wall).
        int row = 0;
        foreach (var (state, file, clip) in new[] { ("Ledge_Catch", "JumpToHang", "Mx_JumpToHang"),
                     ("Ledge_Pull", "BracedHangToCrouch", "Mx_HangToCrouch"), ("Ledge_Stand", "CrouchToStanding", "Mx_CrouchToStand") })
        {
            var st = Ensure(state, new Vector3(1300, 250 + 120 * row++, 0));
            st.motion = Clip(file, clip);
            st.speedParameterActive = true;
            st.speedParameter = "ActionMul";
            st.writeDefaultValues = true;
            st.iKOnFeet = false;
        }

        EditorUtility.SetDirty(c);
        AssetDatabase.SaveAssets();
        return "Hero animator: motion-capture run, jumps, fall and landings in place (backup: Prisoner_PreMocap.controller).";
    }

    private static void Retarget(AnimatorState from, AnimatorState oldTo, AnimatorState newTo)
    {
        foreach (var t in from.transitions)
            if (t.destinationState == oldTo) t.destinationState = newTo;
    }

    // Removes transitions from `from` to `to` (all of them when to is null).
    private static void Clear(AnimatorState from, AnimatorState to)
    {
        foreach (var t in from.transitions.ToArray())
            if (to == null || t.destinationState == to) from.RemoveTransition(t);
    }

    private static void Exit(AnimatorState from, AnimatorState to, float exitTime, float duration,
        params (string p, AnimatorConditionMode m, float v)[] conditions)
    {
        var t = from.AddTransition(to);
        t.hasExitTime = true;
        t.exitTime = exitTime;
        t.hasFixedDuration = true;
        t.duration = duration;
        foreach (var c in conditions) t.AddCondition(c.m, c.v, c.p);
    }

    private static void Cond(AnimatorState from, AnimatorState to, float duration, params (string p, AnimatorConditionMode m, float v)[] conditions)
    {
        var t = from.AddTransition(to);
        t.hasExitTime = false;
        t.hasFixedDuration = true;
        t.duration = duration;
        foreach (var c in conditions) t.AddCondition(c.m, c.v, c.p);
    }

    private static void Reorder(AnimatorState s)
    {
        s.transitions = s.transitions.OrderBy(t => t.conditions.Length == 0 ? 1 : 0).ToArray();
    }
}
