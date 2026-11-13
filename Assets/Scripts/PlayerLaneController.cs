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

    [Header("Crash")]
    [Tooltip("Boom sprite shown after the player collides with a traffic car.")]
    [SerializeField] private SpriteRenderer boomEffect;

    private int currentLane;
    private float fixedX;
    private bool movementLocked;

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
        ConfigureCollision();
        fixedX = transform.position.x;
        currentLane = FindClosestLane(transform.position.y);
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

            boomEffect.transform.position = collisionCenter;
            boomEffect.enabled = true;
        }

        FreezeGameMovement();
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

        SpriteRenderer playerSprite = GetComponent<SpriteRenderer>();

        if (playerSprite != null && playerSprite.sprite != null)
        {
            collisionBox.size = playerSprite.sprite.bounds.size;
            collisionBox.offset = playerSprite.sprite.bounds.center;
        }

        collisionBox.isTrigger = true;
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
