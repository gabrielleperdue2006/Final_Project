using UnityEngine;

/// <summary>
/// Follows behind the player and changes lanes to avoid nearby traffic.
/// </summary>
[DisallowMultipleComponent]
public sealed class FollowerCarController : MonoBehaviour
{
    [SerializeField] private PlayerLaneController player;

    [Tooltip("Closest distance used while the player is slowing down.")]
    [Min(0f)] public float minimumFollowDistance = 3.8f;

    [Tooltip("Furthest distance used while the player is boosting.")]
    [Min(0f)] public float maximumFollowDistance = 7f;

    [Tooltip("How steadily the follower gains or loses distance.")]
    [Min(0f)] public float distanceChangeSpeed = 2.5f;

    [Tooltip("How quickly the follower reaches its position behind the player.")]
    [Min(0f)] public float followSpeed = 8f;

    [Tooltip("How quickly the follower changes lanes.")]
    [Min(0f)] public float laneChangeSpeed = 10f;

    [Tooltip("Traffic within this horizontal distance causes an avoidance maneuver.")]
    [Min(0f)] public float cautionDistance = 7f;

    [Tooltip("How close a traffic car must be to a lane center to occupy that lane.")]
    [Min(0f)] public float laneDetectionTolerance = 0.8f;

    [Tooltip("Minimum delay between lane decisions.")]
    [Min(0f)] public float decisionCooldown = 0.4f;

    [Header("Collision Slowdown")]
    [Tooltip("How long the follower remains slowed after being hit.")]
    [Min(0f)] public float hitSlowDuration = 3f;

    [Tooltip("Movement speed multiplier used after the follower is hit.")]
    [Range(0f, 1f)] public float hitSpeedMultiplier = 0.35f;

    private int targetLane;
    private float nextDecisionTime;
    private float currentFollowDistance;
    private bool followDistanceInitialized;
    private float slowedUntil;

    private void Awake()
    {
        ConfigureCollision();
        FindPlayer();

        if (HasLanes())
        {
            targetLane = FindClosestLane(transform.position.y);
        }
    }

    private void Update()
    {
        if (player == null)
        {
            FindPlayer();
        }

        if (player == null || player.MovementLocked || !HasLanes())
        {
            return;
        }

        float desiredFollowDistance = GetDesiredFollowDistance();

        if (!followDistanceInitialized)
        {
            currentFollowDistance = desiredFollowDistance;
            followDistanceInitialized = true;
        }

        currentFollowDistance = Mathf.MoveTowards(
            currentFollowDistance,
            desiredFollowDistance,
            distanceChangeSpeed * Time.deltaTime);

        UpdateLaneDecision();

        float movementMultiplier = GetMovementMultiplier();
        Vector3 targetPosition = new Vector3(
            player.transform.position.x - currentFollowDistance,
            player.laneYPositions[targetLane],
            transform.position.z);

        Vector3 position = transform.position;
        position.x = Mathf.MoveTowards(
            position.x,
            targetPosition.x,
            followSpeed * movementMultiplier * Time.deltaTime);
        position.y = Mathf.MoveTowards(
            position.y,
            targetPosition.y,
            laneChangeSpeed * movementMultiplier * Time.deltaTime);
        transform.position = position;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.GetComponent<LoopingCar>() != null ||
            other.GetComponentInParent<LoopingCar>() != null)
        {
            slowedUntil = Mathf.Max(
                slowedUntil,
                Time.time + hitSlowDuration);
        }
    }

    private float GetMovementMultiplier()
    {
        return Time.time < slowedUntil ? hitSpeedMultiplier : 1f;
    }

    private void ConfigureCollision()
    {
        Rigidbody2D body = GetComponent<Rigidbody2D>();

        if (body == null)
        {
            body = gameObject.AddComponent<Rigidbody2D>();
        }

        body.bodyType = RigidbodyType2D.Kinematic;
        body.gravityScale = 0f;
        body.constraints = RigidbodyConstraints2D.FreezeAll;

        BoxCollider2D collisionBox = GetComponent<BoxCollider2D>();

        if (collisionBox == null)
        {
            collisionBox = gameObject.AddComponent<BoxCollider2D>();
        }

        SpriteRenderer followerSprite = GetComponent<SpriteRenderer>();

        if (followerSprite != null && followerSprite.sprite != null)
        {
            collisionBox.size = followerSprite.sprite.bounds.size;
            collisionBox.offset = followerSprite.sprite.bounds.center;
        }

        collisionBox.isTrigger = true;
    }

    private float GetDesiredFollowDistance()
    {
        if (Time.time < slowedUntil)
        {
            return Mathf.Max(
                minimumFollowDistance,
                maximumFollowDistance);
        }

        float speedAmount = Mathf.InverseLerp(
            player.slowedSpeed,
            player.boostedSpeed,
            player.CurrentSpeed);

        return Mathf.Lerp(
            minimumFollowDistance,
            Mathf.Max(minimumFollowDistance, maximumFollowDistance),
            speedAmount);
    }

    private void UpdateLaneDecision()
    {
        if (Time.time < nextDecisionTime)
        {
            return;
        }

        int playerLane = FindClosestLane(player.transform.position.y);
        float currentLaneClearance = GetLaneClearance(targetLane);

        if (currentLaneClearance < cautionDistance)
        {
            targetLane = FindSafestLane();
            nextDecisionTime = Time.time + decisionCooldown;
        }
        else if (targetLane != playerLane &&
                 GetLaneClearance(playerLane) >= cautionDistance)
        {
            targetLane = playerLane;
            nextDecisionTime = Time.time + decisionCooldown;
        }
    }

    private int FindSafestLane()
    {
        int safestLane = targetLane;
        float greatestClearance = GetLaneClearance(targetLane);

        for (int i = 0; i < player.laneYPositions.Length; i++)
        {
            float clearance = GetLaneClearance(i);

            if (clearance > greatestClearance)
            {
                safestLane = i;
                greatestClearance = clearance;
            }
        }

        return safestLane;
    }

    private float GetLaneClearance(int laneIndex)
    {
        LoopingCar[] traffic =
            FindObjectsByType<LoopingCar>(FindObjectsSortMode.None);
        float closestDistance = float.PositiveInfinity;
        float laneY = player.laneYPositions[laneIndex];

        for (int i = 0; i < traffic.Length; i++)
        {
            Vector3 trafficPosition = traffic[i].transform.position;

            if (Mathf.Abs(trafficPosition.y - laneY) <= laneDetectionTolerance)
            {
                closestDistance = Mathf.Min(
                    closestDistance,
                    Mathf.Abs(trafficPosition.x - transform.position.x));
            }
        }

        return closestDistance;
    }

    private int FindClosestLane(float yPosition)
    {
        int closestLane = 0;
        float closestDistance =
            Mathf.Abs(yPosition - player.laneYPositions[0]);

        for (int i = 1; i < player.laneYPositions.Length; i++)
        {
            float distance = Mathf.Abs(
                yPosition - player.laneYPositions[i]);

            if (distance < closestDistance)
            {
                closestLane = i;
                closestDistance = distance;
            }
        }

        return closestLane;
    }

    private bool HasLanes()
    {
        return player != null &&
               player.laneYPositions != null &&
               player.laneYPositions.Length > 0;
    }

    private void FindPlayer()
    {
        player = FindFirstObjectByType<PlayerLaneController>();
    }
}
