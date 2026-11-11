using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Moves the direct children of the Buildings object to the right and wraps
/// each child to the left after it has moved completely off screen.
/// </summary>
[DisallowMultipleComponent]
public sealed class BuildingLoopScroller : MonoBehaviour
{
    [SerializeField, Min(0f)] private float scrollSpeed = 2f;
    [SerializeField, Min(0f)] private float buildingGap = 0f;
    [SerializeField, Min(0f)] private float offscreenPadding = 0.1f;
    [SerializeField] private Camera targetCamera;
    [SerializeField] private PlayerLaneController player;

    private readonly List<Transform> buildings = new List<Transform>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AddScrollerToBuildings()
    {
        GameObject buildingsParent = GameObject.Find("Buildings");

        if (buildingsParent != null &&
            buildingsParent.GetComponent<BuildingLoopScroller>() == null)
        {
            buildingsParent.AddComponent<BuildingLoopScroller>();
        }
    }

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

        RefreshBuildings();
    }

    private void OnTransformChildrenChanged()
    {
        RefreshBuildings();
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

        if (targetCamera == null || buildings.Count == 0)
        {
            return;
        }

        float speedMultiplier = player != null ? player.SpeedMultiplier : 1f;
        float movement = scrollSpeed * speedMultiplier * Time.deltaTime;

        for (int i = 0; i < buildings.Count; i++)
        {
            Transform building = buildings[i];

            if (building != null && building.gameObject.activeInHierarchy)
            {
                building.Translate(movement, 0f, 0f, Space.World);
            }
        }

        WrapBuildings();
    }

    private void RefreshBuildings()
    {
        buildings.Clear();

        for (int i = 0; i < transform.childCount; i++)
        {
            buildings.Add(transform.GetChild(i));
        }
    }

    private void WrapBuildings()
    {
        float screenRight = GetScreenEdgeX(1f);
        float screenLeft = GetScreenEdgeX(0f);

        // Process repeatedly in case a frame hitch moves more than one
        // building beyond the right edge at the same time.
        for (int pass = 0; pass < buildings.Count; pass++)
        {
            Transform buildingToWrap = null;
            Bounds wrappingBounds = default;
            float furthestRight = float.NegativeInfinity;

            for (int i = 0; i < buildings.Count; i++)
            {
                Transform building = buildings[i];

                if (building == null || !building.gameObject.activeInHierarchy)
                {
                    continue;
                }

                Bounds bounds = GetWorldBounds(building);

                if (bounds.min.x > screenRight + offscreenPadding &&
                    bounds.min.x > furthestRight)
                {
                    buildingToWrap = building;
                    wrappingBounds = bounds;
                    furthestRight = bounds.min.x;
                }
            }

            if (buildingToWrap == null)
            {
                break;
            }

            float leftmostEdge = float.PositiveInfinity;

            for (int i = 0; i < buildings.Count; i++)
            {
                Transform other = buildings[i];

                if (other == null ||
                    other == buildingToWrap ||
                    !other.gameObject.activeInHierarchy)
                {
                    continue;
                }

                leftmostEdge = Mathf.Min(leftmostEdge, GetWorldBounds(other).min.x);
            }

            float newRightEdge = float.IsPositiveInfinity(leftmostEdge)
                ? screenLeft - offscreenPadding
                : leftmostEdge - buildingGap;

            float shift = newRightEdge - wrappingBounds.max.x;
            buildingToWrap.Translate(shift, 0f, 0f, Space.World);
        }
    }

    private float GetScreenEdgeX(float viewportX)
    {
        float distanceFromCamera =
            Mathf.Abs(transform.position.z - targetCamera.transform.position.z);

        return targetCamera.ViewportToWorldPoint(
            new Vector3(viewportX, 0.5f, distanceFromCamera)).x;
    }

    private static Bounds GetWorldBounds(Transform building)
    {
        Renderer[] renderers = building.GetComponentsInChildren<Renderer>();

        if (renderers.Length == 0)
        {
            return new Bounds(building.position, Vector3.zero);
        }

        Bounds bounds = renderers[0].bounds;

        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        return bounds;
    }
}
