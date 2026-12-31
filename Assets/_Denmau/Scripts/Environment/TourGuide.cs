using System;
using TMPro;
using UnityEngine;

// Chia den thanh cac khu (TourZone): khach buoc vao khu nao thi ten khu hien truoc mat 1 luc roi tu tat, vao lai thi hien lai.
// Nhieu o cung ten la 1 khu: di giua cac o do khong bao lai.
// Nho khu nao da xem (dong tien do trong menu nut A), xem het va da toi be cuoi thi hien loi ket.
// Zone va bang do TourGuideBuilder dung (menu Setup Visitor Guide)
public class TourGuide : MonoBehaviour
{
    private const string PROGRESS_FORMAT = "Đã xem {0}/{1} khu";
    private const string FINAL_TITLE = "Cảm ơn bạn đã tham quan";
    private const string FINAL_HINT = "Bạn đã đi hết các khu. Cứ dạo tiếp tùy thích, muốn kết thúc thì bấm <b>A</b> rồi chọn <b>Thoát</b>.";
    private const int NONE = -1;

    [Tooltip("2 model chong toa do: chi tinh cac o cung ben (ngoai san / trong den) voi khach.")]
    [SerializeField] private TempleAreaCulling areaCulling;
    [Tooltip("Main Camera cua rig.")]
    [SerializeField] private Transform head;
    [SerializeField] private TourBanner banner;
    [Tooltip("Dong tien do trong menu nut A. De trong neu khong dung.")]
    [SerializeField] private TMP_Text menuProgressText;
    [Tooltip("Cac o cung ten la 1 khu. 2 o khac khu de len nhau thi o dung truoc trong danh sach duoc tinh.")]
    [SerializeField] private TourZone[] zones;
    [Tooltip("Be cuoi lo trinh: xem het cac khu va da toi day thi hien loi ket.")]
    [SerializeField] private Transform endPad;
    [Tooltip("Ten khu hien bao lau (giay).")]
    [SerializeField] private float zoneDuration = 4f;
    [Tooltip("Phai ra khoi o qua muc nay (m) moi tinh la da ra: dung sat ranh, lac dau khong lam ten khu hien di hien lai.")]
    [Min(0f)]
    [SerializeField] private float exitMargin = 0.5f;
    [Tooltip("Cach be cuoi duoi muc nay (m) = da toi be do.")]
    [SerializeField] private float endPadRadius = 1f;
    [SerializeField] private float finalDuration = 14f;
    [Tooltip("Ten khu tat roi bao lau thi hien loi ket (giay).")]
    [SerializeField] private float finalDelay = 4f;

    // Khu cua tung o = so thu tu cua o dau tien cung ten
    private int[] areaOfZone;
    private bool[] visited;
    private int visitedCount;
    private int areaCount;
    private int currentZone = NONE;
    private int currentArea = NONE;
    private bool hasEnteredAnyArea;
    private bool hasReachedEnd;
    private bool isFinished;

    // Tieng bao khu moi (InteractionFeedback nghe). Khu xuat phat khong bao: khach chua di dau ca
    public event Action StopVisited;
    public event Action Finished;

    void Awake()
    {
        if (!HasReferences())
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(TourGuide)} on '{name}' needs Area Culling, Head, Banner and Zones assigned in the Inspector (run Tools > DenMau > Setup Visitor Guide). Component disabled.", this);
#endif
            enabled = false;
            return;
        }

        visited = new bool[zones.Length];
        areaOfZone = new int[zones.Length];
        for (int i = 0; i < zones.Length; i++)
        {
            // Zone bi xoa tay trong scene de lai o trong
            if (zones[i] == null)
            {
                continue;
            }

            areaOfZone[i] = FindFirstZoneWithSameTitle(i);
            if (areaOfZone[i] == i && zones[i].IsCounted)
            {
                areaCount++;
            }
        }
    }

    void Update()
    {
        Vector3 position = head.position;
        RefreshZone(position);
        TryFinish(position);
    }

    private void RefreshZone(Vector3 position)
    {
        int zone = FindZone(position);
        if (zone == currentZone)
        {
            return;
        }

        // Con sat ranh o cu thi chua doi, tru khi buoc vao o duoc uu tien hon (dung truoc trong danh sach)
        bool isInPriorityZone = zone != NONE && zone < currentZone;
        if (currentZone != NONE && !isInPriorityZone && IsInside(currentZone, position, exitMargin))
        {
            return;
        }

        currentZone = zone;
        int area = zone != NONE ? areaOfZone[zone] : NONE;
        if (area == currentArea)
        {
            return;
        }

        currentArea = area;
        if (area != NONE)
        {
            EnterArea(area);
        }
    }

    private void EnterArea(int area)
    {
        bool isNewStop = zones[area].IsCounted && !visited[area];
        if (isNewStop)
        {
            visited[area] = true;
            visitedCount++;
        }

        if (menuProgressText != null)
        {
            menuProgressText.text = GetProgressText();
        }

        banner.Show(zones[area].Title, zoneDuration);
        // Loi ra / nha ve sinh khong phai diem tham quan: khong danh chuong
        if (isNewStop && hasEnteredAnyArea)
        {
            StopVisited?.Invoke();
        }

        hasEnteredAnyArea = true;
    }

    private void TryFinish(Vector3 position)
    {
        if (isFinished || endPad == null)
        {
            return;
        }

        if (!hasReachedEnd)
        {
            Vector3 offset = endPad.position - position;
            offset.y = 0f;
            hasReachedEnd = !areaCulling.IsInTemple && offset.sqrMagnitude <= endPadRadius * endPadRadius;
        }

        if (!hasReachedEnd || visitedCount < areaCount)
        {
            return;
        }

        isFinished = true;
        banner.ShowFinal(GetProgressText(), FINAL_TITLE, FINAL_HINT, finalDuration, finalDelay);
        Finished?.Invoke();
    }

    private int FindFirstZoneWithSameTitle(int index)
    {
        for (int i = 0; i < index; i++)
        {
            if (zones[i] != null && zones[i].Title == zones[index].Title)
            {
                return i;
            }
        }

        return index;
    }

    private int FindZone(Vector3 position)
    {
        for (int i = 0; i < zones.Length; i++)
        {
            if (IsInside(i, position, 0f))
            {
                return i;
            }
        }

        return NONE;
    }

    private bool IsInside(int index, Vector3 position, float margin)
    {
        TourZone zone = zones[index];
        return zone != null && zone.IsInTemple == areaCulling.IsInTemple && zone.Contains(position, margin);
    }

    private string GetProgressText()
    {
        return string.Format(PROGRESS_FORMAT, visitedCount, areaCount);
    }

    private bool HasReferences()
    {
        return areaCulling != null && head != null && banner != null && zones != null && zones.Length > 0;
    }
}
