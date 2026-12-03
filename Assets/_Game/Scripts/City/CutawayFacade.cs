using UnityEngine;

// INSIDE-style cut-away: the street face of a building is there from outside and lifts away (fades out of
// the frame) while the hero is inside, showing the rooms in section.
public sealed class CutawayFacade : MonoBehaviour
{
    [SerializeField] private Transform hero;
    [SerializeField] private Renderer[] facade = new Renderer[0];
    [SerializeField] private Vector2 insideX;
    [SerializeField] private float belowY = 15.5f;

    public void Configure(Transform h, Renderer[] faces, Vector2 span, float roofY)
    {
        hero = h; facade = faces; insideX = span; belowY = roofY;
    }

    private void Update()
    {
        if (hero == null) return;
        Vector3 p = hero.position;
        bool inside = p.x > insideX.x - 1.2f && p.x < insideX.y && p.y - 0.9f < belowY;
        foreach (Renderer r in facade)
            if (r != null && r.enabled == inside) r.enabled = !inside;
    }
}
