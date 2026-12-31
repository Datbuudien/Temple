using TMPro;
using UnityEngine;

// Bang ten khu hien vai giay truoc mat khi buoc vao 1 khu roi tu mo di (kieu thong bao khu vuc trong game), va loi ket cuoi lo trinh.
// Khong co nut va khong nhan tia: khach khong phai lam gi.
// Bang huong dan / menu nut A dang mo thi doi (khong tinh gio) de cac bang khong chong len nhau
public class TourBanner : MonoBehaviour
{
    private const float MIN_FORWARD_SQR = 0.001f;

    [Tooltip("Main Camera cua rig.")]
    [SerializeField] private Transform head;
    [SerializeField] private VrMenuPanel menuPanel;
    [SerializeField] private TutorialPanel tutorial;
    [Tooltip("Canvas World Space cua bang, tat san.")]
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private CanvasGroup canvasGroup;
    [Header("Ten khu")]
    [SerializeField] private GameObject zoneGroup;
    [SerializeField] private TMP_Text zoneText;
    [Header("Loi ket")]
    [SerializeField] private GameObject finalGroup;
    [SerializeField] private TMP_Text progressText;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text hintText;
    [Tooltip("Khoang cach tu mat toi bang (m).")]
    [SerializeField] private float distance = 1.3f;
    [Tooltip("Do cao so voi tam mat (m).")]
    [SerializeField] private float heightOffset = 0.1f;
    [Tooltip("Thoi gian hien ro / mo di (giay).")]
    [Min(0.01f)]
    [SerializeField] private float fadeDuration = 0.35f;

    private float delayRemaining;
    private float timeRemaining;
    private float elapsed;
    // Loi ket cho ten khu dang hien tat han roi moi hien
    private bool isFinalPending;
    private float finalDuration;
    private float finalDelay;
    // Dang hien loi ket: khong de ten khu de mat
    private bool isFinalMessage;

    void Awake()
    {
        if (!HasReferences())
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(TourBanner)} on '{name}' needs Head, Menu Panel, Tutorial, Panel Root, Canvas Group, both groups and all 4 texts assigned in the Inspector. Component disabled.", this);
#endif
            enabled = false;
            return;
        }

        panelRoot.SetActive(false);
    }

    void Update()
    {
        if (timeRemaining <= 0f)
        {
            if (!isFinalPending)
            {
                return;
            }

            isFinalPending = false;
            isFinalMessage = true;
            StartMessage(finalDuration, finalDelay);
        }

        if (menuPanel.IsOpen || tutorial.IsOpen)
        {
            panelRoot.SetActive(false);
            return;
        }

        if (delayRemaining > 0f)
        {
            delayRemaining -= Time.deltaTime;
            return;
        }

        if (!panelRoot.activeSelf)
        {
            PlaceInFrontOfHead();
            elapsed = 0f;
            panelRoot.SetActive(true);
        }

        elapsed += Time.deltaTime;
        timeRemaining -= Time.deltaTime;
        canvasGroup.alpha = Mathf.Clamp01(Mathf.Min(elapsed, timeRemaining) / fadeDuration);
        if (timeRemaining <= 0f)
        {
            isFinalMessage = false;
            panelRoot.SetActive(false);
        }
    }

    public void Show(string zoneTitle, float duration)
    {
        if (!enabled || isFinalMessage)
        {
            return;
        }

        zoneText.text = zoneTitle;
        StartMessage(duration, 0f);
    }

    public void ShowFinal(string progress, string title, string hint, float duration, float delay)
    {
        if (!enabled)
        {
            return;
        }

        progressText.text = progress;
        titleText.text = title;
        hintText.text = hint;
        finalDuration = duration;
        finalDelay = delay;
        isFinalPending = true;
    }

    private void StartMessage(float duration, float delay)
    {
        // Tat de lan hien toi dat lai bang truoc mat: vua teleport, bang cu dang o cho dung truoc do
        panelRoot.SetActive(false);
        zoneGroup.SetActive(!isFinalMessage);
        finalGroup.SetActive(isFinalMessage);
        timeRemaining = duration;
        delayRemaining = delay;
    }

    private void PlaceInFrontOfHead()
    {
        Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        if (forward.sqrMagnitude < MIN_FORWARD_SQR)
        {
            forward = Vector3.ProjectOnPlane(head.up, Vector3.up);
        }

        forward.Normalize();
        panelRoot.transform.SetPositionAndRotation(
            head.position + forward * distance + Vector3.up * heightOffset,
            Quaternion.LookRotation(forward, Vector3.up));
    }

    private bool HasReferences()
    {
        return head != null && menuPanel != null && tutorial != null && panelRoot != null && canvasGroup != null
            && zoneGroup != null && zoneText != null && finalGroup != null && progressText != null && titleText != null && hintText != null;
    }
}
