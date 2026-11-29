using System.Collections;
using UnityEngine;

// Two checkpoints in the sewer. The first is saved when the prisoner surfaces after the fall,
// the second when the puzzle is solved. Passing out (no air, or the water reaching the ceiling)
// fades to black and puts everything back as it was at the last one: his position, the water level,
// his air, the valve, the drain, the floating debris, the lights and the alarm.
public sealed class SewerCheckpointController : MonoBehaviour
{
    [SerializeField] private SwimmingController swimmer;
    [SerializeField] private OxygenController oxygen;
    [SerializeField] private WaterController water;
    [SerializeField] private WaterInletValve valve;
    [SerializeField] private DrainControlLever drain;
    [SerializeField] private FloodSequenceController flood;
    [SerializeField] private LadderClimbController ladder;
    [SerializeField] private FloatingObjectController[] floats;
    [SerializeField] private Transform afterFall;
    [SerializeField] private Transform afterPuzzle;
    [SerializeField, Min(0.05f)] private float fadeOutSeconds = 0.9f;
    [SerializeField, Min(0.05f)] private float fadeInSeconds = 0.8f;

    public int Current { get; private set; }
    public bool Restoring => restoring != null;

    private Coroutine restoring;

    private void OnEnable() => swimmer.Entered += OnEntered;
    private void OnDisable() => swimmer.Entered -= OnEntered;

    private void OnEntered(float strength)
    {
        if (Current == 0) Current = 1;
    }

    public void SaveAfterPuzzle()
    {
        if (Current < 2) Current = 2;
    }

    // Out of air: GAME OVER and the level restarts from its beginning (the start of each level is the only save).
    public void PassOut()
    {
        swimmer.Locked = true;
        GameOverScreen.Show();
    }

    private IEnumerator PassOutAndRestore()
    {
        swimmer.Locked = true;
        var hud = SewerPrompt.Hud;
        if (hud != null) yield return hud.FadeTo(1f, fadeOutSeconds);
        if (hud != null) hud.ShowCentre("You blacked out");
        Restore(Mathf.Max(1, Current));
        yield return new WaitForSeconds(0.9f);
        if (hud != null) { hud.ShowCentre(string.Empty); yield return hud.FadeTo(0f, fadeInSeconds); }
        restoring = null;
    }

    public void Restore(int index)
    {
        Current = index;
        ladder.ResetHatch();
        water.RiseSpeed = 0f;
        water.SetLevel(water.BaseLevel);
        water.TargetLevel = water.BaseLevel;
        bool solved = index >= 2;
        valve.SetOpen(solved, true);
        drain.SetClosed(solved, true);
        foreach (FloatingObjectController f in floats) if (f != null) f.ResetPose();
        if (solved) flood.Begin(); else flood.ResetIdle();
        oxygen.Refill();
        swimmer.PlaceAt((solved ? afterPuzzle : afterFall).position);
    }
}
