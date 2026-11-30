using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shows the player car speed. The bar rises gradually as the car speeds up
/// and drops one step each time the player slows down.
/// </summary>
[DisallowMultipleComponent]
public sealed class SpeedMeter : MonoBehaviour
{
    [Tooltip("How quickly the meter catches up while the car is speeding up.")]
    [Min(0f)] public float riseSpeed = 3.5f;

    private Image fill;
    private TMP_Text label;
    private PlayerLaneController player;
    private float displayedSpeed;

    private void Awake()
    {
        BuildMeter();
    }

    private void Start()
    {
        player = FindFirstObjectByType<PlayerLaneController>();

        if (player != null)
        {
            displayedSpeed = player.CurrentSpeed;
            RefreshMeter();
        }
    }

    private void Update()
    {
        if (player == null)
        {
            player = FindFirstObjectByType<PlayerLaneController>();

            if (player == null)
            {
                return;
            }

            displayedSpeed = player.CurrentSpeed;
        }

        float actualSpeed = player.CurrentSpeed;

        if (actualSpeed > displayedSpeed)
        {
            float climbRate = riseSpeed > 0f ? riseSpeed : player.acceleration;
            displayedSpeed = Mathf.MoveTowards(
                displayedSpeed,
                actualSpeed,
                climbRate * Time.deltaTime);
        }
        else
        {
            displayedSpeed = actualSpeed;
        }

        RefreshMeter();
    }

    private void RefreshMeter()
    {
        if (player == null)
        {
            return;
        }

        float speedSpan = Mathf.Max(0.01f, player.boostedSpeed - player.slowedSpeed);
        float fillAmount = Mathf.Clamp01(
            (displayedSpeed - player.slowedSpeed) / speedSpan);

        if (fill != null)
        {
            fill.fillAmount = fillAmount;
        }

        if (label != null)
        {
            label.text = "Speed: " + displayedSpeed.ToString("0.0");
        }
    }

    private void BuildMeter()
    {
        GameObject canvasObject = new GameObject(
            "Speed Display",
            typeof(RectTransform));
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;

        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(800f, 600f);

        canvasObject.AddComponent<GraphicRaycaster>();

        Image background = CreatePanel(
            "Speed Bar",
            canvasObject.transform,
            new Color(0.12f, 0.12f, 0.12f, 0.85f));
        RectTransform backgroundRect = background.rectTransform;
        backgroundRect.anchorMin = new Vector2(0f, 1f);
        backgroundRect.anchorMax = new Vector2(0f, 1f);
        backgroundRect.pivot = new Vector2(0f, 1f);
        backgroundRect.anchoredPosition = new Vector2(24f, -72f);
        backgroundRect.sizeDelta = new Vector2(220f, 28f);

        fill = CreatePanel(
            "Fill",
            background.transform,
            new Color(0.25f, 0.85f, 0.35f, 1f));
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = (int)Image.OriginHorizontal.Left;
        fill.fillAmount = 0f;
        RectTransform fillRect = fill.rectTransform;
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = new Vector2(3f, 3f);
        fillRect.offsetMax = new Vector2(-3f, -3f);

        GameObject labelObject = new GameObject(
            "Speed Label",
            typeof(RectTransform));
        labelObject.transform.SetParent(canvasObject.transform, false);
        label = labelObject.AddComponent<TextMeshProUGUI>();
        label.fontSize = 28f;
        label.alignment = TextAlignmentOptions.Left;
        label.color = Color.white;
        label.raycastTarget = false;
        label.text = "Speed";
        CopyExistingFont(label);

        RectTransform labelRect = label.rectTransform;
        labelRect.anchorMin = new Vector2(0f, 1f);
        labelRect.anchorMax = new Vector2(0f, 1f);
        labelRect.pivot = new Vector2(0f, 1f);
        labelRect.anchoredPosition = new Vector2(24f, -28f);
        labelRect.sizeDelta = new Vector2(220f, 40f);
    }

    private static Image CreatePanel(string name, Transform parent, Color color)
    {
        GameObject panelObject = new GameObject(name, typeof(RectTransform));
        panelObject.transform.SetParent(parent, false);

        Image image = panelObject.AddComponent<Image>();
        image.sprite = Resources.GetBuiltinResource<Sprite>("UI/Skin/UISprite.psd");
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static void CopyExistingFont(TMP_Text target)
    {
        TMP_Text[] labels = FindObjectsByType<TMP_Text>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < labels.Length; i++)
        {
            if (labels[i] != target && labels[i].font != null)
            {
                target.font = labels[i].font;
                return;
            }
        }
    }
}
