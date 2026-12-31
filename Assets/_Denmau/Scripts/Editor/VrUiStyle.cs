using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Bo mau + anh bo goc dung chung cho bang huong dan va menu A: nen nau son mai, chu kem, nhan vang (hop khong khi den).
// Doi mau / do bo goc o day roi chay lai Setup Visitor Guide thi ca 2 bang doi theo
public static class VrUiStyle
{
    public const float PANEL_RADIUS = 32f;
    public const float BUTTON_RADIUS = 20f;

    private const string TEXTURE_FOLDER = "Assets/_Denmau/Textures/UI";
    private const string SPRITE_PATH = TEXTURE_FOLDER + "/T_UiRounded.png";
    private const int SPRITE_PIXELS = 96;
    private const float SPRITE_RADIUS = 40f;
    // Lon hon ban kinh 1 chut: phan keo gian nam han trong vung dac
    private const float SPRITE_BORDER = 44f;
    private const float SPRITE_PIXELS_PER_UNIT = 100f;
    private const float COLOR_FADE = 0.08f;
    private const string ON_TOP_IMAGE_SHADER = "DenMau/UI/On Top";
    private const string ON_TOP_TEXT_SHADER = "TextMeshPro/Mobile/Distance Field Overlay";
    private const string ON_TOP_IMAGE_PATH = "Assets/_Denmau/Materials/M_UiOnTop.mat";
    private const string ON_TOP_TEXT_PATH = "Assets/_Denmau/Materials/M_UiOnTopText.mat";
    private const string FRAME_NAME = "Frame";
    private const float FRAME_THICKNESS = 3f;

    public static readonly Color PANEL = new Color32(28, 19, 16, 255);
    public static readonly Color FRAME = new Color32(163, 122, 56, 255);
    public static readonly Color BOX = new Color32(58, 42, 30, 255);
    public static readonly Color GOLD = new Color32(240, 192, 96, 255);
    public static readonly Color GOLD_HOVER = new Color32(255, 224, 150, 255);
    public static readonly Color TITLE = new Color32(255, 217, 138, 255);
    public static readonly Color TEXT = new Color32(247, 239, 226, 255);
    public static readonly Color TEXT_DIM = new Color32(201, 184, 160, 255);
    public static readonly Color TEXT_ON_GOLD = new Color32(42, 26, 12, 255);
    public static readonly Color BUTTON = new Color32(70, 52, 42, 255);
    // Van du toi de chu sang tren nut con doc duoc khi tia tro vao
    public static readonly Color BUTTON_HOVER = new Color32(110, 81, 64, 255);
    public static readonly Color BUTTON_PRESSED = new Color32(150, 112, 80, 255);
    public static readonly Color BUTTON_SELECTED = new Color32(138, 90, 20, 255);
    public static readonly Color QUIT = new Color32(122, 38, 32, 255);
    public static readonly Color QUIT_HOVER = new Color32(168, 56, 46, 255);

    public static Image CreateImage(string objectName, RectTransform parent, Vector2 position, Vector2 size, Color color, float radius)
    {
        GameObject imageObject = new GameObject(objectName, typeof(RectTransform));
        RectTransform rect = imageObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        Image image = imageObject.AddComponent<Image>();
        image.color = color;
        ApplyRounded(image, radius);
        return image;
    }

    public static void ApplyRounded(Image image, float radius)
    {
        image.sprite = LoadOrCreateRoundedSprite();
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = SPRITE_RADIUS / radius;
    }

    // Vien vang mong: 1 tam bo goc to hon nam ngay duoi nen
    public static Image CreateFrame(RectTransform parent, Vector2 panelSize)
    {
        Image frame = CreateImage(FRAME_NAME, parent, Vector2.zero, panelSize + Vector2.one * (FRAME_THICKNESS * 2f), FRAME, PANEL_RADIUS + FRAME_THICKNESS);
        frame.raycastTarget = false;
        frame.transform.SetAsFirstSibling();
        return frame;
    }

    public static TMP_Text CreateText(string objectName, RectTransform parent, Vector2 position, Vector2 size, float fontSize, Color color,
        FontStyles style, TextAlignmentOptions alignment)
    {
        GameObject textObject = new GameObject(objectName, typeof(RectTransform));
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        TextMeshProUGUI text = textObject.AddComponent<TextMeshProUGUI>();
        text.fontSize = fontSize;
        text.color = color;
        text.fontStyle = style;
        text.alignment = alignment;
        text.richText = true;
        // Dat ro: menu A dang tat luc dung nen TMP khong nap cai dat mac dinh, chu dai se khong xuong dong va tran khoi khung
        text.textWrappingMode = TextWrappingModes.Normal;
        text.raycastTarget = false;
        return text;
    }

    // Moi anh + chu trong bang luon hien tren moi vat (cot den, cua, re cay o gan mat hon bang khong che mat chu).
    // Chi dung cho bang khong bam: bang co nut se phu len tia tay cam
    public static void ShowOnTop(GameObject panel)
    {
        foreach (Graphic graphic in panel.GetComponentsInChildren<Graphic>(true))
        {
            if (graphic is TMP_Text text)
            {
                text.fontSharedMaterial = LoadOrCreateOnTopTextMaterial(text.font);
            }
            else
            {
                graphic.material = LoadOrCreateOnTopImageMaterial();
            }
        }
    }

    private static Material LoadOrCreateOnTopImageMaterial()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(ON_TOP_IMAGE_PATH);
        if (material == null)
        {
            material = new Material(Shader.Find(ON_TOP_IMAGE_SHADER));
            AssetDatabase.CreateAsset(material, ON_TOP_IMAGE_PATH);
        }

        return material;
    }

    // Vat lieu rieng: doi thang vat lieu cua font thi moi bang khac cung bi theo
    private static Material LoadOrCreateOnTopTextMaterial(TMP_FontAsset font)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(ON_TOP_TEXT_PATH);
        if (material == null)
        {
            material = new Material(font.material) { shader = Shader.Find(ON_TOP_TEXT_SHADER) };
            AssetDatabase.CreateAsset(material, ON_TOP_TEXT_PATH);
        }

        return material;
    }

    // Chu dai thi thu nho thay vi tran khoi khung
    public static void SetAutoSize(TMP_Text text, float minSize, float maxSize)
    {
        text.enableAutoSizing = true;
        text.fontSizeMin = minSize;
        text.fontSizeMax = maxSize;
    }

    public static Button CreateButton(string objectName, string label, RectTransform parent, Vector2 position, Vector2 size,
        Color normal, Color hover, Color pressed, Color textColor, float fontSize, FontStyles style, out TMP_Text labelText)
    {
        // Anh de trang: mau that nam trong ColorBlock (Color Tint nhan voi mau anh)
        Image image = CreateImage(objectName, parent, position, size, Color.white, BUTTON_RADIUS);
        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = ColorBlock.defaultColorBlock;
        colors.normalColor = normal;
        // Sau khi bam EventSystem giu nut o trang thai Selected: de bang normal cho khong dinh mau
        colors.selectedColor = normal;
        colors.highlightedColor = hover;
        colors.pressedColor = pressed;
        colors.fadeDuration = COLOR_FADE;
        button.colors = colors;

        labelText = CreateText("Text (TMP)", image.rectTransform, Vector2.zero, size, fontSize, textColor, style, TextAlignmentOptions.Center);
        labelText.text = label;
        return button;
    }

    private static Sprite LoadOrCreateRoundedSprite()
    {
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SPRITE_PATH);
        if (sprite != null)
        {
            return sprite;
        }

        Directory.CreateDirectory(TEXTURE_FOLDER);
        Texture2D texture = new Texture2D(SPRITE_PIXELS, SPRITE_PIXELS, TextureFormat.RGBA32, false);
        float center = SPRITE_PIXELS * 0.5f;
        float straightHalf = center - SPRITE_RADIUS;
        for (int y = 0; y < SPRITE_PIXELS; y++)
        {
            for (int x = 0; x < SPRITE_PIXELS; x++)
            {
                float cornerX = Mathf.Max(Mathf.Abs(x + 0.5f - center) - straightHalf, 0f);
                float cornerY = Mathf.Max(Mathf.Abs(y + 0.5f - center) - straightHalf, 0f);
                float outside = Mathf.Sqrt(cornerX * cornerX + cornerY * cornerY) - SPRITE_RADIUS;
                // Mep mo 1 px de khong bi rang cua
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - outside)));
            }
        }

        texture.Apply();
        File.WriteAllBytes(SPRITE_PATH, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(SPRITE_PATH, ImportAssetOptions.ForceUpdate);

        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(SPRITE_PATH);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = SPRITE_PIXELS_PER_UNIT;
        importer.spriteBorder = Vector4.one * SPRITE_BORDER;
        importer.alphaIsTransparency = true;
        // Mipmap: khong co thi mep bo goc lap lanh tren kinh khi bang o xa
        importer.mipmapEnabled = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(SPRITE_PATH);
    }
}
