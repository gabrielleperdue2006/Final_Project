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
    [Tooltip("Driving speed the player starts at.")]
    [Min(0f)] public float defaultSpeed = 3f;

    [Tooltip("Fastest driving speed. Holding the Right Arrow speeds up toward this.")]
    [Min(0f)] public float boostedSpeed = 6f;

    [Tooltip("Slowest driving speed. Left Arrow clicks step down to this.")]
    [Min(0f)] public float slowedSpeed = 1.5f;

    [Header("Speed Change")]
    [Tooltip("How quickly the player speeds up while the Right Arrow is held.")]
    [Min(0f)] public float acceleration = 3.5f;

    [Tooltip("How quickly the player slows down toward a slower target speed.")]
    [Min(0f)] public float deceleration = 4.5f;

    [Tooltip("Left Arrow clicks needed to slow from the fastest speed to the slowest.")]
    [Min(1)] public int slowdownClicks = 10;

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

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (movementLocked ||
            (other.GetComponent<LoopingCar>() == null &&
             other.GetComponentInParent<LoopingCar>() == null))
        {
            return;
        }

        movementLocked = true;
        CurrentSpeed = 0f;

        if (boomEffect != null)
        {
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

        FreezeGameMovement();
        StartCoroutine(LoadLoseSceneAfterDelay());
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

        if (keyboard == null)
        {
            return;
        }

        if (keyboard.rightArrowKey.isPressed)
        {
            CurrentSpeed = Mathf.MoveTowards(
                CurrentSpeed,
                Mathf.Max(boostedSpeed, slowedSpeed),
                acceleration * Time.deltaTime);
            return;
        }

        if (!keyboard.leftArrowKey.wasPressedThisFrame)
        {
            return;
        }

        float speedSpan = Mathf.Max(0f, boostedSpeed - slowedSpeed);
        float step = speedSpan / Mathf.Max(1, slowdownClicks);
        float nextSpeed = CurrentSpeed - step;
        CurrentSpeed = nextSpeed <= slowedSpeed + 0.001f
            ? slowedSpeed
            : nextSpeed;
    }

    private void MovePlayer()
    {
        Vector3 position = transform.position;
        position.x = fixedX;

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
