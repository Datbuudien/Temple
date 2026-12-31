using UnityEngine;
using UnityEngine.Rendering.Universal;

// Cung 1 scene cho 2 ban: APK chay nhu cu va gui hinh, EXE tren Windows thi tat phan dieu khien VR va chi xem.
// Phai chay truoc moi script khac (ke ca TrackedPoseDriver cua Input System, -30000): tat truoc khi chung kip OnEnable
[DefaultExecutionOrder(-32000)]
public class CastModeSwitch : MonoBehaviour
{
    private const int VSYNC_EVERY_FRAME = 1;

    [Tooltip("Tick = bam Play trong Editor se chay nhu ban xem tren may tinh. Bo tick = nhu kinh (gui hinh).")]
    [SerializeField] private bool viewInEditor;
    [Tooltip("Object co CastSender, BAT san.")]
    [SerializeField] private GameObject senderRoot;
    [Tooltip("Object co CastReceiver va bang thong bao, TAT san.")]
    [SerializeField] private GameObject viewerRoot;
    [Tooltip("Script doc tay cam / dau kinh, UI tu dieu khien: tat o ban xem de kinh quyet dinh het. Menu Setup Cast dien.")]
    [SerializeField] private Behaviour[] headsetOnly;
    [Tooltip("Object tat han o ban xem.")]
    [SerializeField] private GameObject[] headsetOnlyObjects;
    [Header("Hinh tren may tinh")]
    [SerializeField] private Camera viewCamera;
    [Tooltip("Goc nhin doc (do). Lon = thay rong hon.")]
    [Range(40f, 100f)]
    [SerializeField] private float fieldOfView = 70f;
    [Tooltip("Khu rang cua: 1, 2, 4 hoac 8.")]
    [SerializeField] private int msaaSamples = 4;

    void Awake()
    {
        if (senderRoot == null || viewerRoot == null || viewCamera == null || headsetOnly == null || headsetOnlyObjects == null)
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(CastModeSwitch)} on '{name}' is not set up (run Tools > DenMau > Setup Cast). Component disabled.", this);
#endif
            enabled = false;
            return;
        }

        if (IsViewer())
        {
            SwitchToViewer();
        }
    }

    private bool IsViewer()
    {
        return Application.isEditor ? viewInEditor : Application.platform == RuntimePlatform.WindowsPlayer;
    }

    private void SwitchToViewer()
    {
        foreach (Behaviour item in headsetOnly)
        {
            if (item != null)
            {
                item.enabled = false;
            }
        }

        foreach (GameObject item in headsetOnlyObjects)
        {
            if (item != null)
            {
                item.SetActive(false);
            }
        }

        viewCamera.fieldOfView = fieldOfView;
        // Khong khoa theo man hinh thi card do hoa ve het cong suat, may nong vo ich
        QualitySettings.vSyncCount = VSYNC_EVERY_FRAME;
        // Trong Editor doi o day se ghi thang vao file cai dat
        if (!Application.isEditor && UniversalRenderPipeline.asset != null)
        {
            UniversalRenderPipeline.asset.msaaSampleCount = msaaSamples;
        }

        senderRoot.SetActive(false);
        viewerRoot.SetActive(true);
    }
}
