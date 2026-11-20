using System.Collections;
using UnityEngine;

/// <summary>
/// Keeps a configurable number of slow cars in the scene while preserving
/// enough space between each spawn for the player to change lanes.
/// </summary>
public sealed class SlowCarSpawner : MonoBehaviour
{
    [SerializeField] private GameObject slowCarPrefab;
    [SerializeField] private float startingX = 12f;
    [Tooltip("Y position used for every spawned slow car.")]
    public float spawnY = -4f;
    [Tooltip("Fixed base speed applied to every spawned slow car.")]
    public float carSpeed = -2.5f;
    [Tooltip("How quickly spawned slow cars speed up.")]
    [Min(0f)] public float acceleration = 4f;
    [Tooltip("How quickly spawned slow cars slow down.")]
    [Min(0f)] public float deceleration = 6f;
    [Tooltip("Unity layer assigned to cars from this spawner.")]
    public string trafficLayerName = "SlowCars";
    [Tooltip("Controls whether this spawner is currently allowed to spawn cars.")]
    public bool canSpawn = true;
    [Tooltip("Minimum desired number of slow cars in the scene.")]
    [SerializeField, Min(0)] private int minimumCarsInScene = 1;
    [Tooltip("Maximum allowed number of slow cars in the scene.")]
    [SerializeField, Min(0)] private int maximumCarsInScene = 3;
    [Tooltip("Minimum horizontal distance between a new car and another slow car.")]
    [Min(0f)] public float minimumCarSpacing = 45f;
    [SerializeField, Min(0.1f)] private float minimumSpawnDelay = 2f;
    [SerializeField, Min(0.1f)] private float maximumSpawnDelay = 5f;
    [Header("Warning")]
    [Tooltip("Icon shown before a slow car enters the screen.")]
    [SerializeField] private SpriteRenderer warningIcon;
    [Tooltip("How many seconds before the slow car spawns the warning appears.")]
    [Min(0f)] public float warningTime = 1f;

    public bool WarningActive { get; private set; }

    private static SlowCarSpawner activeSpawner;

    private IEnumerator Start()
    {
        SetWarningVisible(false);

        while (slowCarPrefab != null)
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
                activeSpawner != null ||
                currentCarCount >= targetCarCount ||
                !HasEnoughSpawnSpace() ||
                !TryBeginSharedSpawn())
            {
                continue;
            }

            // Only one SlowCarSpawner may own the warning/spawn sequence.
            activeSpawner = this;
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

            if (activeSpawner == this)
            {
                activeSpawner = null;
            }

            SetWarningVisible(false);
            WarningActive = false;
            EndSharedSpawn();
        }
    }

    public void SetCanSpawn(bool isAllowed)
    {
        canSpawn = isAllowed;

        if (!canSpawn && activeSpawner == this)
        {
            activeSpawner = null;
            EndSharedSpawn();
            if (WarningActive)
            {
                SetWarningVisible(false);
                WarningActive = false;
            }
        }
    }

    private void OnDisable()
    {
        StopAllCoroutines();

        if (activeSpawner == this)
        {
            activeSpawner = null;
            EndSharedSpawn();
        }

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
        Vector3 prefabPosition = slowCarPrefab.transform.position;
        Vector3 spawnPosition =
            new Vector3(startingX, spawnY, prefabPosition.z);

        GameObject spawnedCar = Instantiate(
            slowCarPrefab,
            spawnPosition,
            slowCarPrefab.transform.rotation);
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
