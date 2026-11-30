using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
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

    [Header("Speed Change")]
    [Tooltip("How quickly the player speeds up toward a faster target speed.")]
    [Min(0f)] public float acceleration = 3.5f;

    [Tooltip("How quickly the player slows down toward a slower target speed.")]
    [Min(0f)] public float deceleration = 4.5f;

    [Header("Ride Behind")]
    [Tooltip("Left Arrow presses required to tuck behind the car ahead.")]
    [Min(1)] public int clicksToRideBehind = 5;

    [Tooltip("Empty space kept between the player and the car ahead.")]
    [Min(0f)] public float behindGap = 0.3f;

    [Tooltip("How quickly the player slides into the space behind the lead car.")]
    [Min(0f)] public float behindMoveSpeed = 8f;

    [Tooltip("How close a car must be to a lane center to count as being in that lane.")]
    [Min(0f)] public float laneMatchTolerance = 0.85f;

    [Tooltip("How quickly the player moves between lanes.")]
    public float laneChangeSpeed = 8f;

    [Tooltip("Lane Y positions, ordered from bottom to top.")]
    public float[] laneYPositions = { -6f, -3.5f, -1.5f };

    [Header("Lane Appearance")]
    [Tooltip("Player scale in each lane. Lower lanes are larger.")]
    public float[] laneScales = { 1.35f, 1.18f, 1f };

    [Tooltip("How quickly the player changes size between lanes.")]
    [Min(0f)] public float scaleChangeSpeed = 3f;

    [Header("Crash")]
    [Tooltip("Boom sprite shown after the player collides with a traffic car.")]
    [SerializeField] private SpriteRenderer boomEffect;

    [Tooltip("Seconds the boom image stays on screen before the Lose scene loads.")]
    [Min(0f)] public float loseSceneDelay = 1f;

    private const string LoseSceneName = "Lose";

    private int currentLane;
    private float fixedX;
    private bool movementLocked;
    private Vector3 baseScale;
    private int fastCarsLayer;
    private int slowCarsLayer;
    private int averageCarsLayer;
    private int playerCarLayer;
    private int collisionLaneState = int.MinValue;
    private bool speedRecoveryActive;
    private bool holdingDefaultSpeed;
    private float crashHoldDuration = 3f;
    private float defaultSpeedHoldRemaining;
    private Coroutine hideBoomRoutine;
    private int leftClickCount;
    private bool ridingBehind;
    private bool returningToAnchor;
    private LoopingCar leadCar;
    private float lastLeadX;

    public float CurrentSpeed { get; private set; }
    public bool MovementLocked => movementLocked;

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
        baseScale = transform.localScale;
        fixedX = transform.position.x;
        currentLane = FindClosestLane(transform.position.y);
        ConfigureCollision();
        UpdateTrafficCollisionState(!IsAtCurrentLane());
        CurrentSpeed = defaultSpeed;

        if (boomEffect != null)
        {
            boomEffect.enabled = false;
        }
    }

    private void Update()
    {
        if (movementLocked)
        {
            return;
        }

        ReadLaneInput();
        ReadSpeedInput();
        MovePlayer();
    }

    private void LateUpdate()
    {
        if (movementLocked || !ridingBehind || !IsLeadCarValid())
        {
            return;
        }

        if (LeadCarJumped())
        {
            StopRidingBehind();
            return;
        }

        KeepBehindLeadCar();
        lastLeadX = leadCar.transform.position.x;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (movementLocked ||
            (other.GetComponent<LoopingCar>() == null &&
             other.GetComponentInParent<LoopingCar>() == null))
        {
            return;
        }

        ShowBoom(other);

        HeartTracker hearts = FindFirstObjectByType<HeartTracker>();
        bool heartsRemain = hearts != null && hearts.LoseHeart();

        if (!heartsRemain)
        {
            movementLocked = true;
            CurrentSpeed = 0f;
            FreezeGameMovement();
            StartCoroutine(LoadLoseSceneAfterDelay());
            return;
        }

        BeginCrashSlowdown(hearts.DefaultSpeedHold);

        if (hideBoomRoutine != null)
        {
            StopCoroutine(hideBoomRoutine);
        }

        hideBoomRoutine = StartCoroutine(HideBoomAfterDelay());
    }

    /// <summary>
    /// Slows the car back to its normal speed, then holds that speed so the
    /// player cannot speed up again until the hold ends.
    /// </summary>
    public void BeginCrashSlowdown(float holdSeconds)
    {
        crashHoldDuration = Mathf.Max(0f, holdSeconds);
        speedRecoveryActive = true;
        holdingDefaultSpeed = false;
        defaultSpeedHoldRemaining = crashHoldDuration;
    }

    private void ShowBoom(Collider2D other)
    {
        if (boomEffect == null)
        {
            return;
        }

        Collider2D playerCollider = GetComponent<Collider2D>();
        Vector3 playerCenter = playerCollider != null
            ? playerCollider.bounds.center
            : transform.position;
        Vector3 collisionCenter =
            (playerCenter + (Vector3)other.bounds.center) * 0.5f;
        collisionCenter.z = boomEffect.transform.position.z;

        boomEffect.gameObject.SetActive(true);
        boomEffect.transform.position = collisionCenter;
        boomEffect.enabled = true;
    }

    private IEnumerator HideBoomAfterDelay()
    {
        yield return new WaitForSeconds(0.45f);

        if (boomEffect != null && !movementLocked)
        {
            boomEffect.enabled = false;
        }

        hideBoomRoutine = null;
    }

    private IEnumerator LoadLoseSceneAfterDelay()
    {
        float elapsed = 0f;

        while (elapsed < loseSceneDelay)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }

        SceneManager.LoadScene(LoseSceneName);
    }

    private void ConfigureCollision()
    {
        fastCarsLayer = LayerMask.NameToLayer("FastCars");
        slowCarsLayer = LayerMask.NameToLayer("SlowCars");
        averageCarsLayer = LayerMask.NameToLayer("AverageCars");
        playerCarLayer = LayerMask.NameToLayer("PlayerCar");

        if (playerCarLayer >= 0)
        {
            gameObject.layer = playerCarLayer;
        }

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

        SpriteRenderer playerSprite = GetComponent<SpriteRenderer>();

        if (playerSprite != null && playerSprite.sprite != null)
        {
            collisionBox.size = playerSprite.sprite.bounds.size;
            collisionBox.offset = playerSprite.sprite.bounds.center;
        }

        collisionBox.isTrigger = true;
    }

    private void UpdateTrafficCollisionState(bool isSwitchingLanes)
    {
        int newState = isSwitchingLanes ? -1 : currentLane;

        if (newState == collisionLaneState || playerCarLayer < 0)
        {
            return;
        }

        collisionLaneState = newState;

        // Lane 0 = Y -6 (SlowCars), lane 1 = Y -3.5 (AverageCars),
        // lane 2 = Y -1.5 (FastCars). Ignore traffic in every other lane.
        SetTrafficLayerIgnored(
            slowCarsLayer,
            isSwitchingLanes || currentLane != 0);
        SetTrafficLayerIgnored(
            averageCarsLayer,
            isSwitchingLanes || currentLane != 1);
        SetTrafficLayerIgnored(
            fastCarsLayer,
            isSwitchingLanes || currentLane != 2);
    }

    private void SetTrafficLayerIgnored(int trafficLayer, bool ignore)
    {
        if (trafficLayer >= 0)
        {
            Physics2D.IgnoreLayerCollision(
                playerCarLayer,
                trafficLayer,
                ignore);
        }
    }

    private static void FreezeGameMovement()
    {
        LoopingCar[] cars =
            FindObjectsByType<LoopingCar>(FindObjectsSortMode.None);

        for (int i = 0; i < cars.Length; i++)
        {
            cars[i].enabled = false;
        }

        BuildingLoopScroller[] scrollers =
            FindObjectsByType<BuildingLoopScroller>(FindObjectsSortMode.None);

        for (int i = 0; i < scrollers.Length; i++)
        {
            scrollers[i].enabled = false;
        }

        DividerLoopScroller[] dividerScrollers =
            FindObjectsByType<DividerLoopScroller>(FindObjectsSortMode.None);

        for (int i = 0; i < dividerScrollers.Length; i++)
        {
            dividerScrollers[i].enabled = false;
        }

        FastCarSpawner[] fastSpawners =
            FindObjectsByType<FastCarSpawner>(FindObjectsSortMode.None);

        for (int i = 0; i < fastSpawners.Length; i++)
        {
            fastSpawners[i].enabled = false;
        }

        SlowCarSpawner[] slowSpawners =
            FindObjectsByType<SlowCarSpawner>(FindObjectsSortMode.None);

        for (int i = 0; i < slowSpawners.Length; i++)
        {
            slowSpawners[i].enabled = false;
        }

        AverageCarSpawner[] averageSpawners =
            FindObjectsByType<AverageCarSpawner>(FindObjectsSortMode.None);

        for (int i = 0; i < averageSpawners.Length; i++)
        {
            averageSpawners[i].enabled = false;
        }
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

        if (keyboard != null && keyboard.rightArrowKey.wasPressedThisFrame)
        {
            leftClickCount = 0;

            if (ridingBehind)
            {
                StopRidingBehind();
            }
        }

        if (keyboard != null && keyboard.leftArrowKey.wasPressedThisFrame)
        {
            leftClickCount++;

            if (leftClickCount >= Mathf.Max(1, clicksToRideBehind))
            {
                leftClickCount = 0;
                TryStartRidingBehind();
            }
        }

        if (ridingBehind)
        {
            if (!IsLeadCarValid() || LeadCarJumped())
            {
                StopRidingBehind();
            }
            else
            {
                CurrentSpeed = Mathf.MoveTowards(
                    CurrentSpeed,
                    slowedSpeed,
                    deceleration * Time.deltaTime);
                return;
            }
        }

        if (speedRecoveryActive)
        {
            ApplyCrashSpeedLimit();
            return;
        }

        float targetSpeed = defaultSpeed;

        if (keyboard != null)
        {
            if (keyboard.rightArrowKey.isPressed)
            {
                targetSpeed = boostedSpeed;
            }
            else if (keyboard.leftArrowKey.isPressed)
            {
                targetSpeed = slowedSpeed;
            }
        }

        // Use acceleration whenever climbing toward a higher target so boost
        // ramps feel gradual; deceleration only when dropping speed.
        float speedChangeRate = targetSpeed >= CurrentSpeed
            ? acceleration
            : deceleration;

        CurrentSpeed = Mathf.MoveTowards(
            CurrentSpeed,
            targetSpeed,
            speedChangeRate * Time.deltaTime);
    }

    private void ApplyCrashSpeedLimit()
    {
        if (CurrentSpeed > defaultSpeed)
        {
            holdingDefaultSpeed = false;
            CurrentSpeed = Mathf.MoveTowards(
                CurrentSpeed,
                defaultSpeed,
                deceleration * Time.deltaTime);
            return;
        }

        CurrentSpeed = defaultSpeed;

        if (!holdingDefaultSpeed)
        {
            holdingDefaultSpeed = true;
            defaultSpeedHoldRemaining = crashHoldDuration;
        }

        defaultSpeedHoldRemaining -= Time.deltaTime;

        if (defaultSpeedHoldRemaining <= 0f)
        {
            speedRecoveryActive = false;
            holdingDefaultSpeed = false;
        }
    }

    private void MovePlayer()
    {
        Vector3 position = transform.position;
        position.x = GetDesiredPlayerX();

        if (laneYPositions != null && laneYPositions.Length > 0)
        {
            float targetLaneY = laneYPositions[currentLane];
            position.y = Mathf.MoveTowards(
                position.y,
                targetLaneY,
                laneChangeSpeed * Time.deltaTime);

            float laneScale =
                laneScales != null && currentLane < laneScales.Length
                ? Mathf.Max(0f, laneScales[currentLane])
                : 1f;
            Vector3 targetScale = baseScale * laneScale;
            transform.localScale = Vector3.MoveTowards(
                transform.localScale,
                targetScale,
                scaleChangeSpeed * Time.deltaTime);

            UpdateTrafficCollisionState(
                !Mathf.Approximately(position.y, targetLaneY));
        }

        transform.position = position;
    }

    private void TryStartRidingBehind()
    {
        LoopingCar carAhead = FindCarAhead();

        if (carAhead == null)
        {
            return;
        }

        leadCar = carAhead;
        lastLeadX = carAhead.transform.position.x;
        ridingBehind = true;
        returningToAnchor = false;
        speedRecoveryActive = false;
        holdingDefaultSpeed = false;
    }

    private void StopRidingBehind()
    {
        ridingBehind = false;
        returningToAnchor = true;
    }

    private float GetDesiredPlayerX()
    {
        if (ridingBehind && IsLeadCarValid() && !LeadCarJumped())
        {
            lastLeadX = leadCar.transform.position.x;
            float safeX = GetBehindX(leadCar);
            float nextX = Mathf.MoveTowards(
                transform.position.x,
                safeX,
                behindMoveSpeed * Time.deltaTime);
            return Mathf.Min(nextX, safeX);
        }

        if (returningToAnchor)
        {
            float desiredX = fixedX;

            if (IsLeadCarValid() && !LeadCarJumped())
            {
                lastLeadX = leadCar.transform.position.x;
                float safeX = GetBehindX(leadCar);

                if (fixedX > safeX)
                {
                    desiredX = safeX;
                }
            }

            float nextX = Mathf.MoveTowards(
                transform.position.x,
                desiredX,
                behindMoveSpeed * Time.deltaTime);

            if (Mathf.Approximately(nextX, fixedX))
            {
                returningToAnchor = false;
                leadCar = null;
            }

            return nextX;
        }

        return fixedX;
    }

    private void KeepBehindLeadCar()
    {
        float safeX = GetBehindX(leadCar);

        if (transform.position.x <= safeX)
        {
            return;
        }

        Vector3 position = transform.position;
        position.x = safeX;
        transform.position = position;
    }

    private float GetBehindX(LoopingCar car)
    {
        float playerRightOffset = GetPlayerRightEdge() - transform.position.x;
        float leadLeftEdge = GetCarLeftEdge(car);
        return leadLeftEdge - behindGap - playerRightOffset;
    }

    private LoopingCar FindCarAhead()
    {
        if (laneYPositions == null ||
            laneYPositions.Length == 0 ||
            currentLane < 0 ||
            currentLane >= laneYPositions.Length)
        {
            return null;
        }

        float laneY = laneYPositions[currentLane];
        float playerX = transform.position.x;
        LoopingCar nearestCar = null;
        float nearestDistance = float.PositiveInfinity;
        LoopingCar[] cars = FindObjectsByType<LoopingCar>(FindObjectsSortMode.None);

        for (int i = 0; i < cars.Length; i++)
        {
            LoopingCar car = cars[i];

            if (!IsTrafficCar(car) ||
                Mathf.Abs(car.transform.position.y - laneY) > laneMatchTolerance)
            {
                continue;
            }

            float distance = car.transform.position.x - playerX;

            if (distance < -0.05f || distance >= nearestDistance)
            {
                continue;
            }

            nearestDistance = distance;
            nearestCar = car;
        }

        return nearestCar;
    }

    private static bool IsTrafficCar(LoopingCar car)
    {
        if (car == null || !car.gameObject.activeInHierarchy)
        {
            return false;
        }

        Collider2D carCollider = car.GetComponent<Collider2D>();

        if (carCollider == null || !carCollider.enabled)
        {
            return false;
        }

        Transform parent = car.transform;

        while (parent != null)
        {
            if (parent.name == "Car Templates")
            {
                return false;
            }

            parent = parent.parent;
        }

        return true;
    }

    private bool IsLeadCarValid()
    {
        return IsTrafficCar(leadCar);
    }

    private bool LeadCarJumped()
    {
        return leadCar != null &&
               Mathf.Abs(leadCar.transform.position.x - lastLeadX) > 6f;
    }

    private float GetPlayerRightEdge()
    {
        Collider2D playerCollider = GetComponent<Collider2D>();

        if (playerCollider != null)
        {
            return playerCollider.bounds.max.x;
        }

        Renderer playerRenderer = GetComponent<Renderer>();
        return playerRenderer != null
            ? playerRenderer.bounds.max.x
            : transform.position.x;
    }

    private static float GetCarLeftEdge(LoopingCar car)
    {
        Collider2D carCollider = car.GetComponent<Collider2D>();

        if (carCollider != null)
        {
            return carCollider.bounds.min.x;
        }

        Renderer carRenderer = car.GetComponent<Renderer>();
        return carRenderer != null
            ? carRenderer.bounds.min.x
            : car.transform.position.x;
    }

    private bool IsAtCurrentLane()
    {
        return laneYPositions != null &&
               laneYPositions.Length > 0 &&
               Mathf.Approximately(
                   transform.position.y,
                   laneYPositions[currentLane]);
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
