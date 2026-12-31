using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Tieng go mo trong den chinh, phat tu chinh cai mo trong model (object MO tren chieu truoc ban tho).
// Khong can script luc chay: object nam trong templeObjects cua TempleAreaCulling nen vao den thi bat (Play On Awake), ra san thi tat.
// Chay lai = dung lai tu dau. Doi tieng: thay file mo_loop.wav cung ten
public static class TempleSoundMenu
{
    public const string ROOT_NAME = "TempleSounds";

    private const string MENU_SETUP = "Tools/DenMau/Setup Temple Sounds";
    private const string DIALOG_TITLE = "Setup Temple Sounds";
    private const string DIALOG_OK = "OK";
    private const string SOURCE_NAME = "WoodenFish";
    private const string CLIP_PATH = "Assets/_Denmau/Audio/Temple/mo_loop.wav";
    // Ten object trong model (glTF giu ten node)
    private const string WOODEN_FISH_NAME = "MO";
    private const float SOURCE_HEIGHT = 0.2f;
    private const float VOLUME = 0.4f;
    // Khach dap xuong cach mo chua toi 1 m: trong khoang nay am luong giu nguyen, khong bi doi vao tai
    private const float MIN_DISTANCE = 1.5f;
    private const float MAX_DISTANCE = 20f;

    [MenuItem(MENU_SETUP)]
    private static void SetupFromMenu()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog(DIALOG_TITLE, "Stop Play Mode first.", DIALOG_OK);
            return;
        }

        EditorUtility.DisplayDialog(DIALOG_TITLE, $"{Setup(SceneManager.GetActiveScene())}\nPress Ctrl+S to save the scene.", DIALOG_OK);
    }

    public static string Setup(Scene scene)
    {
        GameObject temple = TempleTourSetupMenu.FindTemple(scene);
        TempleAreaCulling culling = TempleTourSetupMenu.FindInScene<TempleAreaCulling>(scene);
        Transform woodenFish = temple != null ? ControllerHintBuilder.FindDeep(temple.transform, WOODEN_FISH_NAME) : null;
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(CLIP_PATH);
        if (woodenFish == null || culling == null || clip == null)
        {
            return $"Nothing changed. Needed: object '{WOODEN_FISH_NAME}' in the main temple model, TempleAreaCulling and {CLIP_PATH}.";
        }

        Transform root = AmbienceSetupMenu.RecreateRoot(scene, ROOT_NAME);
        GameObject sourceObject = new GameObject(SOURCE_NAME);
        sourceObject.transform.SetParent(root, false);
        sourceObject.transform.position = GetCenter(woodenFish) + Vector3.up * SOURCE_HEIGHT;
        AudioSource source = sourceObject.AddComponent<AudioSource>();
        source.clip = clip;
        source.playOnAwake = true;
        source.loop = true;
        source.volume = VOLUME;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Logarithmic;
        source.minDistance = MIN_DISTANCE;
        source.maxDistance = MAX_DISTANCE;
        // Nguon dung yen, nguoi choi teleport: doppler se lam meo tieng
        source.dopplerLevel = 0f;

        SerializedObject serializedCulling = new SerializedObject(culling);
        VisitorGuideMenu.AddToObjectList(serializedCulling.FindProperty("templeObjects"), root.gameObject);
        serializedCulling.ApplyModifiedProperties();

        string narrationNote = "Audio guide not found, run Setup Visitor Guide so it can mute this sound.";
        NarrationPlayer narration = TempleTourSetupMenu.FindInScene<NarrationPlayer>(scene);
        if (narration != null)
        {
            SerializedObject serializedNarration = new SerializedObject(narration);
            VisitorGuideMenu.AddToObjectList(serializedNarration.FindProperty("ambientSources"), source);
            serializedNarration.ApplyModifiedProperties();
            narrationNote = "Muted while the audio guide plays.";
        }

        EditorSceneManager.MarkSceneDirty(scene);
        return $"Wooden fish sound plays from '{WOODEN_FISH_NAME}', only inside the main temple. {narrationNote}";
    }

    private static Vector3 GetCenter(Transform target)
    {
        // Goc toa do cua object trong model co the lech xa hinh that
        Renderer targetRenderer = target.GetComponentInChildren<Renderer>(true);
        return targetRenderer != null ? targetRenderer.bounds.center : target.position;
    }
}
