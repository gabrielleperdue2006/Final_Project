using System.Collections;
using UnityEngine;

/// <summary>
/// Cycles through the five sky color GameObjects at a configurable interval.
/// </summary>
[DisallowMultipleComponent]
public sealed class SkyColorCycle : MonoBehaviour
{
    [System.Serializable]
    public struct TrafficAmount
    {
        [Min(0)] public int slowCars;
        [Min(0)] public int averageCars;
        [Min(0)] public int fastCars;

        public TrafficAmount(int slowCarCount, int averageCarCount, int fastCarCount)
        {
            slowCars = slowCarCount;
            averageCars = averageCarCount;
            fastCars = fastCarCount;
        }
    }

    [SerializeField] private GameObject daytime;
    [SerializeField] private GameObject evening;
    [SerializeField] private GameObject sunset;
    [SerializeField] private GameObject nighttime;
    [SerializeField] private GameObject nighttime2;

    [Tooltip("Seconds each sky color remains active.")]
    [Min(0.1f)] public float switchInterval = 20f;

    [Header("Traffic Per Sky Color")]
    [Tooltip("Cars maintained on-screen during the daytime sky.")]
    public TrafficAmount daytimeTraffic = new TrafficAmount(1, 1, 1);

    [Tooltip("Cars maintained on-screen during the evening sky.")]
    public TrafficAmount eveningTraffic = new TrafficAmount(2, 2, 2);

    [Tooltip("Cars maintained on-screen during the sunset sky.")]
    public TrafficAmount sunsetTraffic = new TrafficAmount(3, 3, 3);

    [Tooltip("Cars maintained on-screen during the nighttime sky.")]
    public TrafficAmount nighttimeTraffic = new TrafficAmount(4, 4, 4);

    [Tooltip("Cars maintained on-screen during the final nighttime sky.")]
    public TrafficAmount nighttime2Traffic = new TrafficAmount(6, 6, 6);

    [SerializeField] private SlowCarSpawner slowCarSpawner;
    [SerializeField] private AverageCarSpawner averageCarSpawner;
    [SerializeField] private FastCarSpawner fastCarSpawner;

    [Tooltip("Minimum gap between cars. Higher values give more room to change lanes.")]
    [Min(0f)] public float startingCarSpacing = 45f;

    [Tooltip("How much minimum car spacing drops each sky change.")]
    [Min(0f)] public float carSpacingStep = 0f;

    private GameObject[] skyColors;
    private int currentSkyIndex;
    private float currentCarSpacing;

    private IEnumerator Start()
    {
        skyColors = new[]
        {
            daytime,
            evening,
            sunset,
            nighttime,
            nighttime2
        };

        if (slowCarSpawner == null)
        {
            slowCarSpawner = FindFirstObjectByType<SlowCarSpawner>();
        }

        if (averageCarSpawner == null)
        {
            averageCarSpawner = FindFirstObjectByType<AverageCarSpawner>();
        }

        if (fastCarSpawner == null)
        {
            fastCarSpawner = FindFirstObjectByType<FastCarSpawner>();
        }

        currentCarSpacing = startingCarSpacing;
        ShowSky(currentSkyIndex);

        while (true)
        {
            yield return new WaitForSeconds(switchInterval);
            currentSkyIndex = (currentSkyIndex + 1) % skyColors.Length;
            currentCarSpacing = Mathf.Max(0f, currentCarSpacing - carSpacingStep);
            ShowSky(currentSkyIndex);
        }
    }

    private void ShowSky(int activeIndex)
    {
        for (int i = 0; i < skyColors.Length; i++)
        {
            if (skyColors[i] != null)
            {
                skyColors[i].SetActive(i == activeIndex);
            }
        }

        ApplyCarSpacing(currentCarSpacing);

        if (activeIndex >= 0 && activeIndex < skyColors.Length)
        {
            TrafficAmount traffic = GetTrafficAmount(activeIndex);

            if (slowCarSpawner != null)
            {
                slowCarSpawner.SetTargetCarCount(traffic.slowCars);
            }

            if (averageCarSpawner != null)
            {
                averageCarSpawner.SetTargetCarCount(traffic.averageCars);
            }

            if (fastCarSpawner != null)
            {
                fastCarSpawner.SetTargetCarCount(traffic.fastCars);
            }
        }
    }

    private void ApplyCarSpacing(float spacing)
    {
        if (slowCarSpawner != null)
        {
            slowCarSpawner.minimumCarSpacing = spacing;
        }

        if (averageCarSpawner != null)
        {
            averageCarSpawner.minimumCarSpacing = spacing;
        }

        if (fastCarSpawner != null)
        {
            fastCarSpawner.minimumCarSpacing = spacing;
        }
    }

    private TrafficAmount GetTrafficAmount(int skyIndex)
    {
        switch (skyIndex)
        {
            case 0:
                return daytimeTraffic;
            case 1:
                return eveningTraffic;
            case 2:
                return sunsetTraffic;
            case 3:
                return nighttimeTraffic;
            default:
                return nighttime2Traffic;
        }
    }

    private void OnValidate()
    {
        switchInterval = Mathf.Max(0.1f, switchInterval);
        daytimeTraffic = ClampTraffic(daytimeTraffic);
        eveningTraffic = ClampTraffic(eveningTraffic);
        sunsetTraffic = ClampTraffic(sunsetTraffic);
        nighttimeTraffic = ClampTraffic(nighttimeTraffic);
        nighttime2Traffic = ClampTraffic(nighttime2Traffic);
        startingCarSpacing = Mathf.Max(0f, startingCarSpacing);
        carSpacingStep = Mathf.Max(0f, carSpacingStep);
    }

    private static TrafficAmount ClampTraffic(TrafficAmount traffic)
    {
        traffic.slowCars = Mathf.Max(0, traffic.slowCars);
        traffic.averageCars = Mathf.Max(0, traffic.averageCars);
        traffic.fastCars = Mathf.Max(0, traffic.fastCars);
        return traffic;
    }
}
