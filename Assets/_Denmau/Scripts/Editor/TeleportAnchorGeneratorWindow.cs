using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// Cua so chinh tay khoang cach pad roi sinh lai tung khu (Ctrl+Z hoan tac duoc). Menu Setup Temple Tour dung cung tham so mac dinh nay
public class TeleportAnchorGeneratorWindow : EditorWindow
{
    private const string MENU_OPEN = "Tools/DenMau/Teleport Anchor Generator";
    private const string WINDOW_TITLE = "Teleport Anchors";
    private const string DIALOG_OK = "OK";
    private const string SETTINGS_PROPERTY = "settings";

    [SerializeField] private TeleportAnchorSettings settings = new TeleportAnchorSettings();
    [SerializeField] private GameObject anchorPrefab;

    private SerializedObject serialized;
    private Vector2 scroll;

    [MenuItem(MENU_OPEN)]
    private static void Open()
    {
        GetWindow<TeleportAnchorGeneratorWindow>(WINDOW_TITLE);
    }

    void OnEnable()
    {
        if (anchorPrefab == null)
        {
            anchorPrefab = TempleTourSetupMenu.LoadPadPrefab();
        }

        serialized = new SerializedObject(this);
    }

    // Cap voi OnEnable: SerializedObject giu bo nho native
    void OnDisable()
    {
        serialized.Dispose();
    }

    void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.HelpBox(
            "Pick an area, adjust the values, then press Generate. Only the pads of that area are replaced (Ctrl+Z to undo). " +
            "Run Setup Temple Tour once first, it adds the colliders this tool needs.",
            MessageType.Info);

        Scene scene = SceneManager.GetActiveScene();
        DrawPresetButton("Load Temple Grounds", TempleTourSetupMenu.FindGrounds(scene), true);
        DrawPresetButton("Load Main Temple", TempleTourSetupMenu.FindTemple(scene), false);

        EditorGUILayout.Space();
        anchorPrefab = (GameObject)EditorGUILayout.ObjectField("Anchor Prefab", anchorPrefab, typeof(GameObject), false);
        serialized.Update();
        EditorGUILayout.PropertyField(serialized.FindProperty(SETTINGS_PROPERTY), true);
        serialized.ApplyModifiedProperties();
        EditorGUILayout.LabelField("Grid Spacing", $"{TeleportAnchorGenerator.GetSpacing(settings):0.0} m");

        using (new EditorGUI.DisabledScope(settings.mapRoot == null || anchorPrefab == null))
        {
            if (GUILayout.Button("Generate", GUILayout.Height(EditorGUIUtility.singleLineHeight * 2f)))
            {
                int count = TeleportAnchorGenerator.Generate(settings, anchorPrefab);
                // Nhom be vua bi tao lai tu dau nen mat luon phan an be duoi chan
                StandingPadHiderMenu.Setup(settings.mapRoot.scene);
                EditorUtility.DisplayDialog(WINDOW_TITLE, $"Created {count} pads in '{settings.groupName}'.\nPress Ctrl+S to save the scene.", DIALOG_OK);
            }
        }

        EditorGUILayout.EndScrollView();
    }

    private void DrawPresetButton(string label, GameObject model, bool isGrounds)
    {
        using (new EditorGUI.DisabledScope(model == null))
        {
            if (GUILayout.Button(label))
            {
                settings = isGrounds ? TempleTourSetupMenu.CreateGroundsSettings(model) : TempleTourSetupMenu.CreateTempleSettings(model);
            }
        }
    }
}
