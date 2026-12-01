using UnityEngine;

// Key presses that also work on a Russian layout, where KeyCode can miss letter keys on macOS.
// On a Russian layout E types U+0443, Q types U+0439, F types U+0430.
public static class SewerKeys
{
    public static bool Pressed(KeyCode key)
    {
        if (GameInput.GetKeyDown(key)) return true;
        string typed = Input.inputString;
        if (string.IsNullOrEmpty(typed)) return false;
        switch (key)
        {
            case KeyCode.E: return typed.IndexOf('\u0443') >= 0 || typed.IndexOf('\u0423') >= 0;
            case KeyCode.Q: return typed.IndexOf('\u0439') >= 0 || typed.IndexOf('\u0419') >= 0;
            case KeyCode.F: return typed.IndexOf('\u0430') >= 0 || typed.IndexOf('\u0410') >= 0;
            default: return false;
        }
    }

    // Shared flag: the prisoner is below the laundry floor (used to fade the laundry mix).
    public static bool HeroInSewer { get; set; }
}
