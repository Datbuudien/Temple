using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.UI;

// Dung bang huong dan cho nguoi moi (TutorialPanel) + noi dung tung buoc. Chay lai = dung lai tu dau:
// chu sua tay trong Inspector se mat, muon doi lau dai thi sua hang so o day
public static class TutorialBuilder
{
    private const string ROOT_NAME = "Tutorial";
    private const string CANVAS_NAME = "Canvas";
    private const string UNDO_NAME = "Build Tutorial";
    private const string LAYER_UI = "UI";
    private const string TEXT_NEXT = "Tiếp theo";
    private const string TEXT_SKIP = "Bỏ qua";
    private const string TEXT_START = "Bắt đầu tham quan";

    // 1 px = 1 mm: bang 0.72 x 0.46 m dat cach mat 1.3 m, chu 28 px ~ 2.8 cm doc thoai mai
    private const float CANVAS_SCALE = 0.001f;
    private const float PADDING = 40f;
    private const float STEP_Y = 190f;
    private const float TITLE_Y = 135f;
    private const float BODY_Y = 0f;
    private const float BUTTON_Y = -175f;
    private const float BUTTON_X = 165f;
    private const float STEP_FONT_SIZE = 22f;
    private const float TITLE_FONT_SIZE = 44f;
    private const float BODY_FONT_SIZE = 28f;
    private const float BODY_FONT_MIN = 22f;
    private const float BUTTON_FONT_MIN = 22f;
    private const float BUTTON_FONT_SIZE = 32f;
    private const float COLOR_FADE = 0.05f;
    private const float STEP_HEIGHT = 36f;
    private const float TITLE_HEIGHT = 60f;
    private const float BODY_HEIGHT = 200f;

    private static readonly Vector2 PANEL_SIZE = new Vector2(720f, 460f);
    private static readonly Vector2 BUTTON_SIZE = new Vector2(280f, 72f);
    private static readonly Color BACKGROUND_COLOR = new Color(0.07f, 0.09f, 0.13f, 0.95f);
    private static readonly Color TITLE_COLOR = new Color(1f, 0.84f, 0.45f, 1f);
    private static readonly Color STEP_COLOR = new Color(0.65f, 0.7f, 0.78f, 1f);
    private static readonly Color NEXT_COLOR = new Color(0.2f, 0.55f, 0.9f, 1f);
    private static readonly Color NEXT_HOVER_COLOR = new Color(0.55f, 0.85f, 1f, 1f);
    private static readonly Color SKIP_COLOR = new Color(0.22f, 0.27f, 0.35f, 1f);
    private static readonly Color SKIP_HOVER_COLOR = new Color(0.45f, 0.52f, 0.62f, 1f);
    private static readonly Color PRESSED_COLOR = new Color(0.9f, 0.97f, 1f, 1f);

    private readonly struct StepSpec
    {
        public readonly string Title;
        public readonly string Body;
        public readonly TutorialAction CompleteOn;
        public readonly string NextLabel;

        public StepSpec(string title, string body, TutorialAction completeOn, string nextLabel)
        {
            Title = title;
            Body = body;
            CompleteOn = completeOn;
            NextLabel = nextLabel;
        }
    }

    public static TutorialPanel Build(Scene scene, XROrigin rig, InputReader inputReader, VrMenuPanel menuPanel,
        TeleportationProvider provider, string enterSignText, string exitSignText)
    {
        GameObject oldRoot = TempleTourSetupMenu.FindRoot(scene, ROOT_NAME);
        if (oldRoot != null)
        {
            Undo.DestroyObjectImmediate(oldRoot);
        }

        GameObject root = new GameObject(ROOT_NAME);
        SceneManager.MoveGameObjectToScene(root, scene);
        TutorialPanel panel = root.AddComponent<TutorialPanel>();

        GameObject canvasObject = new GameObject(CANVAS_NAME, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(TrackedDeviceGraphicRaycaster));
        canvasObject.transform.SetParent(root.transform, false);
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = rig.Camera;
        RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
        canvasRect.sizeDelta = PANEL_SIZE;
        canvasRect.localScale = Vector3.one * CANVAS_SCALE;

        VrMenuBuilder.CreateImage("Background", canvasRect, PANEL_SIZE, 0f, BACKGROUND_COLOR);
        float textWidth = PANEL_SIZE.x - PADDING * 2f;
        TMP_Text stepText = CreateText("StepText", canvasRect, new Vector2(textWidth, STEP_HEIGHT), STEP_Y, STEP_FONT_SIZE, STEP_COLOR, FontStyles.Normal);
        TMP_Text titleText = CreateText("Title", canvasRect, new Vector2(textWidth, TITLE_HEIGHT), TITLE_Y, TITLE_FONT_SIZE, TITLE_COLOR, FontStyles.Bold);
        TMP_Text bodyText = CreateText("Body", canvasRect, new Vector2(textWidth, BODY_HEIGHT), BODY_Y, BODY_FONT_SIZE, Color.white, FontStyles.Normal);
        bodyText.alignment = TextAlignmentOptions.Top;
        // Chu tieng Viet dai hon: buoc dai thi thu nho chu thay vi tran khoi bang
        SetAutoSize(bodyText, BODY_FONT_MIN, BODY_FONT_SIZE);
        Button skip = CreateButton("Skip", TEXT_SKIP, canvasRect, new Vector2(-BUTTON_X, BUTTON_Y), SKIP_COLOR, SKIP_HOVER_COLOR, out TMP_Text _);
        Button next = CreateButton("Next", TEXT_NEXT, canvasRect, new Vector2(BUTTON_X, BUTTON_Y), NEXT_COLOR, NEXT_HOVER_COLOR, out TMP_Text nextLabel);

        SerializedObject serialized = new SerializedObject(panel);
        serialized.FindProperty("inputReader").objectReferenceValue = inputReader;
        serialized.FindProperty("menuPanel").objectReferenceValue = menuPanel;
        serialized.FindProperty("teleportationProvider").objectReferenceValue = provider;
        serialized.FindProperty("head").objectReferenceValue = rig.Camera.transform;
        serialized.FindProperty("panelRoot").objectReferenceValue = canvasObject;
        serialized.FindProperty("titleText").objectReferenceValue = titleText;
        serialized.FindProperty("bodyText").objectReferenceValue = bodyText;
        serialized.FindProperty("stepText").objectReferenceValue = stepText;
        serialized.FindProperty("nextButton").objectReferenceValue = next;
        serialized.FindProperty("nextLabel").objectReferenceValue = nextLabel;
        serialized.FindProperty("skipButton").objectReferenceValue = skip;
        WriteSteps(serialized.FindProperty("steps"), CreateSteps(enterSignText, exitSignText));
        serialized.ApplyModifiedPropertiesWithoutUndo();

        int uiLayer = LayerMask.NameToLayer(LAYER_UI);
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            child.gameObject.layer = uiLayer;
        }

        // Bang chi hien khi chay (TutorialPanel.Start), tat san de khong che man hinh luc sua scene
        canvasObject.SetActive(false);
        Undo.RegisterCreatedObjectUndo(root, UNDO_NAME);
        return panel;
    }

    // Moi buoc day 1 thao tac, theo thu tu nguoi moi can: nhin thay chu thich nut truoc, roi bam nut, di lai, menu, ban do, den pin,
    // cuoi cung la cach vao den. Chu tieng Viet (nguoi dung yeu cau 18/12/2026)
    private static StepSpec[] CreateSteps(string enterSignText, string exitSignText)
    {
        return new[]
        {
            new StepSpec("Chào mừng bạn đến Đền Mẫu",
                "Hãy cầm cả 2 tay cầm và <b>giơ lên trước mặt</b>.\n"
                + "Chú thích các nút sẽ hiện ngay trên tay cầm. Quên nút nào thì chỉ cần nhìn vào tay cầm.",
                TutorialAction.ShowHints, TEXT_NEXT),
            new StepSpec("Bấm nút",
                "Trỏ <b>tay cầm phải</b> vào nút <b>Tiếp theo</b> bên dưới rồi <b>bóp cò</b>.\n\n"
                + "Các nút và biển chỉ dẫn trong đền đều bấm theo cách này.",
                TutorialAction.PressNext, TEXT_NEXT),
            new StepSpec("Di chuyển",
                "Đẩy <b>cần tay phải</b> lên: hiện đường cong và các bục dịch chuyển.\n"
                + "Ngắm vào một bục, xoay cần để chọn hướng nhìn rồi <b>thả cần</b> để tới đó.\n\n"
                + "Hãy thử ngay.",
                TutorialAction.Teleport, TEXT_NEXT),
            new StepSpec("Menu",
                "Bấm <b>A</b> trên tay phải để mở menu: đổi buổi sáng / tối, nghe thuyết minh, xem lại hướng dẫn.\n\n"
                + "Bấm <b>A</b> để mở, rồi bấm <b>A</b> lần nữa để đóng.",
                TutorialAction.OpenMenu, TEXT_NEXT),
            new StepSpec("Bản đồ",
                "Bấm <b>Y</b> trên tay trái để mở bản đồ. Mũi tên vàng ở giữa là vị trí của bạn.\n\n"
                + "Hãy bấm <b>Y</b> ngay.",
                TutorialAction.OpenMap, TEXT_NEXT),
            new StepSpec("Đèn pin",
                "<b>Bóp cò tay trái</b> để bật / tắt đèn pin. Buổi tối đèn tự bật.\n\n"
                + "Hãy bóp cò tay trái ngay.",
                TutorialAction.ToggleFlashlight, TEXT_NEXT),
            new StepSpec("Chúc bạn tham quan vui vẻ",
                $"Muốn vào đền chính: trỏ tay cầm vào biển xanh <b>{enterSignText}</b> rồi <b>bóp cò</b>.\n"
                + $"Trong đền, biển <b>{exitSignText}</b> đưa bạn ra ngoài sân.\n\n"
                + "Xem lại hướng dẫn: bấm <b>A</b> rồi chọn <b>Hướng dẫn</b>.",
                TutorialAction.PressNext, TEXT_START),
        };
    }

    private static void WriteSteps(SerializedProperty stepsProperty, StepSpec[] specs)
    {
        stepsProperty.arraySize = specs.Length;
        for (int i = 0; i < specs.Length; i++)
        {
            SerializedProperty element = stepsProperty.GetArrayElementAtIndex(i);
            element.FindPropertyRelative("title").stringValue = specs[i].Title;
            element.FindPropertyRelative("body").stringValue = specs[i].Body;
            element.FindPropertyRelative("completeOn").enumValueIndex = (int)specs[i].CompleteOn;
            element.FindPropertyRelative("nextLabel").stringValue = specs[i].NextLabel;
        }
    }

    private static TMP_Text CreateText(string objectName, RectTransform parent, Vector2 size, float y, float fontSize, Color color, FontStyles style)
    {
        GameObject textObject = new GameObject(objectName, typeof(RectTransform));
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.sizeDelta = size;
        rect.anchoredPosition = new Vector2(0f, y);
        TextMeshProUGUI text = textObject.AddComponent<TextMeshProUGUI>();
        text.fontSize = fontSize;
        text.color = color;
        text.fontStyle = style;
        text.alignment = TextAlignmentOptions.Center;
        text.richText = true;
        text.raycastTarget = false;
        return text;
    }

    // Mau dat san trong ColorBlock (anh trang): khong co script nao to mau nut cua bang huong dan luc chay
    private static Button CreateButton(string objectName, string label, RectTransform parent, Vector2 position,
        Color normal, Color hover, out TMP_Text labelText)
    {
        Image image = VrMenuBuilder.CreateImage(objectName, parent, BUTTON_SIZE, position.y, Color.white);
        image.rectTransform.anchoredPosition = position;
        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = ColorBlock.defaultColorBlock;
        colors.normalColor = normal;
        // Sau khi bam EventSystem giu nut o trang thai Selected: de bang normal cho khong dinh mau
        colors.selectedColor = normal;
        colors.highlightedColor = hover;
        colors.pressedColor = PRESSED_COLOR;
        colors.fadeDuration = COLOR_FADE;
        button.colors = colors;

        labelText = CreateText("Text (TMP)", image.rectTransform, BUTTON_SIZE, 0f, BUTTON_FONT_SIZE, Color.white, FontStyles.Bold);
        labelText.text = label;
        SetAutoSize(labelText, BUTTON_FONT_MIN, BUTTON_FONT_SIZE);
        return button;
    }

    private static void SetAutoSize(TMP_Text text, float minSize, float maxSize)
    {
        text.enableAutoSizing = true;
        text.fontSizeMin = minSize;
        text.fontSizeMax = maxSize;
    }
}
