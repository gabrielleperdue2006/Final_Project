using System.Collections;
using UnityEngine;

/// <summary>
/// Moves a car horizontally and wraps it to the opposite side of the camera.
/// </summary>
[DisallowMultipleComponent]
public sealed class LoopingCar : MonoBehaviour
{
    [Tooltip("Horizontal movement speed in world units per second. Use a negative value to move left.")]
    public float carSpeed = 5f;

    [Header("Speed Change")]
    [Tooltip("How quickly this car speeds up toward a faster target speed.")]
    [Min(0f)] public float acceleration = 6f;

    [Tooltip("How quickly this car slows down toward a slower target speed.")]
    [Min(0f)] public float deceleration = 8f;

    [Tooltip("Change this car's movement with the player's speed.")]
    public bool affectedByPlayerSpeed;

    [Tooltip(
        "When enabled with player-speed response, this car speeds up as the " +
        "player slows down and slows down as the player speeds up.")]
    public bool oppositePlayerSpeedResponse;

    [Tooltip(
        "How strongly opposite-response cars react to player speed. " +
        "0 = ignore player speed, 1 = full invert.")]
    [Range(0f, 1f)] public float oppositeResponseStrength = 0.85f;

    public void SetAffectedByPlayerSpeed(bool isAffected)
    {
        affectedByPlayerSpeed = isAffected;
        RefreshPlayerReference();
    }

    public void SetOppositePlayerSpeedResponse(bool invertWithPlayer)
    {
        oppositePlayerSpeedResponse = invertWithPlayer;
        RefreshPlayerReference();
    }

    public void SetBaseSpeed(float speed)
    {
        carSpeed = speed;
        currentAppliedSpeed = carSpeed * GetPlayerSpeedFactor();
    }

    private void RefreshPlayerReference()
    {
        if (affectedByPlayerSpeed)
        {
            if (player == null)
            {
                player = FindFirstObjectByType<PlayerLaneController>();
            }
        }
        else
        {
            player = null;
        }
    }

    [Tooltip("When disabled, the car is removed after reaching the opposite endpoint.")]
    public bool loopMovement = true;

    [SerializeField, Min(0f)] private float offscreenPadding = 0.1f;
    [SerializeField] private Camera targetCamera;
    [SerializeField] private bool useFixedLoopPoints;
    [SerializeField] private float leftLoopX = -12f;
    [SerializeField] private float rightLoopX = 12f;

    private Renderer leftmostRenderer;
    private Renderer rightmostRenderer;
    private float repeatedSpriteSpacing;
    private PlayerLaneController player;
    private bool respawning;
    private float currentAppliedSpeed;

    private void Awake()
    {
        ConfigureCollision();
        currentAppliedSpeed = carSpeed;

        if (targetCamera == null)
        {
            targetCamera = Camera.main;
        }

        if (affectedByPlayerSpeed)
        {
            player = FindFirstObjectByType<PlayerLaneController>();
        }

        CacheRepeatedSprites();
    }

    private void ConfigureCollision()
    {
        int trafficLayer = LayerMask.NameToLayer(
            carSpeed >= 0f ? "FastCars" : "SlowCars");

        if (trafficLayer >= 0)
        {
            gameObject.layer = trafficLayer;
        }

        BoxCollider2D collisionBox = GetComponent<BoxCollider2D>();

        if (collisionBox == null)
        {
            collisionBox = gameObject.AddComponent<BoxCollider2D>();
        }

        SpriteRenderer carSprite = GetComponent<SpriteRenderer>();

        if (carSprite != null && carSprite.sprite != null)
        {
            collisionBox.size = carSprite.sprite.bounds.size;
            collisionBox.offset = carSprite.sprite.bounds.center;
        }

        collisionBox.isTrigger = true;
    }

    private void Update()
    {
        if (respawning)
        {
            return;
        }

        if (targetCamera == null)
        {
            targetCamera = Camera.main;
        }

        if (affectedByPlayerSpeed && player == null)
        {
            player = FindFirstObjectByType<PlayerLaneController>();
        }

        if (targetCamera == null ||
            (Mathf.Approximately(carSpeed, 0f) &&
             Mathf.Approximately(currentAppliedSpeed, 0f)))
        {
            return;
        }

        float targetSpeed = carSpeed * GetPlayerSpeedFactor();
        bool speedingUp =
            Mathf.Abs(targetSpeed) > Mathf.Abs(currentAppliedSpeed);
        float speedChangeRate = speedingUp ? acceleration : deceleration;

        currentAppliedSpeed = Mathf.MoveTowards(
            currentAppliedSpeed,
            targetSpeed,
            speedChangeRate * Time.deltaTime);

        transform.Translate(
            currentAppliedSpeed * Time.deltaTime,
            0f,
            0f,
            Space.World);

        if (useFixedLoopPoints)
        {
            WrapAtFixedPoints();
            return;
        }

        WrapAtScreenEdge();
    }

    private float GetPlayerSpeedFactor()
    {
        if (!affectedByPlayerSpeed || player == null)
        {
            return 1f;
        }

        float playerMultiplier = Mathf.Max(0.01f, player.SpeedMultiplier);

        if (!oppositePlayerSpeedResponse)
        {
            // Slow / average: speed up and slow down with the player.
            return playerMultiplier;
        }

        // Fast cars: ease off a little when the player accelerates.
        float fullOpposite = 1f / playerMultiplier;
        return Mathf.Lerp(1f, fullOpposite, oppositeResponseStrength);
    }

    public void RespawnAtBeginning(float respawnDelay)
    {
        if (!respawning)
        {
            StartCoroutine(RespawnRoutine(respawnDelay));
        }
    }

    public void ExitScreenAfterCrash(float respawnDelay)
    {
        if (!respawning)
        {
            StartCoroutine(CrashExitRoutine(respawnDelay));
        }
    }

    private IEnumerator CrashExitRoutine(float respawnDelay)
    {
        respawning = true;

        if (targetCamera == null)
        {
            targetCamera = Camera.main;
        }

        if (targetCamera != null)
        {
            float screenLeft = GetScreenEdgeX(0f);
            Bounds bounds = GetWorldBounds();
            float shift =
                (screenLeft - offscreenPadding) - bounds.max.x;
            transform.Translate(shift, 0f, 0f, Space.World);
        }

        SetCarVisible(false);

        if (respawnDelay > 0f)
        {
            yield return new WaitForSeconds(respawnDelay);
        }

        Vector3 position = transform.position;
        position.x = carSpeed >= 0f ? leftLoopX : rightLoopX;
        transform.position = position;

        SetCarVisible(true);
        respawning = false;
    }

    private IEnumerator RespawnRoutine(float respawnDelay)
    {
        respawning = true;
        SetCarVisible(false);

        if (respawnDelay > 0f)
        {
            yield return new WaitForSeconds(respawnDelay);
        }

        Vector3 position = transform.position;
        position.x = carSpeed >= 0f ? leftLoopX : rightLoopX;
        transform.position = position;

        SetCarVisible(true);
        respawning = false;
    }

    private void SetCarVisible(bool isVisible)
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);

        for (int i = 0; i < renderers.Length; i++)
        {
            renderers[i].enabled = isVisible;
        }

        Collider2D[] colliders = GetComponentsInChildren<Collider2D>(true);

        for (int i = 0; i < colliders.Length; i++)
        {
            colliders[i].enabled = isVisible;
        }
    }

    private void WrapAtFixedPoints()
    {
        float loopWidth = rightLoopX - leftLoopX;

        if (loopWidth <= 0f)
        {
            return;
        }

        Vector3 position = transform.position;

        if (carSpeed < 0f && position.x <= leftLoopX)
        {
            if (!loopMovement)
            {
                Destroy(gameObject);
                return;
            }

            position.x += loopWidth;
        }
        else if (carSpeed > 0f && position.x >= rightLoopX)
        {
            if (!loopMovement)
            {
                Destroy(gameObject);
                return;
            }

            position.x -= loopWidth;
        }

        transform.position = position;
    }

    private void WrapAtScreenEdge()
    {
        float screenLeft = GetScreenEdgeX(0f);
        float screenRight = GetScreenEdgeX(1f);

        // Fast contains two matching car sprites. Moving the prefab by the
        // distance between them swaps the copies without a visible jump.
        if (repeatedSpriteSpacing > 0f)
        {
            if (carSpeed > 0f &&
                leftmostRenderer.bounds.min.x > screenRight + offscreenPadding)
            {
                transform.Translate(-repeatedSpriteSpacing, 0f, 0f, Space.World);
            }
            else if (carSpeed < 0f &&
                     rightmostRenderer.bounds.max.x < screenLeft - offscreenPadding)
            {
                transform.Translate(repeatedSpriteSpacing, 0f, 0f, Space.World);
            }

            return;
        }

        Bounds bounds = GetWorldBounds();

        if (carSpeed > 0f && bounds.min.x > screenRight + offscreenPadding)
        {
            float shift = (screenLeft - offscreenPadding) - bounds.max.x;
            transform.Translate(shift, 0f, 0f, Space.World);
        }
        else if (carSpeed < 0f && bounds.max.x < screenLeft - offscreenPadding)
        {
            float shift = (screenRight + offscreenPadding) - bounds.min.x;
            transform.Translate(shift, 0f, 0f, Space.World);
        }
    }

    private float GetScreenEdgeX(float viewportX)
    {
        float distanceFromCamera =
            Mathf.Abs(transform.position.z - targetCamera.transform.position.z);

        return targetCamera.ViewportToWorldPoint(
            new Vector3(viewportX, 0.5f, distanceFromCamera)).x;
    }

    private Bounds GetWorldBounds()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>();

        if (renderers.Length == 0)
        {
            return new Bounds(transform.position, Vector3.zero);
        }

        Bounds bounds = renderers[0].bounds;

        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        return bounds;
    }

    private void CacheRepeatedSprites()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>();

        if (renderers.Length < 2)
        {
            return;
        }

        leftmostRenderer = renderers[0];
        rightmostRenderer = renderers[0];

        for (int i = 1; i < renderers.Length; i++)
        {
            if (renderers[i].bounds.center.x < leftmostRenderer.bounds.center.x)
            {
                leftmostRenderer = renderers[i];
            }

            if (renderers[i].bounds.center.x > rightmostRenderer.bounds.center.x)
            {
                rightmostRenderer = renderers[i];
            }
        }

        repeatedSpriteSpacing =
            rightmostRenderer.bounds.center.x - leftmostRenderer.bounds.center.x;
    }
}
