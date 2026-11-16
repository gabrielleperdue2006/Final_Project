using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Moves each row of lane-divider segments to the right and wraps each segment
/// to the left of its row after it has moved completely off screen.
/// </summary>
[DisallowMultipleComponent]
public sealed class DividerLoopScroller : MonoBehaviour
{
    [SerializeField, Min(0f)] private float scrollSpeed = 2f;
    [SerializeField, Min(0f)] private float dividerGap = 0f;
    [SerializeField, Min(0f)] private float offscreenPadding = 0.1f;
    [SerializeField] private Camera targetCamera;
    [SerializeField] private PlayerLaneController player;

    private readonly List<List<Transform>> dividerRows =
        new List<List<Transform>>();

    private void Awake()
    {
        if (targetCamera == null)
        {
            targetCamera = Camera.main;
        }

        if (player == null)
        {
            player = FindFirstObjectByType<PlayerLaneController>();
        }

        RefreshDividers();
    }

    private void OnTransformChildrenChanged()
    {
        RefreshDividers();
    }

    private void Update()
    {
        if (targetCamera == null)
        {
            targetCamera = Camera.main;
        }

        if (player == null)
        {
            player = FindFirstObjectByType<PlayerLaneController>();
        }

        if (targetCamera == null || dividerRows.Count == 0)
        {
            return;
        }

        float speedMultiplier = player != null ? player.SpeedMultiplier : 1f;
        float movement = scrollSpeed * speedMultiplier * Time.deltaTime;

        for (int rowIndex = 0; rowIndex < dividerRows.Count; rowIndex++)
        {
            List<Transform> row = dividerRows[rowIndex];

            for (int dividerIndex = 0; dividerIndex < row.Count; dividerIndex++)
            {
                Transform divider = row[dividerIndex];

                if (divider != null && divider.gameObject.activeInHierarchy)
                {
                    divider.Translate(movement, 0f, 0f, Space.World);
                }
            }

            WrapRow(row);
        }
    }

    private void RefreshDividers()
    {
        dividerRows.Clear();

        for (int rowIndex = 0; rowIndex < transform.childCount; rowIndex++)
        {
            Transform rowTransform = transform.GetChild(rowIndex);
            List<Transform> row = new List<Transform>();

            for (int childIndex = 0;
                 childIndex < rowTransform.childCount;
                 childIndex++)
            {
                Transform divider = rowTransform.GetChild(childIndex);

                if (divider.GetComponentInChildren<Renderer>() != null)
                {
                    row.Add(divider);
                }
            }

            if (row.Count > 0)
            {
                dividerRows.Add(row);
            }
        }
    }

    private void WrapRow(List<Transform> row)
    {
        float screenRight = GetScreenEdgeX(1f);
        float screenLeft = GetScreenEdgeX(0f);

        // Repeat in case a frame hitch carries multiple segments off screen.
        for (int pass = 0; pass < row.Count; pass++)
        {
            Transform dividerToWrap = null;
            Bounds wrappingBounds = default;
            float furthestRight = float.NegativeInfinity;

            for (int i = 0; i < row.Count; i++)
            {
                Transform divider = row[i];

                if (divider == null || !divider.gameObject.activeInHierarchy)
                {
                    continue;
                }

                Bounds bounds = GetWorldBounds(divider);

                if (bounds.min.x > screenRight + offscreenPadding &&
                    bounds.min.x > furthestRight)
                {
                    dividerToWrap = divider;
                    wrappingBounds = bounds;
                    furthestRight = bounds.min.x;
                }
            }

            if (dividerToWrap == null)
            {
                break;
            }

            float leftmostEdge = float.PositiveInfinity;

            for (int i = 0; i < row.Count; i++)
            {
                Transform other = row[i];

                if (other == null ||
                    other == dividerToWrap ||
                    !other.gameObject.activeInHierarchy)
                {
                    continue;
                }

                leftmostEdge = Mathf.Min(
                    leftmostEdge,
                    GetWorldBounds(other).min.x);
            }

            float newRightEdge = float.IsPositiveInfinity(leftmostEdge)
                ? screenLeft - offscreenPadding
                : leftmostEdge - dividerGap;

            float shift = newRightEdge - wrappingBounds.max.x;
            dividerToWrap.Translate(shift, 0f, 0f, Space.World);
        }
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
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>();

        if (renderers.Length == 0)
        {
            return new Bounds(target.position, Vector3.zero);
        }

        Bounds bounds = renderers[0].bounds;

        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        return bounds;
    }
}
