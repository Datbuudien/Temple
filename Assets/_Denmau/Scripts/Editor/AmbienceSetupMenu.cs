using System.Collections.Generic;
using System.Text;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 1 lan bam dung het khong khi cua khu den: buoi sang sang nhu Noon cua Test_3D, dan chim bay, chim hot, de keu buoi toi, la roi.
// Chay lai se xoa va dung lai 4 object goc Birds, BirdSongs, NightSounds, WindLeaves -> cho nao da keo tay se ve vi tri mac dinh
public static class AmbienceSetupMenu
{
    private const string MENU_SETUP = "Tools/DenMau/Setup Ambience";
    private const string DIALOG_TITLE = "Setup Ambience";
    private const string DIALOG_OK = "OK";
    private const string LOG_PREFIX = "[AmbienceSetup]";
    private const string UNDO_NAME = "Setup Ambience";
    private const string BIRD_PREFAB_PATH = "Assets/_Denmau/Prefabs/PF_Bird.prefab";
    private const string BIRD_CLIPS_FOLDER = "Assets/_Denmau/Audio/Birds";
    private const string CRICKETS_CLIP_PATH = "Assets/_Denmau/Audio/Night/crickets_loop.wav";
    private const string CLIP_SEARCH_FILTER = "t:AudioClip";
    private const string MORNING_PROPERTY = "morning";
    private const string TIME_OF_DAY_PROPERTY = "timeOfDay";
    private const string SOURCES_PROPERTY = "sources";

    private const int BIRD_COUNT = 8;
    // Vong bay theo kich thuoc khuon vien: trong khoang 30-70% nua canh ngan -> khong bay ra ngoai bien
    private const float MIN_RADIUS_RATIO = 0.3f;
    private const float MAX_RADIUS_RATIO = 0.7f;
    // Bay cao hon ngon cay cao nhat de khong xuyen qua tan la
    private const float HEIGHT_CLEARANCE = 3f;
    private const float HEIGHT_RANGE = 10f;

    private const float SONG_MIN_DISTANCE = 4f;
    private const float SONG_MAX_DISTANCE = 50f;
    private const float CRICKETS_MIN_DISTANCE = 5f;
    private const float CRICKETS_MAX_DISTANCE = 45f;
    private const float CRICKETS_HEIGHT = 0.3f;
    // Noi that den dat tach rieng, xa cay trong san -> them 1 cho chim, 1 cho de ngay ngoai cua de trong den van nghe vong vao
    private const float OUTSIDE_TEMPLE_DOOR = 4f;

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
        GameObject grounds = TempleTourSetupMenu.FindGrounds(scene);
        GameObject temple = TempleTourSetupMenu.FindTemple(scene);
        XROrigin rig = TempleTourSetupMenu.FindInScene<XROrigin>(scene);
        TimeOfDayController timeOfDay = TempleTourSetupMenu.FindInScene<TimeOfDayController>(scene);
        if (grounds == null || temple == null || rig == null || timeOfDay == null
            || !AmbienceTrees.TryGetBounds(grounds.transform, out Bounds groundsBounds)
            || !AmbienceTrees.TryGetBounds(temple.transform, out Bounds templeBounds))
        {
            return "Nothing changed. Open the VrMain scene and run Setup Temple Tour first.";
        }

        Undo.SetCurrentGroupName(UNDO_NAME);
        int undoGroup = Undo.GetCurrentGroup();
        AmbienceTrees trees = new AmbienceTrees(grounds);
        Vector3 outsideDoor = new Vector3(templeBounds.center.x, templeBounds.min.y, templeBounds.max.z + OUTSIDE_TEMPLE_DOOR);

        StringBuilder report = new StringBuilder();
        report.AppendLine($"Morning light: {ResetPreset(timeOfDay, MORNING_PROPERTY)}");
        report.AppendLine($"Birds: {BuildFlock(scene, groundsBounds)}");
        report.AppendLine($"Bird songs: {BuildBirdSongs(scene, timeOfDay, trees, outsideDoor + Vector3.up * templeBounds.size.y)}");
        report.AppendLine($"Crickets: {BuildCrickets(scene, timeOfDay, trees, outsideDoor)}");
        report.AppendLine($"Leaves: {LeafParticleBuilder.Build(trees, rig.transform, templeBounds)}");

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"{LOG_PREFIX} {report}");
        return report.ToString();
    }

    // Xoa object goc cu cung ten roi tao lai trong -> chay lai khong sinh trung
    public static Transform RecreateRoot(Scene scene, string rootName)
    {
        foreach (GameObject existing in scene.GetRootGameObjects())
        {
            if (existing.name == rootName)
            {
                Undo.DestroyObjectImmediate(existing);
            }
        }

        GameObject root = new GameObject(rootName);
        SceneManager.MoveGameObjectToScene(root, scene);
        Undo.RegisterCreatedObjectUndo(root, UNDO_NAME);
        return root.transform;
    }

    public static void AssignArray<T>(SerializedObject target, string propertyName, IReadOnlyList<T> values) where T : Object
    {
        SerializedProperty property = target.FindProperty(propertyName);
        property.arraySize = values.Count;
        for (int i = 0; i < values.Count; i++)
        {
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }

    // Scene da luu bo mau cu -> doi so trong code khong an thua, phai chep bo mau mac dinh moi vao component
    public static string ResetPreset(TimeOfDayController timeOfDay, string presetProperty)
    {
        GameObject defaults = new GameObject(UNDO_NAME);
        SerializedObject source = new SerializedObject(defaults.AddComponent<TimeOfDayController>());
        SerializedObject target = new SerializedObject(timeOfDay);
        target.CopyFromSerializedProperty(source.FindProperty(presetProperty));
        target.ApplyModifiedProperties();
        Object.DestroyImmediate(defaults);
        return "reset to the defaults in TimeOfDayController.";
    }

    private static string BuildFlock(Scene scene, Bounds bounds)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BIRD_PREFAB_PATH);
        if (prefab == null)
        {
            return $"skipped, '{BIRD_PREFAB_PATH}' not found.";
        }

        Transform root = RecreateRoot(scene, "Birds");
        root.position = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        List<Transform> birds = new List<Transform>();
        List<Animator> animators = new List<Animator>();
        for (int i = 0; i < BIRD_COUNT; i++)
        {
            GameObject bird = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
            bird.name = $"Bird_{i + 1:00}";
            birds.Add(bird.transform);
            animators.Add(bird.GetComponentInChildren<Animator>());
        }

        float halfShortSide = Mathf.Min(bounds.size.x, bounds.size.z) * 0.5f;
        float minHeight = bounds.size.y + HEIGHT_CLEARANCE;
        SerializedObject flock = new SerializedObject(root.gameObject.AddComponent<BirdFlock>());
        AssignArray(flock, "birds", birds);
        AssignArray(flock, "wingAnimators", animators);
        flock.FindProperty("minRadius").floatValue = halfShortSide * MIN_RADIUS_RATIO;
        flock.FindProperty("maxRadius").floatValue = halfShortSide * MAX_RADIUS_RATIO;
        flock.FindProperty("minHeight").floatValue = minHeight;
        flock.FindProperty("maxHeight").floatValue = minHeight + HEIGHT_RANGE;
        flock.ApplyModifiedPropertiesWithoutUndo();
        return $"{birds.Count} birds circle above the temple grounds.";
    }

    private static string BuildBirdSongs(Scene scene, TimeOfDayController timeOfDay, AmbienceTrees trees, Vector3 templeSpot)
    {
        List<AudioClip> clips = new List<AudioClip>();
        foreach (string guid in AssetDatabase.FindAssets(CLIP_SEARCH_FILTER, new[] { BIRD_CLIPS_FOLDER }))
        {
            clips.Add(AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(guid)));
        }

        if (clips.Count == 0)
        {
            return $"skipped, no audio in '{BIRD_CLIPS_FOLDER}'.";
        }

        List<Vector3> spots = new List<Vector3> { templeSpot };
        for (int i = 0; i < trees.Crowns.Count; i += 2)
        {
            Bounds crown = trees.Crowns[i];
            spots.Add(new Vector3(crown.center.x, crown.max.y, crown.center.z));
        }

        Transform root = RecreateRoot(scene, "BirdSongs");
        List<AudioSource> sources = CreateSources(root, "BirdSong", spots, SONG_MIN_DISTANCE, SONG_MAX_DISTANCE);
        SerializedObject player = new SerializedObject(root.gameObject.AddComponent<BirdSongPlayer>());
        player.FindProperty(TIME_OF_DAY_PROPERTY).objectReferenceValue = timeOfDay;
        AssignArray(player, SOURCES_PROPERTY, sources);
        AssignArray(player, "clips", clips);
        player.ApplyModifiedPropertiesWithoutUndo();
        return $"{sources.Count} spots, {clips.Count} songs, morning only.";
    }

    private static string BuildCrickets(Scene scene, TimeOfDayController timeOfDay, AmbienceTrees trees, Vector3 templeSpot)
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(CRICKETS_CLIP_PATH);
        if (clip == null)
        {
            return $"skipped, '{CRICKETS_CLIP_PATH}' not found.";
        }

        List<Vector3> spots = new List<Vector3> { templeSpot + Vector3.up * CRICKETS_HEIGHT };
        for (int i = 1; i < trees.Crowns.Count; i += 2)
        {
            Bounds crown = trees.Crowns[i];
            spots.Add(new Vector3(crown.center.x, crown.min.y + CRICKETS_HEIGHT, crown.center.z));
        }

        Transform root = RecreateRoot(scene, "NightSounds");
        List<AudioSource> sources = CreateSources(root, "Crickets", spots, CRICKETS_MIN_DISTANCE, CRICKETS_MAX_DISTANCE);
        foreach (AudioSource source in sources)
        {
            source.clip = clip;
            source.loop = true;
        }

        SerializedObject sound = new SerializedObject(root.gameObject.AddComponent<NightAmbientSound>());
        sound.FindProperty(TIME_OF_DAY_PROPERTY).objectReferenceValue = timeOfDay;
        AssignArray(sound, SOURCES_PROPERTY, sources);
        sound.ApplyModifiedPropertiesWithoutUndo();
        return $"{sources.Count} spots, evening only.";
    }

    private static List<AudioSource> CreateSources(Transform root, string namePrefix, List<Vector3> spots, float minDistance, float maxDistance)
    {
        List<AudioSource> sources = new List<AudioSource>();
        for (int i = 0; i < spots.Count; i++)
        {
            GameObject spot = new GameObject($"{namePrefix}_{i + 1:00}");
            spot.transform.SetParent(root, false);
            spot.transform.position = spots[i];
            AudioSource source = spot.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = minDistance;
            source.maxDistance = maxDistance;
            // Nguon dung yen, nguoi choi teleport: doppler se lam meo tieng
            source.dopplerLevel = 0f;
            sources.Add(source);
        }

        return sources;
    }
}
