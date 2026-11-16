using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Moves the two Lane_Dividers objects along the X-axis and alternates them
/// offscreen to create a seamless passing-road illusion.
/// </summary>
[DisallowMultipleComponent]
public sealed class DividerLoopScroller : MonoBehaviour
{
    [SerializeField, Min(0f)] private float scrollSpeed = 2f;
    [SerializeField, Min(0f)] private float offscreenPadding = 0.1f;
    [SerializeField] private Camera targetCamera;
    [SerializeField] private PlayerLaneController player;

    private readonly List<Transform> dividerTiles = new List<Transform>(2);
    private float gapBetweenTiles;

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

        FindDividerTiles();
        ArrangeTilesForRightwardMovement();
    }

    private void Update()
    {
        if (dividerTiles.Count != 2)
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

        for (int i = 0; i < dividerTiles.Count; i++)
        {
            dividerTiles[i].Translate(movement, 0f, 0f, Space.World);
        }

        WrapOffscreenTiles();
    }

    private void FindDividerTiles()
    {
        dividerTiles.Clear();

        GameObject[] roots =
            SceneManager.GetActiveScene().GetRootGameObjects();

        for (int i = 0; i < roots.Length; i++)
        {
            GameObject root = roots[i];

            if (root.name.Equals("Lane_Dividers", StringComparison.Ordinal) ||
                root.name.StartsWith(
                    "Lane_Dividers (",
                    StringComparison.Ordinal))
            {
                dividerTiles.Add(root.transform);
            }
        }

        dividerTiles.Sort(
            (first, second) =>
                first.position.x.CompareTo(second.position.x));
    }

    private void ArrangeTilesForRightwardMovement()
    {
        if (dividerTiles.Count != 2)
        {
            return;
        }

        Transform leftTile = dividerTiles[0];
        Transform rightTile = dividerTiles[1];
        Bounds leftBounds = GetWorldBounds(leftTile);
        Bounds rightBounds = GetWorldBounds(rightTile);

        gapBetweenTiles = Mathf.Max(0f, rightBounds.min.x - leftBounds.max.x);

        // The road moves right, so the second tile begins to the left of the
        // first. Only its X position changes; its scale and dimensions remain.
        float targetRightEdge = leftBounds.min.x - gapBetweenTiles;
        float shift = targetRightEdge - rightBounds.max.x;
        rightTile.Translate(shift, 0f, 0f, Space.World);

        dividerTiles.Sort(
            (first, second) =>
                first.position.x.CompareTo(second.position.x));
    }

    private void WrapOffscreenTiles()
    {
        float screenRight = GetScreenRightEdge();

        for (int pass = 0; pass < dividerTiles.Count; pass++)
        {
            Transform tileToWrap = null;
            Transform otherTile = null;

            for (int i = 0; i < dividerTiles.Count; i++)
            {
                Transform tile = dividerTiles[i];

                if (GetWorldBounds(tile).min.x >
                    screenRight + offscreenPadding)
                {
                    tileToWrap = tile;
                    otherTile = dividerTiles[1 - i];
                    break;
                }
            }

            if (tileToWrap == null)
            {
                break;
            }

            Bounds wrappingBounds = GetWorldBounds(tileToWrap);
            Bounds otherBounds = GetWorldBounds(otherTile);
            float targetRightEdge = otherBounds.min.x - gapBetweenTiles;
            float shift = targetRightEdge - wrappingBounds.max.x;
            tileToWrap.Translate(shift, 0f, 0f, Space.World);
        }
    }

    private float GetScreenRightEdge()
    {
        float distanceFromCamera = Mathf.Abs(
            transform.position.z - targetCamera.transform.position.z);

        return targetCamera.ViewportToWorldPoint(
            new Vector3(1f, 0.5f, distanceFromCamera)).x;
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
