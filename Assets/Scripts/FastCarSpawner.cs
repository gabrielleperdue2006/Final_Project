using System.Collections;
using UnityEngine;

/// <summary>
/// Keeps a configurable number of fast cars in the scene while preserving
/// a minimum distance between each spawn.
/// </summary>
public sealed class FastCarSpawner : MonoBehaviour
{
    [SerializeField] private GameObject fastCarPrefab;
    [SerializeField] private float startingX = -12f;
    [Tooltip("Y position used for every spawned fast car.")]
    public float spawnY = -1.5f;
    [Tooltip("Minimum desired number of fast cars in the scene.")]
    [SerializeField, Min(0)] private int minimumCarsInScene = 1;
    [Tooltip("Maximum allowed number of fast cars in the scene.")]
    [SerializeField, Min(0)] private int maximumCarsInScene = 3;
    [Tooltip("Minimum horizontal distance between a new car and another fast car.")]
    [SerializeField, Min(0f)] private float minimumCarSpacing = 8f;
    [SerializeField, Min(0.1f)] private float minimumSpawnDelay = 2f;
    [SerializeField, Min(0.1f)] private float maximumSpawnDelay = 5f;

    private IEnumerator Start()
    {
        while (fastCarPrefab != null)
        {
            float delay = Random.Range(minimumSpawnDelay, maximumSpawnDelay);
            yield return new WaitForSeconds(delay);

            int currentCarCount = CountCarsInLane();
            int targetCarCount = Random.Range(
                minimumCarsInScene,
                maximumCarsInScene + 1);

            if (currentCarCount < targetCarCount && HasEnoughSpawnSpace())
            {
                SpawnCar();
            }
        }
    }

    private int CountCarsInLane()
    {
        LoopingCar[] cars = FindObjectsByType<LoopingCar>(FindObjectsSortMode.None);
        int count = 0;

        for (int i = 0; i < cars.Length; i++)
        {
            if (Mathf.Approximately(cars[i].transform.position.y, spawnY))
            {
                count++;
            }
        }

        return count;
    }

    private bool HasEnoughSpawnSpace()
    {
        LoopingCar[] cars = FindObjectsByType<LoopingCar>(FindObjectsSortMode.None);

        for (int i = 0; i < cars.Length; i++)
        {
            Transform car = cars[i].transform;

            if (Mathf.Approximately(car.position.y, spawnY) &&
                Mathf.Abs(car.position.x - startingX) < minimumCarSpacing)
            {
                return false;
            }
        }

        return true;
    }

    private void SpawnCar()
    {
        Vector3 prefabPosition = fastCarPrefab.transform.position;
        Vector3 spawnPosition =
            new Vector3(startingX, spawnY, prefabPosition.z);

        Instantiate(fastCarPrefab, spawnPosition, fastCarPrefab.transform.rotation);
    }

    private void OnValidate()
    {
        maximumCarsInScene = Mathf.Max(maximumCarsInScene, minimumCarsInScene);
        maximumSpawnDelay = Mathf.Max(maximumSpawnDelay, minimumSpawnDelay);
    }
}
