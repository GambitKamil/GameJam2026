using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// DRAFT: plays one Generic clip exported from Blender on a prop model (gate lift, lever pull, cart lid...).
// Scene hooks find a prop by its key and call Play; nothing plays on its own.
[RequireComponent(typeof(Animator))]
public sealed class PropClip : MonoBehaviour
{
    [SerializeField] private string key;
    [SerializeField] private AnimationClip clip;
    [Tooltip("Normalized time shown before the first Play.")]
    [SerializeField, Range(0f, 1f)] private float restPose;

    private PlayableGraph graph;
    private AnimationClipPlayable playable;

    public string Key => key;
    public AnimationClip Clip => clip;

    public static PropClip Find(string key)
    {
        foreach (PropClip prop in FindObjectsByType<PropClip>(FindObjectsSortMode.None))
            if (prop.key == key)
                return prop;
        return null;
    }

    private void Start() => Pose(restPose);

    // Plays the clip from normalized time `from`, squeezed into `seconds` (natural rate when <= 0).
    public void Play(float seconds = -1f, float from = 0f)
    {
        if (!Build())
            return;
        float start = from * clip.length;
        playable.SetTime(start);
        playable.SetTime(start);
        playable.SetSpeed(seconds > 0f ? (clip.length - start) / seconds : 1f);
        graph.Play();
    }

    // Holds the clip at a normalized time.
    public void Pose(float normalized)
    {
        if (!Build())
            return;
        playable.SetSpeed(0f);
        playable.SetTime(normalized * clip.length);
        playable.SetTime(normalized * clip.length);
        graph.Play();
        graph.Evaluate(0f);
    }

    private bool Build()
    {
        if (clip == null)
            return false;
        if (graph.IsValid())
            return true;
        playable = AnimationPlayableUtilities.PlayClip(GetComponent<Animator>(), clip, out graph);
        return true;
    }

    private void OnDestroy()
    {
        if (graph.IsValid())
            graph.Destroy();
    }
}
