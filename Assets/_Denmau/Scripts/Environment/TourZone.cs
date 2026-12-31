using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// 1 o cua khu tham quan: hinh chu nhat tren mat bang, khach buoc vao thi TourGuide hien ten khu truoc mat.
// Khu khong vuong van (lang mo hinh chu L): ghep nhieu o CUNG TEN, di giua cac o do van la 1 khu.
// Khong dung collider de khong chan tia teleport. Doi ranh khu: keo / xoay object nay hoac sua Size trong Inspector
public class TourZone : MonoBehaviour
{
    [SerializeField] private string title;
    [Tooltip("Chieu rong (truc X) va chieu dai (truc Z) cua o (m).")]
    [SerializeField] private Vector2 size = new Vector2(10f, 10f);
    [Tooltip("Bat = o nam trong den chinh. 2 model chong toa do nen o ngoai san va o trong den co the trung cho: chi tinh o dung ben khach dang dung.")]
    [SerializeField] private bool isInTemple;
    [Tooltip("Tat = chi hien ten khu, khong tinh vao tien do (vd nha ve sinh, loi ra). Khu nhieu o thi lay theo o dau tien.")]
    [SerializeField] private bool isCounted = true;

    public string Title => title;
    public bool IsInTemple => isInTemple;
    public bool IsCounted => isCounted;

    // Chi xet theo phuong ngang: san cao thap khac nhau va khach cao thap khac nhau khong anh huong
    public bool Contains(Vector3 worldPoint, float margin)
    {
        Vector3 local = transform.InverseTransformPoint(worldPoint);
        return Mathf.Abs(local.x) <= size.x * 0.5f + margin && Mathf.Abs(local.z) <= size.y * 0.5f + margin;
    }

#if UNITY_EDITOR
    private const float GIZMO_HEIGHT = 3f;
    private const float GIZMO_FILL_ALPHA = 0.08f;

    void OnDrawGizmos()
    {
        Vector3 center = Vector3.up * (GIZMO_HEIGHT * 0.5f);
        Vector3 box = new Vector3(size.x, GIZMO_HEIGHT, size.y);
        // Khac mau: o trong den ve chong len o ngoai san
        Color color = isInTemple ? Color.cyan : Color.yellow;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = color;
        Gizmos.DrawWireCube(center, box);
        Gizmos.color = new Color(color.r, color.g, color.b, GIZMO_FILL_ALPHA);
        Gizmos.DrawCube(center, box);
        Handles.Label(transform.position + Vector3.up * GIZMO_HEIGHT, title);
    }
#endif
}
