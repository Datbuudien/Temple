using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.UI;

// Dung bien qua khu dang nut UI (Canvas World Space): tia tay cam tro vao + bop co nhu bam nut menu.
// Nen trong suot (anh alpha 0 van nhan tia), chu xanh vien toi, tro vao thi chu sang vang
public static class PortalSignBuilder
{
    private const string BUTTON_NAME = "Button";
    private const string TEXT_NAME = "Text";
    private const string LAYER_UI = "UI";
    // TMP 3D nhan co chu voi 0.1 (TMP_Text orthographicMultiplier), UGUI thi khong: dung de giu nguyen do lon chu khi doi kieu bien
    private const float TMP_WORLD_FONT_FACTOR = 0.1f;
    // 1 px canvas = 1 mm
    private const float CANVAS_SCALE = 0.001f;
    // Vung bam rong hon chu 1 chut cho de trung (m)
    private const float HIT_PADDING = 0.15f;
    private const float COLOR_FADE = 0.08f;

    private static readonly Color NORMAL_COLOR = new Color(0.15f, 1f, 0.35f, 1f);
    private static readonly Color HOVER_COLOR = new Color(1f, 0.92f, 0.45f, 1f);
    private static readonly Color PRESSED_COLOR = Color.white;

    // Co chu quy ve don vi TMP 3D (TextMeshPro) cho ca bien cu (3D) lan bien moi (UGUI trong Canvas)
    public static float GetWorldFontSize(TMP_Text text)
    {
        if (text is TextMeshPro)
        {
            return text.fontSize;
        }

        return text.fontSize * text.transform.lossyScale.x / TMP_WORLD_FONT_FACTOR;
    }

    public static TemplePortalSign Create(Transform parent, string objectName, string label, float worldFontSize,
        Vector3 position, Quaternion rotation, Transform destination, TeleportationProvider provider, Camera eventCamera)
    {
        GameObject sign = new GameObject(objectName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(TrackedDeviceGraphicRaycaster));
        sign.transform.SetParent(parent, false);
        sign.transform.SetPositionAndRotation(position, rotation);
        sign.transform.localScale = Vector3.one * CANVAS_SCALE;
        Canvas canvas = sign.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = eventCamera;

        GameObject buttonObject = new GameObject(BUTTON_NAME, typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(sign.transform, false);
        Image hitArea = buttonObject.GetComponent<Image>();
        hitArea.color = Color.clear;
        // Khong ve anh trong suot (van nhan tia vi raycast khong xet alpha)
        hitArea.canvasRenderer.cullTransparentMesh = true;

        GameObject textObject = new GameObject(TEXT_NAME, typeof(RectTransform));
        textObject.transform.SetParent(buttonObject.transform, false);
        TextMeshProUGUI text = textObject.AddComponent<TextMeshProUGUI>();
        text.text = label;
        text.fontSize = worldFontSize * TMP_WORLD_FONT_FACTOR / CANVAS_SCALE;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        // Mau that nam trong ColorBlock cua nut (Color Tint nhan voi mau chu)
        text.color = Color.white;
        text.raycastTarget = false;
        text.fontSharedMaterial = TempleTourSetupMenu.LoadOrCreateSignMaterial(text.font);

        float padding = HIT_PADDING / CANVAS_SCALE;
        ((RectTransform)sign.transform).sizeDelta = text.GetPreferredValues(label) + Vector2.one * (padding * 2f);
        Stretch((RectTransform)buttonObject.transform);
        Stretch(text.rectTransform);

        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = text;
        ColorBlock colors = ColorBlock.defaultColorBlock;
        colors.normalColor = NORMAL_COLOR;
        // Sau khi bam EventSystem giu nut o trang thai Selected: de bang normal cho khong dinh mau vang
        colors.selectedColor = NORMAL_COLOR;
        colors.highlightedColor = HOVER_COLOR;
        colors.pressedColor = PRESSED_COLOR;
        colors.fadeDuration = COLOR_FADE;
        button.colors = colors;
        button.navigation = new Navigation { mode = Navigation.Mode.None };

        TemplePortalSign portal = sign.AddComponent<TemplePortalSign>();
        SerializedObject serialized = new SerializedObject(portal);
        serialized.FindProperty("button").objectReferenceValue = button;
        serialized.FindProperty("teleportationProvider").objectReferenceValue = provider;
        serialized.FindProperty("destination").objectReferenceValue = destination;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        int uiLayer = LayerMask.NameToLayer(LAYER_UI);
        foreach (Transform child in sign.GetComponentsInChildren<Transform>(true))
        {
            child.gameObject.layer = uiLayer;
        }

        return portal;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
