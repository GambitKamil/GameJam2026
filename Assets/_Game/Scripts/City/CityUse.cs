using UnityEngine;

// "Use" for several tappable things side by side (a panel of switches): a tap uses the one under the finger,
// E on a keyboard uses the one nearest the hero.
public static class CityUse
{
    public static bool Pressed(Transform target, Transform[] group, Vector3 hero, float reach)
    {
        if (target == null || !GameInput.GetKeyDown(KeyCode.E) || !SideViewPlayer.CanReadInput) return false;
        if (Time.frameCount - TouchControls.LastUseFrame <= 3 && TouchControls.LastUseTarget != null)
            return TouchControls.LastUseTarget == target;
        Transform nearest = null;
        float best = reach;
        foreach (Transform t in group)
        {
            if (t == null) continue;
            float d = Mathf.Abs(t.position.x - hero.x) + Mathf.Abs(t.position.y - hero.y) * 0.3f;
            if (d < best) { best = d; nearest = t; }
        }
        return nearest == target;
    }
}
