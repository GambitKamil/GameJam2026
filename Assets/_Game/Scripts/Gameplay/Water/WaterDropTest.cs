using UnityEngine;

// TEST ONLY (WaterTest sandbox): drops a crate into the water every few seconds, Space drops one now.
public sealed class WaterDropTest : MonoBehaviour
{
    [SerializeField] private float interval = 3f;
    private float next;

    private void Update()
    {
        if (Time.time >= next || GameInput.GetKeyDown(KeyCode.Space))
        {
            next = Time.time + interval;
            var crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crate.name = "Test crate";
            crate.transform.position = transform.position + new Vector3(Random.Range(-2.5f, 2.5f), 0f, 0f);
            crate.transform.localScale = Vector3.one * 0.5f;
            crate.AddComponent<Rigidbody>().linearDamping = 0.1f;
            Destroy(crate, 4f);
        }
    }
}
