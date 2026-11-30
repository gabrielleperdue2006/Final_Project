using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Counts the Play Game timer down from 1:40 and loads the win scene at 0:00.
/// </summary>
[DisallowMultipleComponent]
public sealed class GameTimer : MonoBehaviour
{
    [Tooltip("Countdown length in seconds. 100 seconds is 1:40.")]
    [Min(0f)] public float startTimeSeconds = 100f;

    [Tooltip("Scene loaded when the timer reaches 0:00.")]
    [SerializeField] private string winSceneName = "Win";

    private TMP_Text timerText;
    private PlayerLaneController player;
    private float remainingSeconds;
    private int displayedSeconds = -1;
    private bool finished;

    private void Awake()
    {
        timerText = GetComponentInChildren<TMP_Text>(true);
        remainingSeconds = Mathf.Max(0f, startTimeSeconds);
        ShowTime(remainingSeconds);
    }

    private void Update()
    {
        if (finished)
        {
            return;
        }

        if (PlayerHasCrashed())
        {
            return;
        }

        remainingSeconds -= Time.deltaTime;

        if (remainingSeconds > 0f)
        {
            ShowTime(remainingSeconds);
            return;
        }

        remainingSeconds = 0f;
        finished = true;
        ShowTime(0f);
        StopCarSpawning();
        StartCoroutine(LoadWinScene());
    }

    private IEnumerator LoadWinScene()
    {
        yield return null;

        if (PlayerHasCrashed())
        {
            yield break;
        }

        SceneManager.LoadScene(winSceneName);
    }

    private bool PlayerHasCrashed()
    {
        if (player == null)
        {
            player = FindFirstObjectByType<PlayerLaneController>();
        }

        return player != null && player.MovementLocked;
    }

    private void ShowTime(float secondsRemaining)
    {
        if (timerText == null)
        {
            return;
        }

        int totalSeconds = Mathf.CeilToInt(Mathf.Max(0f, secondsRemaining));

        if (totalSeconds == displayedSeconds)
        {
            return;
        }

        displayedSeconds = totalSeconds;
        int minutes = totalSeconds / 60;
        int seconds = totalSeconds % 60;
        timerText.text = "Timer: " + minutes + ":" + seconds.ToString("00");
    }

    private static void StopCarSpawning()
    {
        SlowCarSpawner[] slowSpawners =
            FindObjectsByType<SlowCarSpawner>(FindObjectsSortMode.None);

        for (int i = 0; i < slowSpawners.Length; i++)
        {
            slowSpawners[i].SetCanSpawn(false);
            slowSpawners[i].enabled = false;
        }

        AverageCarSpawner[] averageSpawners =
            FindObjectsByType<AverageCarSpawner>(FindObjectsSortMode.None);

        for (int i = 0; i < averageSpawners.Length; i++)
        {
            averageSpawners[i].SetCanSpawn(false);
            averageSpawners[i].enabled = false;
        }

        FastCarSpawner[] fastSpawners =
            FindObjectsByType<FastCarSpawner>(FindObjectsSortMode.None);

        for (int i = 0; i < fastSpawners.Length; i++)
        {
            fastSpawners[i].enabled = false;
        }
    }
}
