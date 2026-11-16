using System.Collections;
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

    [Tooltip("How quickly the follower changes lanes after seeing a warning.")]
    [Min(0f)] public float warningLaneChangeSpeed = 16f;

    [Tooltip("How long the follower stays out of a warned lane.")]
    [Min(0f)] public float warningLaneHoldDuration = 2f;

    [Tooltip("Traffic within this horizontal distance causes an avoidance maneuver.")]
    [Min(0f)] public float cautionDistance = 7f;

    [Tooltip("How close a traffic car must be to a lane center to occupy that lane.")]
    [Min(0f)] public float laneDetectionTolerance = 0.8f;

    [Tooltip("Minimum delay between lane decisions.")]
    [Min(0f)] public float decisionCooldown = 0.4f;

    [Header("Traffic Collision")]
    [Tooltip("How many seconds the follower remains in recovery.")]
    [Min(0f)] public float recoveryTime = 10f;

    [Tooltip("How long the traffic car stays hidden before respawning.")]
    [Min(0f)] public float trafficRespawnDelay = 0.5f;

    [Header("Crash Effect")]
    [Tooltip("Boom sprite shown between the cars at impact.")]
    [SerializeField] private Sprite collisionSprite;

    [SerializeField, Min(0f)] private float collisionEffectDuration = 0.5f;
    [SerializeField, Min(0f)] private float collisionEffectScale = 0.7f;

    [Header("Warning Detection")]
    [SerializeField] private SlowCarSpawner[] slowCarSpawners;
    [SerializeField] private FastCarSpawner fastCarSpawner;

    private int targetLane;
    private float nextDecisionTime;
    private float currentFollowDistance;
    private bool followDistanceInitialized;
    private bool waitingToCatchUp;
    private float recoveryElapsed;
    private float recoveryCatchUpElapsed;
    private float recoveryStartX;
    private SpriteRenderer collisionEffect;
    private Coroutine hideEffectRoutine;

    private void Awake()
    {
        ConfigureCollision();
        CreateCollisionEffect();
        FindPlayer();
        FindWarningSources();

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

        if (waitingToCatchUp)
        {
            UpdateCrashCatchUp();
            return;
        }

        bool reactingToWarning = TryReactToTrafficWarnings();

        if (!reactingToWarning)
        {
            UpdateLaneDecision();
        }

        Vector3 targetPosition = new Vector3(
            player.transform.position.x - currentFollowDistance,
            player.laneYPositions[targetLane],
            transform.position.z);

        Vector3 position = transform.position;
        position.x = Mathf.MoveTowards(
            position.x,
            targetPosition.x,
            followSpeed * Time.deltaTime);
        position.y = Mathf.MoveTowards(
            position.y,
            targetPosition.y,
            (reactingToWarning
                ? warningLaneChangeSpeed
                : laneChangeSpeed) * Time.deltaTime);
        transform.position = position;
    }

    private bool TryReactToTrafficWarnings()
    {
        if ((slowCarSpawners == null || slowCarSpawners.Length == 0) ||
            fastCarSpawner == null)
        {
            FindWarningSources();
        }

        bool anyWarningActive = HasActiveSlowWarning() ||
            (fastCarSpawner != null && fastCarSpawner.WarningActive);

        if (!anyWarningActive)
        {
            return false;
        }

        if (!IsLaneWarned(targetLane))
        {
            nextDecisionTime = Time.time + warningLaneHoldDuration;
            return true;
        }

        int safestLane = -1;
        float greatestClearance = float.NegativeInfinity;

        for (int i = 0; i < player.laneYPositions.Length; i++)
        {
            if (IsLaneWarned(i))
            {
                continue;
            }

            float clearance = GetLaneClearance(i);

            if (clearance > greatestClearance)
            {
                safestLane = i;
                greatestClearance = clearance;
            }
        }

        if (safestLane < 0)
        {
            return false;
        }

        targetLane = safestLane;
        nextDecisionTime = Time.time + warningLaneHoldDuration;
        return true;
    }

    private bool HasActiveSlowWarning()
    {
        if (slowCarSpawners == null)
        {
            return false;
        }

        for (int i = 0; i < slowCarSpawners.Length; i++)
        {
            if (slowCarSpawners[i] != null && slowCarSpawners[i].WarningActive)
            {
                return true;
            }
        }

        return false;
    }

    private bool IsLaneWarned(int lane)
    {
        if (fastCarSpawner != null &&
            fastCarSpawner.WarningActive &&
            lane == FindClosestLane(fastCarSpawner.spawnY))
        {
            return true;
        }

        if (slowCarSpawners == null)
        {
            return false;
        }

        for (int i = 0; i < slowCarSpawners.Length; i++)
        {
            SlowCarSpawner spawner = slowCarSpawners[i];

            if (spawner != null &&
                spawner.WarningActive &&
                lane == FindClosestLane(spawner.spawnY))
            {
                return true;
            }
        }

        return false;
    }

    private void UpdateCrashCatchUp()
    {
        recoveryElapsed += Time.deltaTime;
        targetLane = FindClosestLane(player.transform.position.y);
        Vector3 targetPosition = new Vector3(
            player.transform.position.x - currentFollowDistance,
            player.laneYPositions[targetLane],
            transform.position.z);
        Vector3 position = transform.position;

        if (player.CurrentSpeed <= player.slowedSpeed + 0.01f)
        {
            recoveryCatchUpElapsed += Time.deltaTime;
            float catchUpProgress = recoveryTime > 0f
                ? Mathf.Clamp01(recoveryCatchUpElapsed / recoveryTime)
                : 1f;
            position.x = Mathf.Lerp(
                recoveryStartX,
                targetPosition.x,
                Mathf.SmoothStep(0f, 1f, catchUpProgress));
        }

        position.y = Mathf.MoveTowards(
            position.y,
            targetPosition.y,
            laneChangeSpeed * Time.deltaTime);
        transform.position = position;

        if (recoveryTime <= 0f || recoveryElapsed >= recoveryTime)
        {
            waitingToCatchUp = false;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (waitingToCatchUp)
        {
            return;
        }

        LoopingCar trafficCar = other.GetComponent<LoopingCar>();

        if (trafficCar == null)
        {
            trafficCar = other.GetComponentInParent<LoopingCar>();
        }

        if (trafficCar == null)
        {
            return;
        }

        ShowCollisionEffect(other);
        trafficCar.ExitScreenAfterCrash(trafficRespawnDelay);
        MoveOffscreenLeft();

        waitingToCatchUp = true;
        recoveryElapsed = 0f;
        recoveryCatchUpElapsed = 0f;
        recoveryStartX = transform.position.x;
    }

    private void MoveOffscreenLeft()
    {
        Camera targetCamera = Camera.main;

        if (targetCamera == null)
        {
            Vector3 fallbackPosition = transform.position;
            fallbackPosition.x = -12f;
            transform.position = fallbackPosition;
            return;
        }

        float distanceFromCamera = Mathf.Abs(
            transform.position.z - targetCamera.transform.position.z);
        float screenLeft = targetCamera.ViewportToWorldPoint(
            new Vector3(0f, 0.5f, distanceFromCamera)).x;
        Renderer followerRenderer = GetComponent<Renderer>();
        float rightEdge = followerRenderer != null
            ? followerRenderer.bounds.max.x
            : transform.position.x;
        transform.Translate(
            screenLeft - rightEdge - 0.1f,
            0f,
            0f,
            Space.World);
    }

    private void ShowCollisionEffect(Collider2D trafficCollider)
    {
        if (collisionEffect == null)
        {
            return;
        }

        Collider2D followerCollider = GetComponent<Collider2D>();
        Vector3 followerCenter = followerCollider != null
            ? followerCollider.bounds.center
            : transform.position;
        Vector3 collisionCenter =
            (followerCenter + (Vector3)trafficCollider.bounds.center) * 0.5f;
        collisionCenter.z = transform.position.z;

        collisionEffect.transform.position = collisionCenter;
        collisionEffect.enabled = true;

        if (hideEffectRoutine != null)
        {
            StopCoroutine(hideEffectRoutine);
        }

        hideEffectRoutine = StartCoroutine(HideCollisionEffect());
    }

    private IEnumerator HideCollisionEffect()
    {
        if (collisionEffectDuration > 0f)
        {
            yield return new WaitForSeconds(collisionEffectDuration);
        }

        if (collisionEffect != null)
        {
            collisionEffect.enabled = false;
        }

        hideEffectRoutine = null;
    }

    private void CreateCollisionEffect()
    {
        if (collisionSprite == null)
        {
            return;
        }

        GameObject effectObject = new GameObject("Follower Crash Effect");
        collisionEffect = effectObject.AddComponent<SpriteRenderer>();
        collisionEffect.sprite = collisionSprite;
        collisionEffect.transform.localScale =
            Vector3.one * collisionEffectScale;

        SpriteRenderer followerRenderer = GetComponent<SpriteRenderer>();

        if (followerRenderer != null)
        {
            collisionEffect.sortingLayerID = followerRenderer.sortingLayerID;
            collisionEffect.sortingOrder = followerRenderer.sortingOrder + 20;
        }

        collisionEffect.enabled = false;
    }

    private void OnDestroy()
    {
        if (collisionEffect != null)
        {
            Destroy(collisionEffect.gameObject);
        }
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
        body.constraints = RigidbodyConstraints2D.FreezeRotation;

        EnableTrafficCollisions("SlowCars");
        EnableTrafficCollisions("SlowCarsBottom");
        EnableTrafficCollisions("FastCars");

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

    private void EnableTrafficCollisions(string trafficLayerName)
    {
        int trafficLayer = LayerMask.NameToLayer(trafficLayerName);

        if (trafficLayer >= 0)
        {
            Physics2D.IgnoreLayerCollision(
                gameObject.layer,
                trafficLayer,
                false);
        }
    }

    private float GetDesiredFollowDistance()
    {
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

    private void FindWarningSources()
    {
        if (slowCarSpawners == null || slowCarSpawners.Length == 0)
        {
            slowCarSpawners =
                FindObjectsByType<SlowCarSpawner>(FindObjectsSortMode.None);
        }

        if (fastCarSpawner == null)
        {
            fastCarSpawner = FindFirstObjectByType<FastCarSpawner>();
        }
    }
}
