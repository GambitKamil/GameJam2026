#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

// Editor only: play the phone version on the computer (touch buttons, phone camera framing, smaller hero,
// calmer gait) without building for iOS. Menu: Game Jam > Phone Preview. The mouse acts as the finger.
public static class PhonePreview
{
    private const string Key = "GameJam.PhonePreview";
    private const string MenuPath = "Game Jam/Phone Preview (touch controls in Play mode)";

    [MenuItem(MenuPath)]
    private static void Toggle()
    {
        bool on = !EditorPrefs.GetBool(Key, false);
        EditorPrefs.SetBool(Key, on);
        Menu.SetChecked(MenuPath, on);
        Debug.Log(on ? "Phone Preview on: the next Play runs the phone version." : "Phone Preview off: computer version.");
    }

    [MenuItem(MenuPath, true)]
    private static bool ToggleValidate()
    {
        Menu.SetChecked(MenuPath, EditorPrefs.GetBool(Key, false));
        return true;
    }

    // Before the first scene wakes up, so the camera already pulls back on its first frame.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Apply() => TouchControls.ForceOnDesktop = EditorPrefs.GetBool(Key, false);
}
#endif
