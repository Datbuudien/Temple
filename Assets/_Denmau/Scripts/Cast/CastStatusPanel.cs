using TMPro;
using UnityEngine;

// Thong bao tren man hinh may tinh khi chua co hinh tu kinh. Dang xem binh thuong thi an han
public class CastStatusPanel : MonoBehaviour
{
    private const string WAITING_TEXT = "<b>Đang chờ kính...</b>\nMở app trên kính, dùng cùng mạng Wi-Fi với máy tính này.";
    private const string LOST_TEXT = "<b>Mất tín hiệu từ kính</b>\nKính đang tạm dừng hoặc rớt Wi-Fi. Có lại tín hiệu sẽ tự xem tiếp.";
    private const string VERSION_TEXT = "<b>Hai bản không khớp</b>\nApp trên kính và bản máy tính này được build từ hai bản khác nhau. Hãy build lại cả hai.";
    private const string PORT_TEXT = "<b>Không mở được kết nối</b>\nBản xem này đang mở ở một cửa sổ khác. Hãy đóng cửa sổ kia rồi mở lại.";

    [SerializeField] private CastReceiver receiver;
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private TMP_Text messageText;

    void Awake()
    {
        if (!HasReferences())
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(CastStatusPanel)} on '{name}' needs Receiver, Panel Root and Message Text assigned in the Inspector. Component disabled.", this);
#endif
            enabled = false;
        }
    }

    void OnEnable()
    {
        if (!HasReferences())
        {
            return;
        }

        receiver.StateChanged += OnStateChanged;
        Show(receiver.State);
    }

    void OnDisable()
    {
        if (!HasReferences())
        {
            return;
        }

        receiver.StateChanged -= OnStateChanged;
    }

    private void OnStateChanged(CastLinkState state)
    {
        Show(state);
    }

    private void Show(CastLinkState state)
    {
        panelRoot.SetActive(state != CastLinkState.Connected);
        messageText.text = GetMessage(state);
    }

    private static string GetMessage(CastLinkState state)
    {
        switch (state)
        {
            case CastLinkState.Lost:
                return LOST_TEXT;
            case CastLinkState.VersionMismatch:
                return VERSION_TEXT;
            case CastLinkState.PortBusy:
                return PORT_TEXT;
            default:
                return WAITING_TEXT;
        }
    }

    private bool HasReferences()
    {
        return receiver != null && panelRoot != null && messageText != null;
    }
}
