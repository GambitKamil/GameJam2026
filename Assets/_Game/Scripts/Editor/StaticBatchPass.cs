using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Marks the open scene's still geometry for static batching (fewer draw calls), never anything a
// script could move: every object a component references, everything with a script, rigidbody or
// animator, and all their children stay dynamic.
public static class StaticBatchPass
{
    [MenuItem("Tools/Look/Static Batch Still Geometry")]
    private static void Menu() => Debug.Log(Apply());

    public static string Apply()
    {
        var moving = new HashSet<Transform>();
        foreach (MonoBehaviour behaviour in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (behaviour == null)
                continue;
            moving.Add(behaviour.transform);
            SerializedProperty it = new SerializedObject(behaviour).GetIterator();
            while (it.Next(true))
            {
                if (it.propertyType != SerializedPropertyType.ObjectReference || it.objectReferenceValue == null)
                    continue;
                Object target = it.objectReferenceValue;
                Transform t = target as Transform;
                if (t == null && target is GameObject go) t = go.transform;
                if (t == null && target is Component c) t = c.transform;
                if (t != null)
                    moving.Add(t);
            }
        }
        foreach (Rigidbody c in Object.FindObjectsByType<Rigidbody>(FindObjectsInactive.Include, FindObjectsSortMode.None)) moving.Add(c.transform);
        foreach (Animator c in Object.FindObjectsByType<Animator>(FindObjectsInactive.Include, FindObjectsSortMode.None)) moving.Add(c.transform);
        foreach (Animation c in Object.FindObjectsByType<Animation>(FindObjectsInactive.Include, FindObjectsSortMode.None)) moving.Add(c.transform);

        int marked = 0, kept = 0;
        foreach (MeshRenderer renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            bool still = true;
            for (Transform t = renderer.transform; t != null; t = t.parent)
                if (moving.Contains(t)) { still = false; break; }
            if (!still) { kept++; continue; }
            GameObject go = renderer.gameObject;
            StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(go);
            if ((flags & StaticEditorFlags.BatchingStatic) == 0)
            {
                GameObjectUtility.SetStaticEditorFlags(go, flags | StaticEditorFlags.BatchingStatic);
                marked++;
            }
        }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        return "static batching: marked " + marked + ", kept dynamic " + kept;
    }
}
