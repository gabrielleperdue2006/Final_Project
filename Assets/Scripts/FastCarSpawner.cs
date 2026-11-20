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
    [Tooltip("Fixed base speed applied to every spawned fast car.")]
    public float carSpeed = 20f;
    [Tooltip("How quickly spawned fast cars speed up.")]
    [Min(0f)] public float acceleration = 10f;
    [Tooltip("How quickly spawned fast cars slow down.")]
    [Min(0f)] public float deceleration = 12f;
    [Tooltip(
        "How much fast cars ease off when the player accelerates " +
        "(0 = none, 1 = full invert).")]
    [Range(0f, 1f)] public float oppositeResponseStrength = 0.85f;
    [Tooltip("Minimum desired number of fast cars in the scene.")]
    [SerializeField, Min(0)] private int minimumCarsInScene = 1;
    [Tooltip("Maximum allowed number of fast cars in the scene.")]
    [SerializeField, Min(0)] private int maximumCarsInScene = 3;
    [Tooltip("Minimum horizontal distance between a new car and another fast car.")]
    [Min(0f)] public float minimumCarSpacing = 45f;
    [SerializeField, Min(0.1f)] private float minimumSpawnDelay = 2f;
    [SerializeField, Min(0.1f)] private float maximumSpawnDelay = 5f;
    [Header("Warning")]
    [Tooltip("Icon shown shortly before a fast car spawns.")]
    [SerializeField] private SpriteRenderer warningIcon;
    [Tooltip("How many seconds before the car spawns the warning icon appears.")]
    [Min(0f)] public float warningTime = 1f;
    [Tooltip("Seconds between each warning blink.")]
    [Min(0.02f)] public float warningBlinkInterval = 0.08f;

    public bool WarningActive { get; private set; }

    private IEnumerator Start()
    {
        SetWarningVisible(false);

        while (fastCarPrefab != null)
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

            if (currentCarCount >= targetCarCount ||
                !HasEnoughSpawnSpace() ||
                !TryBeginSharedSpawn())
            {
                continue;
            }

            if (warningTime > 0f)
            {
                WarningActive = true;
                yield return StartCoroutine(BlinkWarning());
                WarningActive = false;
            }

            SetWarningVisible(false);
            SpawnCar();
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

    private IEnumerator BlinkWarning()
    {
        float elapsedTime = 0f;
        bool isVisible = true;

        while (elapsedTime < warningTime)
        {
            SetWarningVisible(isVisible);

            float blinkDuration = Mathf.Min(
                Mathf.Max(0.02f, warningBlinkInterval),
                warningTime - elapsedTime);
            yield return new WaitForSeconds(blinkDuration);

            elapsedTime += blinkDuration;
            isVisible = !isVisible;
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

        GameObject spawnedCar = Instantiate(
            fastCarPrefab,
            spawnPosition,
            fastCarPrefab.transform.rotation);
        ApplyFixedSpeed(spawnedCar);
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
        loopingCar.oppositeResponseStrength = oppositeResponseStrength;
        loopingCar.SetAffectedByPlayerSpeed(true);
        loopingCar.SetOppositePlayerSpeedResponse(true);
        loopingCar.SetBaseSpeed(carSpeed);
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
        warningBlinkInterval = Mathf.Max(0.02f, warningBlinkInterval);
    }
}
