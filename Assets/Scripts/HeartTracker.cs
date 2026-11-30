using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tracks the heart UI images and turns one off each time the player hits a car.
/// </summary>
[DisallowMultipleComponent]
public sealed class HeartTracker : MonoBehaviour
{
    [Tooltip("Seconds the player must stay at normal speed after slowing back down.")]
    [Min(0f)] public float defaultSpeedHold = 3f;

    [Tooltip("Heart UI objects, ordered from left to right. The rightmost heart turns off first.")]
    [SerializeField] private GameObject[] hearts;

    public float DefaultSpeedHold => defaultSpeedHold;

    private void Awake()
    {
        if (hearts != null && hearts.Length > 0)
        {
            return;
        }

        Image[] heartImages = GetComponentsInChildren<Image>(true);
        hearts = new GameObject[heartImages.Length];

        for (int i = 0; i < heartImages.Length; i++)
        {
            hearts[i] = heartImages[i].gameObject;
        }
    }

    /// <summary>
    /// Turns off one remaining heart. Returns true when at least one heart is still on.
    /// </summary>
    public bool LoseHeart()
    {
        if (hearts == null)
        {
            return false;
        }

        for (int i = hearts.Length - 1; i >= 0; i--)
        {
            if (hearts[i] != null && hearts[i].activeSelf)
            {
                hearts[i].SetActive(false);
                return HasActiveHeart();
            }
        }

        return false;
    }

    private bool HasActiveHeart()
    {
        for (int i = 0; i < hearts.Length; i++)
        {
            if (hearts[i] != null && hearts[i].activeSelf)
            {
                return true;
            }
        }

        return false;
    }
}
