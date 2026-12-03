using UnityEngine;

// Under a low pipe or a sagging beam he ducks by himself (the crouch is forced while he is under it), so
// the obstacle reads as "get down" without a button and never stops a run dead. At a run he slides under.
// The obstacle is solid to a jump: leaping at it he hits it and drops, and he can't jump up through it from
// underneath (his capsule stays full height while crouched, so this is done here rather than by a collider).
public sealed class LowClearance : MonoBehaviour
{
    [SerializeField] private SideViewPlayer hero;
    [SerializeField] private Vector2 spanX;
    [SerializeField] private float floorY;
    [Tooltip("Height of the obstacle's underside above the floor (0 = not solid to a jump).")]
    [SerializeField] private float ceiling;

    private const float Pivot = 0.9f;
    private const float Reach = 0.45f;   // his half-width as he meets it
    private bool inside;
    private Rigidbody body;

    public void Configure(SideViewPlayer player, Vector2 span, float floor, float underside = 0f)
    {
        hero = player; spanX = span; floorY = floor; ceiling = underside;
    }

    private void Update()
    {
        if (hero == null) return;
        if (body == null) body = hero.GetComponent<Rigidbody>();
        Vector3 h = hero.transform.position;
        bool level = Mathf.Abs(h.y - Pivot - floorY) < 0.6f;
        bool now = h.x > spanX.x - Reach && h.x < spanX.y + Reach && level;
        if (now != inside)
        {
            inside = now;
            hero.ForceCrouch = now;
            // At a run (the chase) he slides under instead of slowing to a crouch walk.
            if (now && hero.SlideAllowed && body != null && Mathf.Abs(body.linearVelocity.x) > hero.WalkSpeed * 1.1f)
                hero.StartSlide();
        }
        if (ceiling > 0f && body != null && !body.isKinematic)
            Solid(h);
    }

    private void Solid(Vector3 h)
    {
        float feet = h.y - Pivot;
        // Only while he is off the ground and high enough for his head to reach the underside.
        if (hero.IsGrounded || feet < floorY + 0.08f || feet > floorY + ceiling + 0.3f) return;
        Vector3 v = body.linearVelocity;
        if (h.x > spanX.x - Reach && h.x < spanX.y + Reach)
        {
            // Jumped from under it (or came down onto it from the side): the head stops at the underside.
            if (v.y > 0f) v.y = 0f;
            float edgeL = spanX.x - Reach, edgeR = spanX.y + Reach;
            // Met in the air from the side: bounced back off it.
            if (h.x - edgeL < 0.25f && v.x > 0f) { v.x = -0.6f; Bonk(new Vector3(edgeL - 0.01f, h.y, h.z)); }
            else if (edgeR - h.x < 0.25f && v.x < 0f) { v.x = 0.6f; Bonk(new Vector3(edgeR + 0.01f, h.y, h.z)); }
            body.linearVelocity = v;
        }
    }

    private void Bonk(Vector3 p)
    {
        body.position = p;
        hero.transform.position = p;
        Haptics.Play(Haptics.Strength.Light);
    }
}
