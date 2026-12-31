using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

// Dung menu nut A (Morning / Evening / Quit) trong scene va gan san moi tham chieu cho VrMenuPanel + InputReader
public static class VrMenuBuilder
{
    private const string UNDO_NAME = "Build VR Menu";
    private const string ROOT_NAME = "VrMenu";
    private const string CANVAS_NAME = "Canvas";
    private const string INPUT_ACTIONS_PATH = "Assets/_Denmau/Data/Input/PlayerControls.inputactions";
    private const string BUTTON_SPRITE = "UI/Skin/UISprite.psd";
    private const string LAYER_UI = "UI";
    private const string TEXT_MORNING = "Buổi sáng";
    private const string TEXT_EVENING = "Buổi tối";
    private const string TEXT_QUIT = "Thoát";
    private const float CANVAS_SCALE = 0.001f;
    private const float FONT_SIZE = 40f;
    private const float MORNING_Y = 125f;
    private const float EVENING_Y = 15f;
    private const float QUIT_Y = -125f;
    private static readonly Vector2 CANVAS_SIZE = new Vector2(460f, 400f);
    private static readonly Vector2 BUTTON_SIZE = new Vector2(380f, 90f);
    private static readonly Color BACKGROUND_COLOR = new Color(0.07f, 0.09f, 0.13f, 0.95f);

    public static string Build(TimeOfDayController timeOfDay, Camera head)
    {
        InputActionAsset actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(INPUT_ACTIONS_PATH);
        if (actions == null)
        {
            return $"input actions not found at {INPUT_ACTIONS_PATH}.";
        }

        GameObject root = new GameObject(ROOT_NAME);
        InputReader inputReader = root.AddComponent<InputReader>();
        VrMenuPanel panel = root.AddComponent<VrMenuPanel>();

        GameObject canvasObject = new GameObject(CANVAS_NAME, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(TrackedDeviceGraphicRaycaster));
        canvasObject.transform.SetParent(root.transform, false);
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = head;
        RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
        canvasRect.sizeDelta = CANVAS_SIZE;
        canvasRect.localScale = Vector3.one * CANVAS_SCALE;

        CreateImage("Background", canvasRect, CANVAS_SIZE, 0f, BACKGROUND_COLOR);
        Button morning = CreateButton(TEXT_MORNING, canvasRect, MORNING_Y);
        Button evening = CreateButton(TEXT_EVENING, canvasRect, EVENING_Y);
        Button quit = CreateButton(TEXT_QUIT, canvasRect, QUIT_Y);

        AssignReference(inputReader, "actions", actions);
        AssignReference(panel, "inputReader", inputReader);
        AssignReference(panel, "timeOfDay", timeOfDay);
        AssignReference(panel, "menuRoot", canvasObject);
        AssignReference(panel, "head", head.transform);
        AssignReference(panel, "morningButton", morning);
        AssignReference(panel, "eveningButton", evening);
        AssignReference(panel, "quitButton", quit);

        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            child.gameObject.layer = LayerMask.NameToLayer(LAYER_UI);
        }

        canvasObject.SetActive(false);
        Undo.RegisterCreatedObjectUndo(root, UNDO_NAME);
        return "created.";
    }

    public static void AssignReference(Object target, string propertyName, Object value)
    {
        SerializedObject serialized = new SerializedObject(target);
        serialized.FindProperty(propertyName).objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Button CreateButton(string label, RectTransform parent, float y)
    {
        Image image = CreateImage(label, parent, BUTTON_SIZE, y, Color.white);
        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;

        GameObject textObject = new GameObject("Text (TMP)", typeof(RectTransform));
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.SetParent(image.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;
        TextMeshProUGUI text = textObject.AddComponent<TextMeshProUGUI>();
        text.text = label;
        text.fontSize = FONT_SIZE;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        text.raycastTarget = false;
        return button;
    }

    private static Image CreateImage(string objectName, RectTransform parent, Vector2 size, float y, Color color)
    {
        GameObject imageObject = new GameObject(objectName, typeof(RectTransform));
        RectTransform rect = imageObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.sizeDelta = size;
        rect.anchoredPosition = new Vector2(0f, y);
        Image image = imageObject.AddComponent<Image>();
        image.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>(BUTTON_SPRITE);
        image.type = Image.Type.Sliced;
        image.color = color;
        return image;
    }
}
