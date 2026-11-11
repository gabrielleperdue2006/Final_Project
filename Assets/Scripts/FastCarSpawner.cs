using System.Collections;
using UnityEngine;

/// <summary>
/// Spawns either one fast car or an occasional back-to-back pair.
/// </summary>
public sealed class FastCarSpawner : MonoBehaviour
{
    [SerializeField] private GameObject fastCarPrefab;
    [SerializeField] private float startingX = -12f;
    [Tooltip("Y position used for every spawned fast car.")]
    public float spawnY = -1.5f;
    [SerializeField, Min(0.1f)] private float minimumSpawnDelay = 2f;
    [SerializeField, Min(0.1f)] private float maximumSpawnDelay = 5f;
    [SerializeField, Range(0f, 1f)] private float twoCarChance = 0.35f;
    [SerializeField, Min(0.1f)] private float backToBackDelay = 0.65f;

    private IEnumerator Start()
    {
        while (fastCarPrefab != null)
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
        Vector3 prefabPosition = fastCarPrefab.transform.position;
        Vector3 spawnPosition =
            new Vector3(startingX, spawnY, prefabPosition.z);

        Instantiate(fastCarPrefab, spawnPosition, fastCarPrefab.transform.rotation);
    }
}
