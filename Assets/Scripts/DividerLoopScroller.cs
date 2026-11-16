using UnityEngine;

/// <summary>
/// Moves two matching road dividers along the X-axis and wraps them seamlessly.
/// </summary>
[DisallowMultipleComponent]
public sealed class DividerLoopScroller : MonoBehaviour
{
    [SerializeField] private Transform divider;
    [SerializeField, Min(0f)] private float scrollSpeed = 2f;
    [SerializeField] private Camera targetCamera;
    [SerializeField] private PlayerLaneController player;

    private Transform secondDivider;

    private void Awake()
    {
        if (divider == null)
        {
            divider = transform.Find("Square");
        }

        if (targetCamera == null)
        {
            targetCamera = Camera.main;
        }

        if (player == null)
        {
            player = FindFirstObjectByType<PlayerLaneController>();
        }

        CreateSecondDivider();
    }

    private void Update()
    {
        if (divider == null || secondDivider == null)
        {
            return;
        }

        if (targetCamera == null)
        {
            targetCamera = Camera.main;
        }

        if (player == null)
        {
            player = FindFirstObjectByType<PlayerLaneController>();
        }

        float speedMultiplier = player != null ? player.SpeedMultiplier : 1f;
        float movement = scrollSpeed * speedMultiplier * Time.deltaTime;

        divider.Translate(movement, 0f, 0f, Space.World);
        secondDivider.Translate(movement, 0f, 0f, Space.World);

        WrapDivider(divider, secondDivider);
        WrapDivider(secondDivider, divider);
    }

    private void CreateSecondDivider()
    {
        if (divider == null)
        {
            return;
        }

        GameObject duplicate = Instantiate(divider.gameObject, divider.parent);
        duplicate.name = divider.name + " Loop";
        secondDivider = duplicate.transform;

        Bounds firstBounds = GetWorldBounds(divider);
        Bounds secondBounds = GetWorldBounds(secondDivider);
        float shift = firstBounds.min.x - secondBounds.max.x;
        secondDivider.Translate(shift, 0f, 0f, Space.World);
    }

    private void WrapDivider(Transform dividerToWrap, Transform otherDivider)
    {
        if (targetCamera == null)
        {
            return;
        }

        Bounds wrappingBounds = GetWorldBounds(dividerToWrap);
        float screenRight = GetScreenEdgeX(1f);

        if (wrappingBounds.min.x <= screenRight)
        {
            return;
        }

        Bounds otherBounds = GetWorldBounds(otherDivider);
        float shift = otherBounds.min.x - wrappingBounds.max.x;
        dividerToWrap.Translate(shift, 0f, 0f, Space.World);
    }

    private float GetScreenEdgeX(float viewportX)
    {
        float distanceFromCamera =
            Mathf.Abs(transform.position.z - targetCamera.transform.position.z);

        return targetCamera.ViewportToWorldPoint(
            new Vector3(viewportX, 0.5f, distanceFromCamera)).x;
    }

    private static Bounds GetWorldBounds(Transform target)
    {
        Renderer targetRenderer = target.GetComponent<Renderer>();

        return targetRenderer != null
            ? targetRenderer.bounds
            : new Bounds(target.position, Vector3.zero);
    }
}
