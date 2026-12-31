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
    // Ten nut / thao tac trong khung "viec can lam" to vang cho mat bat ngay
    private const string KEY_OPEN = "<color=#FFD98A><b>";
    private const string KEY_CLOSE = "</b></color>";

    // 1 px = 1 mm: bang 0.76 x 0.48 m dat cach mat 1.3 m, chu 30 px ~ 3 cm doc thoai mai.
    // Bo cuc tu tren xuong: tien do, tieu de, giai thich ngan, khung viec can lam, 2 nut
    private const float CANVAS_SCALE = 0.001f;
    private const float CONTENT_WIDTH = 680f;
    private const float HEADER_Y = 196f;
    private const float STEP_X = -270f;
    private const float PROGRESS_X = 75f;
    private const float PROGRESS_RADIUS = 4f;
    private const float TITLE_Y = 140f;
    private const float BODY_Y = 50f;
    private const float ACTION_Y = -62f;
    private const float ACTION_RADIUS = 16f;
    private const float ACTION_MARK_X = -323f;
    private const float ACTION_MARK_RADIUS = 3f;
    private const float ACTION_TEXT_X = 4f;
    private const float BUTTON_Y = -164f;
    private const float SKIP_X = -240f;
    private const float NEXT_X = 110f;
    private const float STEP_FONT_SIZE = 24f;
    private const float TITLE_FONT_SIZE = 42f;
    private const float BODY_FONT_SIZE = 30f;
    private const float BODY_FONT_MIN = 24f;
    private const float ACTION_FONT_SIZE = 28f;
    private const float ACTION_FONT_MIN = 23f;
    private const float SKIP_FONT_SIZE = 28f;
    private const float NEXT_FONT_SIZE = 32f;

    private static readonly Vector2 PANEL_SIZE = new Vector2(760f, 476f);
    private static readonly Vector2 STEP_SIZE = new Vector2(140f, 32f);
    private static readonly Vector2 PROGRESS_SIZE = new Vector2(530f, 8f);
    private static readonly Vector2 TITLE_SIZE = new Vector2(CONTENT_WIDTH, 56f);
    private static readonly Vector2 BODY_SIZE = new Vector2(CONTENT_WIDTH, 108f);
    private static readonly Vector2 ACTION_SIZE = new Vector2(CONTENT_WIDTH, 84f);
    private static readonly Vector2 ACTION_MARK_SIZE = new Vector2(6f, 52f);
    private static readonly Vector2 ACTION_TEXT_SIZE = new Vector2(616f, 72f);
    private static readonly Vector2 SKIP_SIZE = new Vector2(200f, 76f);
    // Nut chinh to va sang nhat bang: khach nhin la biet bam vao dau
    private static readonly Vector2 NEXT_SIZE = new Vector2(460f, 76f);

    private readonly struct StepSpec
    {
        public readonly string Title;
        public readonly string Body;
        public readonly string Action;
        public readonly TutorialAction CompleteOn;
        public readonly string NextLabel;

        public StepSpec(string title, string body, string action, TutorialAction completeOn, string nextLabel)
        {
            Title = title;
            Body = body;
            Action = action;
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

        VrUiStyle.CreateFrame(canvasRect, PANEL_SIZE);
        VrUiStyle.CreateImage("Background", canvasRect, Vector2.zero, PANEL_SIZE, VrUiStyle.PANEL, VrUiStyle.PANEL_RADIUS);

        TMP_Text stepText = VrUiStyle.CreateText("StepText", canvasRect, new Vector2(STEP_X, HEADER_Y), STEP_SIZE,
            STEP_FONT_SIZE, VrUiStyle.TEXT_DIM, FontStyles.Normal, TextAlignmentOptions.Left);
        RectTransform progressFill = CreateProgressBar(canvasRect);
        TMP_Text titleText = VrUiStyle.CreateText("Title", canvasRect, new Vector2(0f, TITLE_Y), TITLE_SIZE,
            TITLE_FONT_SIZE, VrUiStyle.TITLE, FontStyles.Bold, TextAlignmentOptions.Left);
        TMP_Text bodyText = VrUiStyle.CreateText("Body", canvasRect, new Vector2(0f, BODY_Y), BODY_SIZE,
            BODY_FONT_SIZE, VrUiStyle.TEXT, FontStyles.Normal, TextAlignmentOptions.TopLeft);
        VrUiStyle.SetAutoSize(bodyText, BODY_FONT_MIN, BODY_FONT_SIZE);
        TMP_Text actionText = CreateActionBox(canvasRect);

        Button skip = VrUiStyle.CreateButton("Skip", TEXT_SKIP, canvasRect, new Vector2(SKIP_X, BUTTON_Y), SKIP_SIZE,
            VrUiStyle.BUTTON, VrUiStyle.BUTTON_HOVER, VrUiStyle.BUTTON_PRESSED, VrUiStyle.TEXT, SKIP_FONT_SIZE, FontStyles.Normal, out TMP_Text _);
        Button next = VrUiStyle.CreateButton("Next", TEXT_NEXT, canvasRect, new Vector2(NEXT_X, BUTTON_Y), NEXT_SIZE,
            VrUiStyle.GOLD, VrUiStyle.GOLD_HOVER, Color.white, VrUiStyle.TEXT_ON_GOLD, NEXT_FONT_SIZE, FontStyles.Bold, out TMP_Text nextLabel);

        SerializedObject serialized = new SerializedObject(panel);
        serialized.FindProperty("inputReader").objectReferenceValue = inputReader;
        serialized.FindProperty("menuPanel").objectReferenceValue = menuPanel;
        serialized.FindProperty("teleportationProvider").objectReferenceValue = provider;
        serialized.FindProperty("head").objectReferenceValue = rig.Camera.transform;
        serialized.FindProperty("panelRoot").objectReferenceValue = canvasObject;
        serialized.FindProperty("titleText").objectReferenceValue = titleText;
        serialized.FindProperty("bodyText").objectReferenceValue = bodyText;
        serialized.FindProperty("actionText").objectReferenceValue = actionText;
        serialized.FindProperty("stepText").objectReferenceValue = stepText;
        serialized.FindProperty("progressFill").objectReferenceValue = progressFill;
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

    // Moi buoc: 1 cau giai thich + 1 viec can lam. Bam Tiep theo luc nao cung duoc, lam dung viec thi bang tu qua buoc.
    // Chu tieng Viet (nguoi dung yeu cau 18/12/2026)
    private static StepSpec[] CreateSteps(string enterSignText, string exitSignText)
    {
        return new[]
        {
            // Gio tay cam chi la loi nhac (nguoi dung yeu cau 21/12/2026): bat gio dung goc moi cho qua thi qua kho
            new StepSpec("Chào mừng bạn đến Đền Mẫu",
                "Giơ 2 tay cầm lên trước mặt: tên từng nút hiện ngay trên tay cầm. Quên nút nào, chỉ cần nhìn lại tay cầm.",
                $"Trỏ tia vào nút {Key(TEXT_NEXT)} rồi {Key("bóp cò")}.",
                TutorialAction.PressNext, TEXT_NEXT),
            new StepSpec("Di chuyển",
                "Đẩy cần tay phải lên để hiện các bục dịch chuyển, xoay cần để chọn hướng nhìn.",
                $"{Key("Đẩy cần tay phải")}, ngắm vào một bục rồi {Key("thả ra")}.",
                TutorialAction.Teleport, TEXT_NEXT),
            new StepSpec("Menu",
                "Đổi buổi sáng / tối, nghe thuyết minh về đền và xem lại hướng dẫn này.",
                $"Bấm {Key("A")} (tay phải) để mở, bấm {Key("A")} lần nữa để đóng.",
                TutorialAction.OpenMenu, TEXT_NEXT),
            new StepSpec("Bản đồ",
                "Bản đồ hiện trên tay trái. Mũi tên vàng ở giữa là vị trí của bạn.",
                $"Bấm {Key("Y")} (tay trái) để mở hoặc đóng bản đồ.",
                TutorialAction.OpenMap, TEXT_NEXT),
            new StepSpec("Đèn pin",
                "Soi sáng những chỗ tối. Buổi tối đèn tự bật.",
                $"{Key("Bóp cò tay trái")} để bật hoặc tắt đèn pin.",
                TutorialAction.ToggleFlashlight, TEXT_NEXT),
            new StepSpec("Chúc bạn tham quan vui vẻ",
                $"Bước vào khu nào, tên khu đó sẽ hiện ngay trước mặt bạn. Xong bước này, thuyết minh về đền tự phát. Ra khỏi đền: biển <b>{exitSignText}</b>.",
                $"Vào đền: trỏ biển {Key(enterSignText)} rồi {Key("bóp cò")}.",
                TutorialAction.PressNext, TEXT_START),
        };
    }

    private static string Key(string text)
    {
        return $"{KEY_OPEN}{text}{KEY_CLOSE}";
    }

    private static void WriteSteps(SerializedProperty stepsProperty, StepSpec[] specs)
    {
        stepsProperty.arraySize = specs.Length;
        for (int i = 0; i < specs.Length; i++)
        {
            SerializedProperty element = stepsProperty.GetArrayElementAtIndex(i);
            element.FindPropertyRelative("title").stringValue = specs[i].Title;
            element.FindPropertyRelative("body").stringValue = specs[i].Body;
            element.FindPropertyRelative("action").stringValue = specs[i].Action;
            element.FindPropertyRelative("completeOn").enumValueIndex = (int)specs[i].CompleteOn;
            element.FindPropertyRelative("nextLabel").stringValue = specs[i].NextLabel;
        }
    }

    // Tra ve phan to vang: TutorialPanel keo anchorMax.x theo buoc
    private static RectTransform CreateProgressBar(RectTransform parent)
    {
        Image track = VrUiStyle.CreateImage("Progress", parent, new Vector2(PROGRESS_X, HEADER_Y), PROGRESS_SIZE, VrUiStyle.BUTTON, PROGRESS_RADIUS);
        track.raycastTarget = false;
        Image fill = VrUiStyle.CreateImage("Fill", track.rectTransform, Vector2.zero, Vector2.zero, VrUiStyle.GOLD, PROGRESS_RADIUS);
        fill.raycastTarget = false;
        fill.rectTransform.anchorMin = Vector2.zero;
        fill.rectTransform.anchorMax = Vector2.one;
        return fill.rectTransform;
    }

    private static TMP_Text CreateActionBox(RectTransform parent)
    {
        Image box = VrUiStyle.CreateImage("Action", parent, new Vector2(0f, ACTION_Y), ACTION_SIZE, VrUiStyle.BOX, ACTION_RADIUS);
        box.raycastTarget = false;
        Image mark = VrUiStyle.CreateImage("Mark", box.rectTransform, new Vector2(ACTION_MARK_X, 0f), ACTION_MARK_SIZE, VrUiStyle.GOLD, ACTION_MARK_RADIUS);
        mark.raycastTarget = false;
        TMP_Text text = VrUiStyle.CreateText("Text (TMP)", box.rectTransform, new Vector2(ACTION_TEXT_X, 0f), ACTION_TEXT_SIZE,
            ACTION_FONT_SIZE, VrUiStyle.TEXT, FontStyles.Normal, TextAlignmentOptions.Left);
        VrUiStyle.SetAutoSize(text, ACTION_FONT_MIN, ACTION_FONT_SIZE);
        return text;
    }
}
