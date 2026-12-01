using UnityEngine;

// Live tuning of body weight, movement and camera follow (F2). Editor and development builds only.
public sealed class FeelTuningPanel : MonoBehaviour
{
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private bool visible = true;
    private SideViewPlayer player;
    private PrisonerWeight weight;
    private SideViewCamera follow;
    private Rect window = new Rect(12, 12, 330, 0);

    private void Start()
    {
        player = FindFirstObjectByType<SideViewPlayer>();
        weight = FindFirstObjectByType<PrisonerWeight>();
        follow = FindFirstObjectByType<SideViewCamera>();
    }

    private void Update()
    {
        if (GameInput.GetKeyDown(KeyCode.F2))
            visible = !visible;
    }

    private void OnGUI()
    {
        if (visible)
            window = GUILayout.Window(4242, window, Draw, "Feel (F2)");
    }

    private void Draw(int id)
    {
        if (player != null)
        {
            GUILayout.Label("Movement");
            player.Acceleration = Slider("Acceleration", player.Acceleration, 2f, 40f);
            player.Braking = Slider("Braking", player.Braking, 2f, 40f);
        }
        if (weight != null)
        {
            GUILayout.Label("Body");
            weight.leanPerAcceleration = Slider("Lean / accel", weight.leanPerAcceleration, 0f, 4f);
            weight.leanPerSpeed = Slider("Lean / speed", weight.leanPerSpeed, 0f, 4f);
            weight.maxLean = Slider("Max lean", weight.maxLean, 0f, 30f);
            weight.dipPerFallSpeed = Slider("Land dip", weight.dipPerFallSpeed, 0f, 0.06f);
            weight.maxStep = Slider("Foot step", weight.maxStep, 0.05f, 0.5f);
            GUILayout.Label("Last landing: " + weight.LastLandingSpeed.ToString("0.0") + " m/s");
        }
        if (follow != null)
        {
            GUILayout.Label("Camera");
            follow.SmoothTime = Slider("Follow lag", follow.SmoothTime, 0.02f, 1f);
            follow.LookAhead = Slider("Look ahead", follow.LookAhead, 0f, 3f);
            follow.LookAheadEase = Slider("Lead ease", follow.LookAheadEase, 0.05f, 1.5f);
            follow.LandingKick = Slider("Land kick", follow.LandingKick, 0f, 0.04f);
            follow.Drift = Slider("Handheld", follow.Drift, 0f, 0.08f);
        }
        GUI.DragWindow();
    }

    private static float Slider(string label, float value, float min, float max)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(label, GUILayout.Width(95));
        value = GUILayout.HorizontalSlider(value, min, max, GUILayout.Width(150));
        GUILayout.Label(value.ToString("0.00"), GUILayout.Width(45));
        GUILayout.EndHorizontal();
        return value;
    }
#endif
}
