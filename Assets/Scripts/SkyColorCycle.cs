using System.Collections;
using UnityEngine;

/// <summary>
/// Cycles through the five sky color GameObjects at a configurable interval.
/// </summary>
[DisallowMultipleComponent]
public sealed class SkyColorCycle : MonoBehaviour
{
    [SerializeField] private GameObject daytime;
    [SerializeField] private GameObject evening;
    [SerializeField] private GameObject sunset;
    [SerializeField] private GameObject nighttime;
    [SerializeField] private GameObject nighttime2;

    [Tooltip("Seconds each sky color remains active.")]
    [Min(0.1f)] public float switchInterval = 30f;

    private GameObject[] skyColors;
    private int currentSkyIndex;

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

        ShowSky(currentSkyIndex);

        while (true)
        {
            yield return new WaitForSeconds(switchInterval);
            currentSkyIndex = (currentSkyIndex + 1) % skyColors.Length;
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
    }

    private void OnValidate()
    {
        switchInterval = Mathf.Max(0.1f, switchInterval);
    }
}
