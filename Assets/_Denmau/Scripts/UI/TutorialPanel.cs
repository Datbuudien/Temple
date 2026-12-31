using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

// Huong dan cho nguoi moi luc vao app: moi buoc day 1 thao tac, nut Next bam duoc bat ki luc nao (khong ep lam dung moi cho qua).
// Lam dung viec cua buoc (teleport, mo / dong menu A, bam Y, bop co trai) thi tu qua buoc. Menu nut A mo lai huong dan tu dau.
// Menu nut A gan mat hon nen che bang: menu mo thi bang tam an, dong menu thi hien lai
// Bang troi lo lung truoc mat va chi duoi theo khi nguoi choi quay di xa / vua teleport: bam chat theo dau gay chong mat
public class TutorialPanel : MonoBehaviour
{
    private const string STEP_FORMAT = "Bước {0}/{1}";
    private const float MIN_FORWARD_SQR = 0.001f;
    // Toi gan dung cho thi dung duoi theo (m)
    private const float SETTLE_DISTANCE = 0.02f;
    // Vua tu qua buoc thi bo qua nut Next trong chut nay (giay): bop co trai vao Next vua bat den pin vua bam nut -> nhay 2 buoc
    private const float NEXT_GUARD_DURATION = 0.6f;

    [Serializable]
    private struct TutorialStep
    {
        public string title;
        [TextArea(2, 6)] public string body;
        [Tooltip("Viec can lam, hien trong khung noi bat.")]
        [TextArea(1, 3)] public string action;
        [Tooltip("Lam viec nay thi tu qua buoc (nut Next luon bam duoc). Press Next = chi qua bang nut Next.")]
        public TutorialAction completeOn;
        [Tooltip("Chu tren nut Next.")]
        public string nextLabel;
    }

    [SerializeField] private InputReader inputReader;
    [SerializeField] private VrMenuPanel menuPanel;
    [SerializeField] private TeleportationProvider teleportationProvider;
    [Tooltip("Main Camera cua rig.")]
    [SerializeField] private Transform head;
    [Tooltip("Canvas World Space cua bang huong dan.")]
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text bodyText;
    [SerializeField] private TMP_Text actionText;
    [SerializeField] private TMP_Text stepText;
    [Tooltip("Phan to vang cua thanh tien do: keo anchorMax.x theo buoc.")]
    [SerializeField] private RectTransform progressFill;
    [SerializeField] private Button nextButton;
    [SerializeField] private TMP_Text nextLabel;
    [SerializeField] private Button skipButton;
    [SerializeField] private TutorialStep[] steps;
    [Tooltip("Hien huong dan moi lan vao app (moi khach tham quan la nguoi moi).")]
    [SerializeField] private bool showOnStart = true;
    [Tooltip("Khoang cach tu mat toi bang (m). Xa hon menu nut A de menu mo ra nam truoc bang.")]
    [SerializeField] private float distance = 1.3f;
    [Tooltip("Do cao so voi tam mat (m).")]
    [SerializeField] private float heightOffset = 0.12f;
    [Tooltip("Quay dau lech khoi bang qua goc nay (do) thi bang troi theo.")]
    [SerializeField] private float followAngle = 35f;
    [Tooltip("Khoang cach / do cao lech qua muc nay (m, vd vua teleport) thi bang troi theo.")]
    [SerializeField] private float followSlack = 0.6f;
    [Tooltip("Do nhanh khi troi theo (lon = nhanh).")]
    [SerializeField] private float followSpeed = 4f;

    private int currentStep;
    private bool isFollowing;
    // Tach khoi panelRoot.activeSelf: bang co the dang tam an vi menu mo nhung huong dan van chay
    private bool isRunning;
    private float ignoreNextUntil;

    // Khach bam het cac buoc hoac bo qua (NarrationPlayer nghe de tu phat thuyet minh)
    public event Action Completed;

    public bool IsOpen => isRunning;

    void Awake()
    {
        if (!HasReferences())
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(TutorialPanel)} on '{name}' needs InputReader, Menu Panel, Teleportation Provider, Head, Panel Root, all texts, Progress Fill, both buttons and at least 1 step assigned in the Inspector. Component disabled.", this);
#endif
            enabled = false;
            return;
        }

        nextButton.onClick.AddListener(OnNextClicked);
        skipButton.onClick.AddListener(OnSkipClicked);
        panelRoot.SetActive(false);
    }

    void OnEnable()
    {
        if (!HasReferences())
        {
            return;
        }

        menuPanel.OpenChanged += OnMenuOpenChanged;
        inputReader.MinimapTogglePressed += OnMinimapTogglePressed;
        inputReader.FlashlightTogglePressed += OnFlashlightTogglePressed;
        teleportationProvider.locomotionEnded += OnTeleportEnded;
    }

    void OnDisable()
    {
        if (!HasReferences())
        {
            return;
        }

        menuPanel.OpenChanged -= OnMenuOpenChanged;
        inputReader.MinimapTogglePressed -= OnMinimapTogglePressed;
        inputReader.FlashlightTogglePressed -= OnFlashlightTogglePressed;
        teleportationProvider.locomotionEnded -= OnTeleportEnded;
    }

    void Start()
    {
        if (showOnStart)
        {
            Show();
        }
    }

    // Sau khi rig da di chuyen trong frame
    void LateUpdate()
    {
        if (!panelRoot.activeSelf)
        {
            return;
        }

        FollowHead(false);
    }

    void OnDestroy()
    {
        if (nextButton != null)
        {
            nextButton.onClick.RemoveAllListeners();
        }

        if (skipButton != null)
        {
            skipButton.onClick.RemoveAllListeners();
        }
    }

    public void Show()
    {
        if (!enabled)
        {
            return;
        }

        isRunning = true;
        panelRoot.SetActive(!menuPanel.IsOpen);
        ShowStep(0);
        FollowHead(true);
    }

    public void Hide()
    {
        isRunning = false;
        if (panelRoot != null)
        {
            panelRoot.SetActive(false);
        }
    }

    private void OnNextClicked()
    {
        if (Time.unscaledTime < ignoreNextUntil)
        {
            return;
        }

        GoToNextStep();
    }

    private void OnSkipClicked()
    {
        Complete();
    }

    private void OnMenuOpenChanged(bool isMenuOpen)
    {
        if (!isRunning || panelRoot == null)
        {
            return;
        }

        panelRoot.SetActive(!isMenuOpen);
        if (isMenuOpen)
        {
            return;
        }

        // Nguoi choi co the da xoay / teleport trong luc menu mo: dat lai bang truoc mat
        FollowHead(true);
        TryComplete(TutorialAction.OpenMenu);
    }

    private void OnMinimapTogglePressed()
    {
        TryComplete(TutorialAction.OpenMap);
    }

    private void OnFlashlightTogglePressed()
    {
        TryComplete(TutorialAction.ToggleFlashlight);
    }

    private void OnTeleportEnded(LocomotionProvider provider)
    {
        TryComplete(TutorialAction.Teleport);
    }

    private void TryComplete(TutorialAction action)
    {
        if (!isRunning || steps[currentStep].completeOn != action)
        {
            return;
        }

        GoToNextStep();
        ignoreNextUntil = Time.unscaledTime + NEXT_GUARD_DURATION;
    }

    private void GoToNextStep()
    {
        if (currentStep + 1 >= steps.Length)
        {
            Complete();
            return;
        }

        ShowStep(currentStep + 1);
    }

    private void Complete()
    {
        Hide();
        Completed?.Invoke();
    }

    private void ShowStep(int index)
    {
        currentStep = index;
        TutorialStep step = steps[index];
        titleText.text = step.title;
        bodyText.text = step.body;
        actionText.text = step.action;
        nextLabel.text = step.nextLabel;
        stepText.text = string.Format(STEP_FORMAT, index + 1, steps.Length);
        progressFill.anchorMax = new Vector2((index + 1f) / steps.Length, 1f);
    }

    private void FollowHead(bool snap)
    {
        Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        if (forward.sqrMagnitude < MIN_FORWARD_SQR)
        {
            forward = Vector3.ProjectOnPlane(head.up, Vector3.up);
        }

        forward.Normalize();
        Vector3 target = head.position + forward * distance + Vector3.up * heightOffset;
        Transform panel = panelRoot.transform;
        if (!snap && !isFollowing)
        {
            Vector3 toPanel = Vector3.ProjectOnPlane(panel.position - head.position, Vector3.up);
            bool turnedAway = Vector3.Angle(forward, toPanel) > followAngle;
            bool movedAway = Mathf.Abs(toPanel.magnitude - distance) > followSlack;
            // Frame dau app co the chua co tu the dau (bang dat sat san), hoac nguoi choi ngoi xuong / dung len
            bool heightChanged = Mathf.Abs(panel.position.y - target.y) > followSlack;
            if (!turnedAway && !movedAway && !heightChanged)
            {
                return;
            }

            isFollowing = true;
        }

        Quaternion targetRotation = Quaternion.LookRotation(forward, Vector3.up);
        if (snap)
        {
            panel.SetPositionAndRotation(target, targetRotation);
            isFollowing = false;
            return;
        }

        float blend = 1f - Mathf.Exp(-followSpeed * Time.deltaTime);
        panel.SetPositionAndRotation(Vector3.Lerp(panel.position, target, blend), Quaternion.Slerp(panel.rotation, targetRotation, blend));
        if ((panel.position - target).sqrMagnitude < SETTLE_DISTANCE * SETTLE_DISTANCE)
        {
            isFollowing = false;
        }
    }

    private bool HasReferences()
    {
        return inputReader != null && menuPanel != null && teleportationProvider != null && head != null && panelRoot != null
            && titleText != null && bodyText != null && actionText != null && stepText != null && progressFill != null
            && nextButton != null && nextLabel != null
            && skipButton != null && steps != null && steps.Length > 0;
    }
}
