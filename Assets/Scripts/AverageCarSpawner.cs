using System.Collections;
using UnityEngine;

/// <summary>
/// Keeps a configurable number of average-speed cars in the scene while
/// preserving enough space between each spawn.
/// </summary>
public sealed class AverageCarSpawner : MonoBehaviour
{
    [SerializeField] private GameObject averageCarPrefab;
    [SerializeField] private float startingX = 12f;
    [Tooltip("Y position used for every spawned average car.")]
    public float spawnY = -3.5f;
    [Tooltip("Fixed horizontal speed applied to every spawned average car.")]
    public float carSpeed = -1.5f;
    [Tooltip("How quickly spawned average cars speed up.")]
    [Min(0f)] public float acceleration = 8f;
    [Tooltip("How quickly spawned average cars slow down.")]
    [Min(0f)] public float deceleration = 10f;
    [Tooltip("Unity layer assigned to cars from this spawner.")]
    public string trafficLayerName = "AverageCars";
    [Tooltip("Controls whether this spawner is currently allowed to spawn cars.")]
    public bool canSpawn = true;
    [Tooltip("Minimum desired number of average cars in the scene.")]
    [SerializeField, Min(0)] private int minimumCarsInScene = 1;
    [Tooltip("Maximum allowed number of average cars in the scene.")]
    [SerializeField, Min(0)] private int maximumCarsInScene = 3;
    [Tooltip("Minimum horizontal distance between a new car and another average car.")]
    [Min(0f)] public float minimumCarSpacing = 45f;
    [SerializeField, Min(0.1f)] private float minimumSpawnDelay = 2f;
    [SerializeField, Min(0.1f)] private float maximumSpawnDelay = 5f;
    [Header("Warning")]
    [Tooltip("Icon shown before an average car enters the screen.")]
    [SerializeField] private SpriteRenderer warningIcon;
    [Tooltip("How many seconds before the average car spawns the warning appears.")]
    [Min(0f)] public float warningTime = 1f;

    public bool WarningActive { get; private set; }

    private IEnumerator Start()
    {
        SetWarningVisible(false);

        while (averageCarPrefab != null)
        {
            float delay = Mathf.Max(
                Random.Range(minimumSpawnDelay, maximumSpawnDelay),
                warningTime);
            float timeBeforeWarning = delay - warningTime;

            if (timeBeforeWarning > 0f)
            {
                yield return new WaitForSeconds(timeBeforeWarning);
            }

            int currentCarCount = CountCarsInLane();
            int targetCarCount = Random.Range(
                minimumCarsInScene,
                maximumCarsInScene + 1);

            if (!canSpawn ||
                currentCarCount >= targetCarCount ||
                !HasEnoughSpawnSpace() ||
                !TryBeginSharedSpawn())
            {
                continue;
            }

            WarningActive = true;
            SetWarningVisible(true);

            if (warningTime > 0f)
            {
                yield return new WaitForSeconds(warningTime);
            }

            if (canSpawn)
            {
                GameObject spawnedCar = SpawnCar();
                yield return WaitUntilCarEntersView(spawnedCar);
            }

            SetWarningVisible(false);
            WarningActive = false;
            EndSharedSpawn();
        }
    }

    public void SetCanSpawn(bool isAllowed)
    {
        canSpawn = isAllowed;

        if (!canSpawn && WarningActive)
        {
            SetWarningVisible(false);
            WarningActive = false;
            EndSharedSpawn();
        }
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        EndSharedSpawn();
        WarningActive = false;
        SetWarningVisible(false);
    }

    private bool TryBeginSharedSpawn()
    {
        TrafficSpawnCoordinator coordinator = TrafficSpawnCoordinator.Instance;
        return coordinator == null || coordinator.TryBeginSpawn(this);
    }

    private void EndSharedSpawn()
    {
        TrafficSpawnCoordinator.Instance?.EndSpawn(this);
    }

    private void SetWarningVisible(bool isVisible)
    {
        if (warningIcon != null)
        {
            warningIcon.enabled = isVisible;
        }
    }

    private IEnumerator WaitUntilCarEntersView(GameObject spawnedCar)
    {
        Camera targetCamera = Camera.main;
        Renderer carRenderer =
            spawnedCar != null ? spawnedCar.GetComponentInChildren<Renderer>() : null;

        while (spawnedCar != null && targetCamera != null && carRenderer != null)
        {
            float distanceFromCamera = Mathf.Abs(
                spawnedCar.transform.position.z - targetCamera.transform.position.z);
            float screenRight = targetCamera.ViewportToWorldPoint(
                new Vector3(1f, 0.5f, distanceFromCamera)).x;

            if (carRenderer.bounds.min.x <= screenRight)
            {
                yield break;
            }

            yield return null;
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

    private GameObject SpawnCar()
    {
        Vector3 prefabPosition = averageCarPrefab.transform.position;
        Vector3 spawnPosition =
            new Vector3(startingX, spawnY, prefabPosition.z);

        GameObject spawnedCar = Instantiate(
            averageCarPrefab,
            spawnPosition,
            averageCarPrefab.transform.rotation);
        ApplyFixedSpeed(spawnedCar);
        ApplyTrafficLayer(spawnedCar);
        return spawnedCar;
    }

    private void ApplyFixedSpeed(GameObject spawnedCar)
    {
        if (spawnedCar == null)
        {
            return;
        }

        LoopingCar loopingCar = spawnedCar.GetComponent<LoopingCar>();

        if (loopingCar == null)
        {
            return;
        }

        // Keep the base speed fixed; only scale it with the player.
        loopingCar.acceleration = acceleration;
        loopingCar.deceleration = deceleration;
        loopingCar.SetAffectedByPlayerSpeed(true);
        loopingCar.SetOppositePlayerSpeedResponse(false);
        loopingCar.SetBaseSpeed(carSpeed);
    }

    private void ApplyTrafficLayer(GameObject spawnedCar)
    {
        if (spawnedCar == null || string.IsNullOrWhiteSpace(trafficLayerName))
        {
            return;
        }

        int trafficLayer = LayerMask.NameToLayer(trafficLayerName);

        if (trafficLayer >= 0)
        {
            spawnedCar.layer = trafficLayer;
        }
    }

    public void SetTargetCarCount(int carCount)
    {
        int safeCarCount = Mathf.Max(0, carCount);
        minimumCarsInScene = safeCarCount;
        maximumCarsInScene = safeCarCount;
    }

    private void OnValidate()
    {
        maximumCarsInScene = Mathf.Max(maximumCarsInScene, minimumCarsInScene);
        maximumSpawnDelay = Mathf.Max(maximumSpawnDelay, minimumSpawnDelay);
        warningTime = Mathf.Max(0f, warningTime);
    }
}
