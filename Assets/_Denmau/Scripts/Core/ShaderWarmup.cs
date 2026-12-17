using Unity.Jobs;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

// Vulkan tao pipeline (PSO) cho moi to hop shader + trang thai ve vao lan dau dung toi -> giat luc lan dau vao den,
// bat buoi toi, bat den pin. Ghi lai cac PSO tren chinh kinh (ban Development, tick Record On Device) roi ban that
// lam nong san tu dau tren luong phu. PSO phu thuoc GPU, API, MSAA, multiview, foveation: doi cai dat do hoa thi ghi lai
public class ShaderWarmup : MonoBehaviour
{
    private const string SEND_FAILED_WARNING = "Could not send the graphics state recording to the Editor. Is the Editor connected to this Development Build?";
    private const string TRACE_FAILED_WARNING = "Could not start recording graphics states.";
    // Editor tu them "Assets/" phia truoc va ".graphicsstate" phia sau: chi ghi phan giua, thu muc phai co san
    // (QuestOptimizationMenu tao). Ghi ca duong dan day du se thanh Assets/Assets/....graphicsstate.graphicsstate va luu that bai
    private const string RECORD_PATH = "_Denmau/Data/GraphicsState/DenMau_Quest3";

    [Tooltip("Cac file .graphicsstate da ghi tren kinh. Chi file khop nen tang + API do hoa dang chay moi duoc dung.")]
    [SerializeField] private GraphicsStateCollection[] collections;
    [Tooltip("Chi co tac dung o ban Development tren kinh: ghi PSO thay vi lam nong, gui ve Editor moi khi app mat focus (thao kinh hoac bam nut nguon; menu nut Meta KHONG tinh). Ban that luon lam nong.")]
    [SerializeField] private bool recordOnDevice;

    private GraphicsStateCollection recording;
    private JobHandle warmupHandle;

    void Start()
    {
        if (ShouldRecord())
        {
            StartRecording();
            return;
        }

        WarmUpMatchingCollections();
    }

    // Quest it khi goi OnApplicationQuit (app bi dong thang) -> gui moi lan mat focus, ban sau ghi de ban truoc va gom them PSO moi
    void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus || recording == null)
        {
            return;
        }

        SendRecording(true);
    }

    void OnDestroy()
    {
        warmupHandle.Complete();
        if (recording == null)
        {
            return;
        }

        SendRecording(false);
        recording = null;
    }

    private bool ShouldRecord()
    {
        return recordOnDevice && Debug.isDebugBuild && !Application.isEditor;
    }

    private void StartRecording()
    {
        // Ghi tiep vao ban da co: moi lan choi thu them cho nao thi PSO cho do duoc gom vao, khong mat cho cu
        GraphicsStateCollection existing = FindMatchingCollection();
        recording = existing != null ? existing : new GraphicsStateCollection();
        if (!recording.BeginTrace())
        {
            Debug.LogWarning(TRACE_FAILED_WARNING, this);
            recording = null;
        }
    }

    private void SendRecording(bool keepRecording)
    {
        if (recording.isTracing)
        {
            recording.EndTrace();
        }

        if (!recording.SendToEditor(RECORD_PATH))
        {
            Debug.LogWarning(SEND_FAILED_WARNING, this);
        }

        if (keepRecording)
        {
            recording.BeginTrace();
        }
    }

    private void WarmUpMatchingCollections()
    {
        if (collections == null)
        {
            return;
        }

        foreach (GraphicsStateCollection collection in collections)
        {
            if (IsForThisDevice(collection))
            {
                warmupHandle = JobHandle.CombineDependencies(warmupHandle, collection.WarmUp());
            }
        }
    }

    private GraphicsStateCollection FindMatchingCollection()
    {
        if (collections == null)
        {
            return null;
        }

        foreach (GraphicsStateCollection collection in collections)
        {
            if (IsForThisDevice(collection))
            {
                return collection;
            }
        }

        return null;
    }

    // Ban ghi Vulkan cua Quest vo dung tren Editor (DX11/12) va nguoc lai
    private static bool IsForThisDevice(GraphicsStateCollection collection)
    {
        return collection != null
            && collection.runtimePlatform == Application.platform
            && collection.graphicsDeviceType == SystemInfo.graphicsDeviceType;
    }
}
