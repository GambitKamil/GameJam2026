using UnityEngine;

// Background life: a silhouette (or a column of them) walks along X and loops out of sight.
// Children bob and sway out of step, so a column does not move like one block. Purely visual.
public sealed class BackgroundWalker : MonoBehaviour
{
    [SerializeField] private float speed = 0.9f;
    [SerializeField] private float fromX = -10f;
    [SerializeField] private float toX = 60f;
    [SerializeField, Range(0f, 0.15f)] private float bob = 0.04f;
    [SerializeField] private float stepRate = 1.7f;

    private Transform[] figures;
    private float[] baseY;
    private float[] phase;

    private void Awake()
    {
        figures = new Transform[transform.childCount];
        baseY = new float[figures.Length];
        phase = new float[figures.Length];
        for (int i = 0; i < figures.Length; i++)
        {
            figures[i] = transform.GetChild(i);
            baseY[i] = figures[i].localPosition.y;
            phase[i] = Random.value * 6.28f;
        }
    }

    private void Update()
    {
        Vector3 p = transform.position;
        p.x += speed * Time.deltaTime;
        float span = toX - fromX;
        if (speed > 0f && p.x > toX) p.x -= span;
        if (speed < 0f && p.x < fromX) p.x += span;
        transform.position = p;

        float t = Time.time * stepRate * Mathf.PI * 2f;
        for (int i = 0; i < figures.Length; i++)
        {
            Vector3 lp = figures[i].localPosition;
            lp.y = baseY[i] + Mathf.Abs(Mathf.Sin(t * 0.5f + phase[i])) * bob;
            figures[i].localPosition = lp;
            figures[i].localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.5f + phase[i]) * 2f);
        }
    }
}
