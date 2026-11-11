using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Moves the player horizontally while allowing lane changes with the
/// Up Arrow and Down Arrow keys.
/// </summary>
[DisallowMultipleComponent]
public sealed class PlayerLaneController : MonoBehaviour
{
    [Tooltip("Automatic horizontal movement speed.")]
    public float horizontalSpeed = 3f;

    [Tooltip("How quickly the player moves between lanes.")]
    public float laneChangeSpeed = 8f;

    [Tooltip("Lane Y positions, ordered from bottom to top.")]
    public float[] laneYPositions = { -4f, -1.5f };

    private int currentLane;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AttachToPlayer()
    {
        GameObject player = GameObject.Find("Player");

        if (player == null)
        {
            player = GameObject.Find("player");
        }

        if (player != null && player.GetComponent<PlayerLaneController>() == null)
        {
            player.AddComponent<PlayerLaneController>();
        }
    }

    private void Awake()
    {
        currentLane = FindClosestLane(transform.position.y);
    }

    private void Update()
    {
        ReadLaneInput();
        MovePlayer();
    }

    private void ReadLaneInput()
    {
        Keyboard keyboard = Keyboard.current;

        if (keyboard == null || laneYPositions == null || laneYPositions.Length == 0)
        {
            return;
        }

        if (keyboard.upArrowKey.wasPressedThisFrame)
        {
            currentLane = Mathf.Min(currentLane + 1, laneYPositions.Length - 1);
        }
        else if (keyboard.downArrowKey.wasPressedThisFrame)
        {
            currentLane = Mathf.Max(currentLane - 1, 0);
        }
    }

    private void MovePlayer()
    {
        Vector3 position = transform.position;
        position.x += horizontalSpeed * Time.deltaTime;

        if (laneYPositions != null && laneYPositions.Length > 0)
        {
            position.y = Mathf.MoveTowards(
                position.y,
                laneYPositions[currentLane],
                laneChangeSpeed * Time.deltaTime);
        }

        transform.position = position;
    }

    private int FindClosestLane(float currentY)
    {
        if (laneYPositions == null || laneYPositions.Length == 0)
        {
            return 0;
        }

        int closestLane = 0;
        float closestDistance = Mathf.Abs(currentY - laneYPositions[0]);

        for (int i = 1; i < laneYPositions.Length; i++)
        {
            float distance = Mathf.Abs(currentY - laneYPositions[i]);

            if (distance < closestDistance)
            {
                closestLane = i;
                closestDistance = distance;
            }
        }

        return closestLane;
    }
}
