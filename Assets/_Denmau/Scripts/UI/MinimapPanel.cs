using UnityEngine;

// Minimap tren tay cam trai, bam Y bat / tat. Ban do ve phang kieu ban do dan duong (duong di sang, cong trinh toi, cay xanh,
// cham xanh = cho teleport, co ten tung khu). Nguoi choi luon o giua; mac dinh ban do xoay theo huong nhin (huong dang nhin o tren).
// Anh + cham + nhan do MinimapBuilder dung san trong Editor, luc chay chi doi vi tri / goc xoay.
// 2 model chong toa do nen khu hien tai lay tu TempleAreaCulling, khong tu vi tri
public class MinimapPanel : MonoBehaviour
{
    // Nhin gan thang dung len / xuong: huong ngang khong dang tin, giu goc cu
    private const float MIN_FLAT_FORWARD_SQR = 0.01f;

    [SerializeField] private InputReader inputReader;
    [Tooltip("Cho biet dang o khuon vien hay trong den chinh.")]
    [SerializeField] private TempleAreaCulling areaCulling;
    [Tooltip("Dau nguoi choi (Main Camera cua rig).")]
    [SerializeField] private Transform head;
    [Tooltip("Canvas minimap, tat san: nut Y bat / tat.")]
    [SerializeField] private GameObject mapRoot;
    [Tooltip("Xoay + thu phong ban do quanh nguoi choi (giua khung).")]
    [SerializeField] private RectTransform mapPivot;
    [Tooltip("La ban: chu N xoay theo ban do. De trong neu khong can.")]
    [SerializeField] private RectTransform northPivot;
    [SerializeField] private RectTransform playerArrow;
    [SerializeField] private MinimapArea groundsArea;
    [SerializeField] private MinimapArea templeArea;
    [Tooltip("Nua chieu cao khung ban do (don vi UI cua canvas), ung voi View Radius cua moi khu.")]
    [Min(1f)]
    [SerializeField] private float viewHalfExtent = 150f;
    [Tooltip("Bat: ban do xoay, huong dang nhin luon o tren. Tat: huong bac luon o tren, mui ten xoay.")]
    [SerializeField] private bool rotateWithHead = true;

    private float yaw;

    // ControllerHintPanel an chu thich khi minimap mo (nhan nam de len ban do)
    public bool IsOpen => mapRoot != null && mapRoot.activeSelf;

    void Awake()
    {
        if (!HasReferences())
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(MinimapPanel)} on '{name}' needs InputReader, Area Culling, Head, Map Root, Map Pivot, Player Arrow and both areas' Content assigned in the Inspector. Component disabled.", this);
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

        inputReader.MinimapTogglePressed += OnMinimapTogglePressed;
    }

    void OnDisable()
    {
        if (!HasReferences())
        {
            return;
        }

        inputReader.MinimapTogglePressed -= OnMinimapTogglePressed;
    }

    // Sau khi rig da di chuyen trong frame (teleport, theo dau) de mui ten khong tre 1 frame
    void LateUpdate()
    {
        if (!mapRoot.activeSelf)
        {
            return;
        }

        Refresh();
    }

    private void OnMinimapTogglePressed()
    {
        bool show = !mapRoot.activeSelf;
        mapRoot.SetActive(show);
        if (show)
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        bool inTemple = areaCulling.IsInTemple;
        SetAreaActive(templeArea, inTemple);
        SetAreaActive(groundsArea, !inTemple);
        MinimapArea area = inTemple ? templeArea : groundsArea;

        Vector3 position = head.position;
        area.Content.anchoredPosition = area.WorldCenter - new Vector2(position.x, position.z);
        mapPivot.localScale = Vector3.one * (viewHalfExtent / area.ViewRadius);

        UpdateYaw();
        // UI xoay duong = nguoc chieu kim dong ho; quay ban do dung goc yaw thi huong dang nhin chi len tren
        float mapAngle = rotateWithHead ? yaw : 0f;
        Quaternion mapRotation = Quaternion.Euler(0f, 0f, mapAngle);
        mapPivot.localRotation = mapRotation;
        if (northPivot != null)
        {
            northPivot.localRotation = mapRotation;
        }

        playerArrow.localRotation = Quaternion.Euler(0f, 0f, rotateWithHead ? 0f : -yaw);
        KeepLabelsUpright(area, Quaternion.Euler(0f, 0f, -mapAngle));
    }

    private void UpdateYaw()
    {
        Vector3 forward = head.forward;
        Vector2 flatForward = new Vector2(forward.x, forward.z);
        if (flatForward.sqrMagnitude < MIN_FLAT_FORWARD_SQR)
        {
            return;
        }

        yaw = Mathf.Atan2(flatForward.x, flatForward.y) * Mathf.Rad2Deg;
    }

    private static void KeepLabelsUpright(MinimapArea area, Quaternion rotation)
    {
        if (area.Labels == null)
        {
            return;
        }

        foreach (RectTransform label in area.Labels)
        {
            if (label != null)
            {
                label.localRotation = rotation;
            }
        }
    }

    private static void SetAreaActive(MinimapArea area, bool active)
    {
        SetActive(area.Content.gameObject, active);
        if (area.Title != null)
        {
            SetActive(area.Title, active);
        }
    }

    private static void SetActive(GameObject target, bool active)
    {
        if (target.activeSelf != active)
        {
            target.SetActive(active);
        }
    }

    private bool HasReferences()
    {
        return inputReader != null && areaCulling != null && head != null && mapRoot != null && mapPivot != null
            && playerArrow != null && groundsArea != null && groundsArea.Content != null
            && templeArea != null && templeArea.Content != null;
    }
}
