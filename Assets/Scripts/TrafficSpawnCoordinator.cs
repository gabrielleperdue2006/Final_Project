using UnityEngine;

/// <summary>
/// Ensures only one traffic spawner (fast, slow, or average) runs a spawn
/// sequence at a time, and enforces a gap before the next type may spawn.
/// </summary>
[DisallowMultipleComponent]
public sealed class TrafficSpawnCoordinator : MonoBehaviour
{
    public static TrafficSpawnCoordinator Instance { get; private set; }

    [Tooltip(
        "Minimum seconds after one traffic spawn finishes before another " +
        "spawner type may start.")]
    [Min(0f)] public float minSecondsBetweenSpawns = 2.5f;

    private Object activeSpawner;
    private float nextAllowedSpawnTime;

    private void Awake()
    {
        Instance = this;
        nextAllowedSpawnTime = 0f;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public bool TryBeginSpawn(Object spawner)
    {
        if (activeSpawner != null || Time.time < nextAllowedSpawnTime)
        {
            return false;
        }

        activeSpawner = spawner;
        return true;
    }

    public void EndSpawn(Object spawner)
    {
        if (activeSpawner != spawner)
        {
            return;
        }

        activeSpawner = null;
        nextAllowedSpawnTime = Time.time + Mathf.Max(0f, minSecondsBetweenSpawns);
    }

    private void OnValidate()
    {
        minSecondsBetweenSpawns = Mathf.Max(0f, minSecondsBetweenSpawns);
    }
}
