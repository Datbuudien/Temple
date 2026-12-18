using System.Collections.Generic;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

// Dung chu thich nut cho ca 2 tay cam: moi nhan co duong ke chi thang vao nut that tren model va di theo tay.
// Khong GraphicRaycaster: tia laser xuyen qua. Chay lai = dung lai (xoa ban cu), khong sinh trung.
// Keo object Callout_xx trong scene de doi cho nhan, duong ke tu noi theo
public static class ControllerHintBuilder
{
    public const string LEFT_CONTROLLER_NAME = "Left Controller";

    private const string RIGHT_CONTROLLER_NAME = "Right Controller";
    private const string GROUP_NAME = "ControllerHints";
    private const string UNDO_NAME = "Build Controller Hints";
    private const string LINE_MATERIAL_RESOURCE = "Sprites-Default.mat";

    // 1 px canvas = 0.4 mm: nhan 1 dong cao ~2.8 cm, doc ro o tam tay
    private const float CANVAS_SCALE = 0.0004f;
    private const float LABEL_WIDTH = 340f;
    private const float LINE_HEIGHT = 50f;
    private const float LABEL_PADDING = 10f;
    private const float FONT_SIZE = 28f;
    private const float LINE_WIDTH = 0.0015f;
    private const int LINE_CAP_VERTICES = 2;
    // Ve sau duong ke: nen nhan che doan ke chay vao giua chu
    private const int SORTING_ORDER = 32000;
    private static readonly Color BACKGROUND_COLOR = new Color(0.05f, 0.07f, 0.1f, 0.85f);

    // Vi tri, kich thuoc giong het Test_3D (rieng dong Y Map nguoi dung yeu cau them, 17/12/2026).
    // Chu tieng Viet: nguoi dung yeu cau chuyen huong dan sang tieng Viet (18/12/2026).
    // Offset tinh trong khung tay cam (x phai, y len, z huong tay chi), don vi m.
    // Model 2 tay dung chung: nut X / Y cua tay trai co ten Button_A / Button_B
    private static readonly CalloutSpec[] RIGHT_CALLOUTS =
    {
        new CalloutSpec("ThumbStick", "<b>Đẩy lên</b>  Dịch chuyển\n<b>Xoay</b>  Chọn hướng", new Vector3(-0.08f, 0.06f, 0.01f)),
        new CalloutSpec("Button_A", "<b>A</b>  Menu", new Vector3(0.08f, 0.05f, -0.01f)),
        new CalloutSpec("Trigger", "<b>Cò</b>  Bấm nút", new Vector3(0.08f, -0.03f, 0.06f)),
    };

    // Den pin chuyen tu nut X sang co (nguoi dung yeu cau, 18/12/2026): nhan dat doi xung voi nhan co cua tay phai
    private static readonly CalloutSpec[] LEFT_CALLOUTS =
    {
        new CalloutSpec("Trigger", "<b>Cò</b>  Đèn pin", new Vector3(-0.08f, -0.03f, 0.06f)),
        new CalloutSpec("Button_B", "<b>Y</b>  Bản đồ", new Vector3(-0.08f, 0.09f, -0.01f)),
    };

    private readonly struct CalloutSpec
    {
        public readonly string PartName;
        public readonly string Text;
        public readonly Vector3 Offset;

        public CalloutSpec(string partName, string text, Vector3 offset)
        {
            PartName = partName;
            Text = text;
            Offset = offset;
        }
    }

    public static string Build(XROrigin rig, VrMenuPanel menuPanel)
    {
        List<string> missing = new List<string>();
        List<ControllerHintPanel> panels = new List<ControllerHintPanel>();
        int count = BuildGroup(rig, RIGHT_CONTROLLER_NAME, RIGHT_CALLOUTS, menuPanel, missing, panels)
            + BuildGroup(rig, LEFT_CONTROLLER_NAME, LEFT_CALLOUTS, menuPanel, missing, panels);
        AssignToTutorial(rig, panels);
        string note = missing.Count > 0 ? $" Skipped, not found: {string.Join(", ", missing)}." : string.Empty;
        return $"{count} labels on both controllers.{note}";
    }

    public static Transform FindDeep(Transform root, string objectName)
    {
        if (root.name == objectName)
        {
            return root;
        }

        foreach (Transform child in root)
        {
            Transform found = FindDeep(child, objectName);
            if (found != null)
            {
                return found;
            }
        }

        return null;
    }

    public static void DestroyChild(Transform parent, string childName)
    {
        Transform child = parent.Find(childName);
        if (child != null)
        {
            Undo.DestroyObjectImmediate(child.gameObject);
        }
    }

    // Buoc "gio 2 tay cam len" cua bang huong dan doi theo cac nhom nay; Build Minimap cung dung lai chu thich nen gan lai o day
    private static void AssignToTutorial(XROrigin rig, List<ControllerHintPanel> panels)
    {
        TutorialPanel tutorial = TempleTourSetupMenu.FindInScene<TutorialPanel>(rig.gameObject.scene);
        if (tutorial == null)
        {
            return;
        }

        SerializedObject serialized = new SerializedObject(tutorial);
        AmbienceSetupMenu.AssignArray(serialized, "hintPanels", panels);
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static int BuildGroup(XROrigin rig, string handName, CalloutSpec[] specs, VrMenuPanel menuPanel, List<string> missing, List<ControllerHintPanel> panels)
    {
        Transform hand = FindDeep(rig.transform, handName);
        if (hand == null)
        {
            missing.Add(handName);
            return 0;
        }

        DestroyChild(hand, GROUP_NAME);
        GameObject group = new GameObject(GROUP_NAME, typeof(ControllerHintPanel));
        group.transform.SetParent(hand, false);
        Material lineMaterial = AssetDatabase.GetBuiltinExtraResource<Material>(LINE_MATERIAL_RESOURCE);
        List<ControllerCallout> callouts = new List<ControllerCallout>();
        foreach (CalloutSpec spec in specs)
        {
            Transform part = FindDeep(hand, spec.PartName);
            if (part == null)
            {
                missing.Add($"{handName}/{spec.PartName}");
                continue;
            }

            callouts.Add(CreateCallout(group.transform, hand, part, spec, rig.Camera, lineMaterial));
        }

        ControllerHintPanel hintPanel = group.GetComponent<ControllerHintPanel>();
        panels.Add(hintPanel);
        SerializedObject panel = new SerializedObject(hintPanel);
        panel.FindProperty("head").objectReferenceValue = rig.Camera.transform;
        panel.FindProperty("hand").objectReferenceValue = hand;
        panel.FindProperty("menuPanel").objectReferenceValue = menuPanel;
        // Minimap co the chua dung (Build Minimap chay sau): Build Minimap goi lai ham nay de gan
        panel.FindProperty("minimapPanel").objectReferenceValue = rig.GetComponentInChildren<MinimapPanel>(true);
        AmbienceSetupMenu.AssignArray(panel, "callouts", callouts);
        panel.ApplyModifiedPropertiesWithoutUndo();
        Undo.RegisterCreatedObjectUndo(group, UNDO_NAME);
        return callouts.Count;
    }

    private static ControllerCallout CreateCallout(Transform group, Transform hand, Transform part, CalloutSpec spec, Camera headCamera, Material lineMaterial)
    {
        int lineCount = spec.Text.Split('\n').Length;
        GameObject callout = new GameObject($"Callout_{spec.PartName}",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup), typeof(LineRenderer), typeof(ControllerCallout));
        callout.transform.SetParent(group, false);
        callout.transform.localPosition = hand.InverseTransformPoint(part.position) + spec.Offset;

        RectTransform rect = (RectTransform)callout.transform;
        rect.sizeDelta = new Vector2(LABEL_WIDTH, LINE_HEIGHT * lineCount + LABEL_PADDING * 2f);
        rect.localScale = Vector3.one * CANVAS_SCALE;

        Canvas canvas = callout.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = headCamera;
        canvas.sortingOrder = SORTING_ORDER;

        CanvasGroup labelGroup = callout.GetComponent<CanvasGroup>();
        labelGroup.alpha = 0f;
        labelGroup.interactable = false;
        labelGroup.blocksRaycasts = false;

        LineRenderer line = callout.GetComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.positionCount = 2;
        line.widthMultiplier = LINE_WIDTH;
        line.numCapVertices = LINE_CAP_VERTICES;
        line.sharedMaterial = lineMaterial;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.enabled = false;

        CreateBackground(callout.transform);
        CreateText(callout.transform, spec.Text);

        ControllerCallout component = callout.GetComponent<ControllerCallout>();
        SerializedObject serialized = new SerializedObject(component);
        serialized.FindProperty("target").objectReferenceValue = part;
        serialized.FindProperty("line").objectReferenceValue = line;
        serialized.FindProperty("labelGroup").objectReferenceValue = labelGroup;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return component;
    }

    private static void CreateBackground(Transform parent)
    {
        GameObject background = new GameObject("Background", typeof(RectTransform), typeof(Image));
        background.transform.SetParent(parent, false);
        Stretch((RectTransform)background.transform, 0f);
        Image image = background.GetComponent<Image>();
        image.color = BACKGROUND_COLOR;
        image.raycastTarget = false;
    }

    private static void CreateText(Transform parent, string content)
    {
        GameObject textObject = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);
        Stretch((RectTransform)textObject.transform, LABEL_PADDING);
        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.text = content;
        text.fontSize = FONT_SIZE;
        text.color = Color.white;
        text.alignment = TextAlignmentOptions.Center;
        text.richText = true;
        text.raycastTarget = false;
    }

    private static void Stretch(RectTransform rect, float padding)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(padding, padding);
        rect.offsetMax = new Vector2(-padding, -padding);
    }
}
