using UnityEngine;

// Falling off a roof or the bridge: below killY inside the X span, the fall ends the attempt (GAME OVER,
// Retry to the checkpoint). The camera stops following down so the drop reads as a fall into the dark.
public sealed class CityFallZone : MonoBehaviour
{
    [SerializeField] private SideViewPlayer hero;
    [SerializeField] private Vector2 spanX = new Vector2(128f, 205f);
    [SerializeField] private float killY = 8f;
    [Tooltip("Airborne without falling this long (wedged somewhere) also ends the attempt.")]
    [SerializeField, Min(0.5f)] private float stuckSeconds = 2.5f;

    private float stuckFor;
    private Rigidbody body;

    public void Configure(SideViewPlayer player, Vector2 span, float y)
    {
        hero = player; spanX = span; killY = y;
    }

    private void Update()
    {
        if (hero == null || CityCheckpoints.Failing) return;
        Vector3 p = hero.transform.position;
        if (p.x <= spanX.x || p.x >= spanX.y) { stuckFor = 0f; return; }
        if (p.y < killY)
        {
            Haptics.Play(Haptics.Strength.Heavy);
            CityCheckpoints.Fail();
            return;
        }
        // Not standing on anything and not falling either: caught between walls. Send him back.
        if (body == null) body = hero.GetComponent<Rigidbody>();
        bool hanging = hero.enabled && !hero.IsGrounded && body != null && !body.isKinematic && Mathf.Abs(body.linearVelocity.y) < 0.3f;
        stuckFor = hanging ? stuckFor + Time.deltaTime : 0f;
        if (stuckFor > stuckSeconds) CityCheckpoints.Fail();
    }
}
