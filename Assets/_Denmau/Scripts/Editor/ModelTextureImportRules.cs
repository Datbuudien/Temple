using System.IO;
using UnityEditor;

// Anh roi cua model (do Tools/externalize-glb.js tach ra) import theo quy tac co dinh cho Quest:
// nen ASTC, toi da 1024 (anh goc toi 9810 px, kinh khong hien noi), mipmap.
// Cach dung nam trong duoi ten file do script tach dat: "__n" normal map, "__l" du lieu tuyen tinh (khong sRGB), "__c" kep mep (Clamp)
public class ModelTextureImportRules : AssetPostprocessor
{
    public const string TEXTURE_ROOT = "Assets/_Denmau/Textures/Models/";

    private const string SUFFIX_NORMAL = "__n";
    private const string SUFFIX_LINEAR = "__l";
    private const string SUFFIX_CLAMP = "__c";
    private const string ANDROID_PLATFORM = "Android";
    private const int MAX_SIZE = 1024;
    // Doi so nay khi doi quy tac de Unity import lai cac anh da import
    private const uint RULES_VERSION = 1;

    public override uint GetVersion()
    {
        return RULES_VERSION;
    }

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(TEXTURE_ROOT))
        {
            return;
        }

        Apply((TextureImporter)assetImporter);
    }

    // Tra ve true neu co doi gi (nguoi goi tu SaveAndReimport)
    public static bool Apply(TextureImporter importer)
    {
        string fileName = Path.GetFileNameWithoutExtension(importer.assetPath);
        bool isNormal = fileName.Contains(SUFFIX_NORMAL);
        bool isLinear = fileName.Contains(SUFFIX_LINEAR);
        bool isClamp = fileName.Contains(SUFFIX_CLAMP);
        bool changed = false;

        TextureImporterType type = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (importer.textureType != type)
        {
            importer.textureType = type;
            changed = true;
        }

        bool isSrgb = !isNormal && !isLinear;
        if (importer.sRGBTexture != isSrgb)
        {
            importer.sRGBTexture = isSrgb;
            changed = true;
        }

        UnityEngine.TextureWrapMode wrap = isClamp ? UnityEngine.TextureWrapMode.Clamp : UnityEngine.TextureWrapMode.Repeat;
        if (importer.wrapMode != wrap)
        {
            importer.wrapMode = wrap;
            changed = true;
        }

        if (!importer.mipmapEnabled || importer.isReadable || importer.maxTextureSize != MAX_SIZE
            || importer.textureCompression == TextureImporterCompression.Uncompressed)
        {
            importer.mipmapEnabled = true;
            importer.isReadable = false;
            importer.maxTextureSize = MAX_SIZE;
            importer.textureCompression = TextureImporterCompression.Compressed;
            changed = true;
        }

        // Normal map de khoi nho hon de bot vet khoi tren be mat cham khac
        TextureImporterFormat format = isNormal ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6;
        TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings(ANDROID_PLATFORM);
        if (!android.overridden || android.maxTextureSize != MAX_SIZE || android.format != format)
        {
            android.overridden = true;
            android.maxTextureSize = MAX_SIZE;
            android.format = format;
            importer.SetPlatformTextureSettings(android);
            changed = true;
        }

        return changed;
    }

    // Anh da import truoc khi co quy tac nay (hoac bi sua tay) -> sua lai. Tra ve so anh phai import lai
    public static int FixAll()
    {
        int fixedCount = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TEXTURE_ROOT.TrimEnd('/') }))
        {
            TextureImporter importer = AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) as TextureImporter;
            if (importer != null && Apply(importer))
            {
                importer.SaveAndReimport();
                fixedCount++;
            }
        }

        return fixedCount;
    }
}
