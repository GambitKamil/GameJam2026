using UnityEngine;

// Marks a checkpoint as reached when the hero walks past its X (in the travel direction).
public sealed class CityCheckpointGate : MonoBehaviour
{
    [SerializeField] private int checkpoint = 2;
    [SerializeField] private Transform hero;
    [SerializeField] private float x;

    public void Configure(int index, Transform heroTransform, float gateX)
    {
        checkpoint = index;
        hero = heroTransform;
        x = gateX;
    }

    private void Update()
    {
        if (hero == null || CityCheckpoints.Reached >= checkpoint) { enabled = CityCheckpoints.Reached < checkpoint; return; }
        if (hero.position.x >= x) CityCheckpoints.Reach(checkpoint);
    }
}
