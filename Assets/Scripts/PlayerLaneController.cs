using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

/// <summary>
/// Keeps the player at a fixed horizontal position, allows lane changes, and
/// controls driving speed with the left and right arrow keys.
/// </summary>
[DisallowMultipleComponent]
public sealed class PlayerLaneController : MonoBehaviour
{
    [FormerlySerializedAs("horizontalSpeed")]
    [Tooltip("Driving speed used while neither speed arrow is held.")]
    [Min(0f)] public float defaultSpeed = 3f;

    [Tooltip("Driving speed used while the Right Arrow is held.")]
    [Min(0f)] public float boostedSpeed = 6f;

    [Tooltip("Driving speed used while the Left Arrow is held.")]
    [Min(0f)] public float slowedSpeed = 1.5f;

    [Tooltip("How quickly the player moves between lanes.")]
    public float laneChangeSpeed = 8f;

    [Tooltip("Lane Y positions, ordered from bottom to top.")]
    public float[] laneYPositions = { -4f, -1.5f };

    private int currentLane;
    private float fixedX;

    public float CurrentSpeed { get; private set; }

    public float SpeedMultiplier =>
        defaultSpeed > 0f ? CurrentSpeed / defaultSpeed : 1f;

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
        fixedX = transform.position.x;
        currentLane = FindClosestLane(transform.position.y);
        CurrentSpeed = defaultSpeed;
    }

    private void Update()
    {
        ReadLaneInput();
        ReadSpeedInput();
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

    private void ReadSpeedInput()
    {
        Keyboard keyboard = Keyboard.current;

        if (keyboard == null)
        {
            CurrentSpeed = defaultSpeed;
        }
        else if (keyboard.rightArrowKey.isPressed)
        {
            CurrentSpeed = boostedSpeed;
        }
        else if (keyboard.leftArrowKey.isPressed)
        {
            CurrentSpeed = slowedSpeed;
        }
        else
        {
            CurrentSpeed = defaultSpeed;
        }
    }

    private void MovePlayer()
    {
        Vector3 position = transform.position;
        position.x = fixedX;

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
