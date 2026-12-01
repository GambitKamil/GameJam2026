using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

// Short taps of the iPhone's Taptic Engine for important moments (never a continuous buzz).
// iOS: UIImpactFeedbackGenerator through Plugins/iOS/GameHaptics.mm. Elsewhere it does nothing.
// The player can switch it off in the pause menu's settings (saved in PlayerPrefs).
public static class Haptics
{
    public enum Strength { Light = 0, Medium = 1, Heavy = 2, Soft = 3, Rigid = 4 }

    private const string PrefKey = "HapticsEnabled";
    private static bool failed;

    public static bool Enabled
    {
        get => PlayerPrefs.GetInt(PrefKey, 1) == 1;
        set
        {
            PlayerPrefs.SetInt(PrefKey, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    public static void Play(Strength strength)
    {
        if (failed || !Enabled)
            return;
#if UNITY_IOS && !UNITY_EDITOR
        try
        {
            GameHaptics_Impact((int)strength);
        }
        catch (System.Exception)
        {
            // An older device or a missing plugin: the game carries on without haptics.
            failed = true;
        }
#endif
    }

#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void GameHaptics_Impact(int style);
#endif
}
