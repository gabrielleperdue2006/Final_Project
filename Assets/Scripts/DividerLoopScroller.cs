using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Moves the existing lane-divider segments along the local X-axis and wraps
/// them to their original pattern. It never changes their scale or length.
/// </summary>
[DisallowMultipleComponent]
public sealed class DividerLoopScroller : MonoBehaviour
{
    [SerializeField, Min(0f)] private float scrollSpeed = 2f;
    [SerializeField] private PlayerLaneController player;

    private sealed class DividerRow
    {
        public readonly List<Transform> Dividers = new List<Transform>();
        public readonly List<Vector3> StartPositions = new List<Vector3>();
        public float LeftmostX;
        public float LoopDistance;
    }

    private readonly List<DividerRow> rows = new List<DividerRow>();
    private float distanceMoved;

    private void Awake()
    {
        if (player == null)
        {
            player = FindFirstObjectByType<PlayerLaneController>();
        }

        CacheDividerRows();
    }

    private void Update()
    {
        if (player == null)
        {
            player = FindFirstObjectByType<PlayerLaneController>();
        }

        float speedMultiplier = player != null ? player.SpeedMultiplier : 1f;
        distanceMoved += scrollSpeed * speedMultiplier * Time.deltaTime;

        for (int rowIndex = 0; rowIndex < rows.Count; rowIndex++)
        {
            MoveRow(rows[rowIndex]);
        }
    }

    private void CacheDividerRows()
    {
        rows.Clear();
        distanceMoved = 0f;

        for (int rowIndex = 0; rowIndex < transform.childCount; rowIndex++)
        {
            Transform rowTransform = transform.GetChild(rowIndex);
            DividerRow row = new DividerRow();

            for (int i = 0; i < rowTransform.childCount; i++)
            {
                Transform divider = rowTransform.GetChild(i);

                if (divider.GetComponent<Renderer>() == null)
                {
                    continue;
                }

                row.Dividers.Add(divider);
                row.StartPositions.Add(divider.localPosition);
            }

            if (row.Dividers.Count < 2)
            {
                continue;
            }

            row.StartPositions.Sort(
                (first, second) => first.x.CompareTo(second.x));
            row.Dividers.Sort(
                (first, second) =>
                    first.localPosition.x.CompareTo(second.localPosition.x));

            row.LeftmostX = row.StartPositions[0].x;
            float rightmostX = row.StartPositions[row.StartPositions.Count - 1].x;
            float spacing =
                (rightmostX - row.LeftmostX) / (row.StartPositions.Count - 1);
            row.LoopDistance = rightmostX - row.LeftmostX + spacing;

            if (row.LoopDistance > Mathf.Epsilon)
            {
                rows.Add(row);
            }
        }
    }

    private void MoveRow(DividerRow row)
    {
        float wrappedDistance = Mathf.Repeat(distanceMoved, row.LoopDistance);

        for (int i = 0; i < row.Dividers.Count; i++)
        {
            Transform divider = row.Dividers[i];

            if (divider == null)
            {
                continue;
            }

            Vector3 position = row.StartPositions[i];
            position.x = row.LeftmostX + Mathf.Repeat(
                position.x - row.LeftmostX + wrappedDistance,
                row.LoopDistance);
            divider.localPosition = position;
        }
    }
}
