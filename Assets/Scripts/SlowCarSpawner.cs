using System.Collections;
using UnityEngine;

/// <summary>
/// Spawns either one slow car or an occasional back-to-back pair.
/// </summary>
public sealed class SlowCarSpawner : MonoBehaviour
{
    [SerializeField] private GameObject slowCarPrefab;
    [SerializeField] private float startingX = 12f;
    [Tooltip("Y position used for every spawned slow car.")]
    public float spawnY = -4f;
    [SerializeField, Min(0.1f)] private float minimumSpawnDelay = 2f;
    [SerializeField, Min(0.1f)] private float maximumSpawnDelay = 5f;
    [SerializeField, Range(0f, 1f)] private float twoCarChance = 0.35f;
    [SerializeField, Min(0.1f)] private float backToBackDelay = 1.75f;

    private IEnumerator Start()
    {
        while (slowCarPrefab != null)
        {
            float delay = Random.Range(minimumSpawnDelay, maximumSpawnDelay);
            yield return new WaitForSeconds(delay);

            SpawnCar();

            if (Random.value < twoCarChance)
            {
                yield return new WaitForSeconds(backToBackDelay);
                SpawnCar();
            }
        }
    }

    private void SpawnCar()
    {
        Vector3 prefabPosition = slowCarPrefab.transform.position;
        Vector3 spawnPosition =
            new Vector3(startingX, spawnY, prefabPosition.z);

        Instantiate(slowCarPrefab, spawnPosition, slowCarPrefab.transform.rotation);
    }
}
