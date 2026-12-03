using UnityEngine;

// The city's sound clips: Resources/CitySfx (generated recordings-in-place from CitySoundBake, replaceable
// by real recordings with the same names), with the prison set as a fallback.
public static class CitySfx
{
    public const string Folder = "CitySfx/";

    public static AudioClip Load(string name)
    {
        AudioClip clip = Resources.Load<AudioClip>(Folder + name);
        return clip;
    }

    public static AudioClip[] LoadAll(string prefix)
    {
        var all = Resources.LoadAll<AudioClip>(Folder.TrimEnd('/'));
        var list = new System.Collections.Generic.List<AudioClip>();
        foreach (AudioClip c in all)
            if (c.name.StartsWith(prefix)) list.Add(c);
        return list.ToArray();
    }
}
