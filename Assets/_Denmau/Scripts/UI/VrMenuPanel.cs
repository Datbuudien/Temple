using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Menu VR: nut A tay cam phai (InputReader.MenuTogglePressed) bat/tat bang chon buoi, thuyet minh, xem lai huong dan
// + nut Quit thoat app (hoi lai truoc khi tat). Dong bang = bam lai nut A.
// Nut thuyet minh / huong dan khong bat buoc: scene cu chua chay menu Setup Visitor Guide van dung duoc
public class VrMenuPanel : MonoBehaviour
{
    private const float MIN_FORWARD_SQR = 0.001f;
    private const string NARRATION_PLAY_TEXT = "Nghe thuyết minh";
    private const string NARRATION_STOP_TEXT = "Dừng thuyết minh";

    [SerializeField] private InputReader inputReader;
    [SerializeField] private TimeOfDayController timeOfDay;
    [Tooltip("Canvas World Space cua menu, TAT san trong scene.")]
    [SerializeField] private GameObject menuRoot;
    [Tooltip("Camera VR (Main Camera trong XR Origin) de dat bang truoc mat.")]
    [SerializeField] private Transform head;
    [SerializeField] private Button morningButton;
    [SerializeField] private Button eveningButton;
    [SerializeField] private Button quitButton;
    [Tooltip("Bang hoi lai truoc khi thoat, phu kin menu, TAT san. De trong thi nut Quit thoat ngay.")]
    [SerializeField] private GameObject quitConfirmRoot;
    [Tooltip("Nut dong y thoat trong bang hoi lai.")]
    [SerializeField] private Button quitConfirmButton;
    [Tooltip("Nut o lai trong bang hoi lai.")]
    [SerializeField] private Button quitCancelButton;
    [Tooltip("Nut bat / tat thuyet minh (to sang khi dang phat). De trong neu khong dung.")]
    [SerializeField] private Button narrationButton;
    [Tooltip("Chu tren nut thuyet minh, doi Play / Stop theo trang thai. De trong thi chi doi mau.")]
    [SerializeField] private TMP_Text narrationLabel;
    [SerializeField] private NarrationPlayer narration;
    [Tooltip("Nut mo lai huong dan tu dau. De trong neu khong dung.")]
    [SerializeField] private Button tutorialButton;
    [SerializeField] private TutorialPanel tutorial;
    [Tooltip("Khoang cach tu dau nguoi choi toi bang UI (m). Trong den chat nen de gan de bang khong lun vao tuong.")]
    [SerializeField] private float distance = 0.8f;
    [Tooltip("Bang dang mo nhung o xa hon muc nay (vua teleport di) thi nut A dua bang ve truoc mat thay vi dong (m).")]
    [SerializeField] private float leftBehindDistance = 2f;
    [Tooltip("Do lech chieu cao so voi tam mat (m). Am = thap hon tam mat.")]
    [SerializeField] private float heightOffset = -0.1f;
    [SerializeField] private Color normalColor = new Color(0.22f, 0.27f, 0.35f, 1f);
    [Tooltip("Mau o buoi dang duoc chon.")]
    [SerializeField] private Color selectedColor = new Color(0.2f, 0.55f, 0.9f, 1f);
    [Tooltip("Mau khi tia laser tro vao o (sang han de de nhin).")]
    [SerializeField] private Color hoverColor = new Color(0.55f, 0.85f, 1f, 1f);
    [SerializeField] private Color pressedColor = new Color(0.9f, 0.97f, 1f, 1f);
    [SerializeField] private Color quitColor = new Color(0.75f, 0.2f, 0.2f, 1f);
    [SerializeField] private Color quitHoverColor = new Color(1f, 0.5f, 0.45f, 1f);
    [Tooltip("Thoi gian chuyen mau khi tro vao / roi khoi o (giay).")]
    [SerializeField] private float colorFadeDuration = 0.05f;

    // Bang huong dan nghe de tam an khi menu mo (menu gan hon, che mat bang)
    public event Action<bool> OpenChanged;

    public bool IsOpen => menuRoot != null && menuRoot.activeSelf;

    void Awake()
    {
        if (!HasReferences())
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(VrMenuPanel)} on '{name}' needs InputReader, Time Of Day, Menu Root, Head and all 3 buttons assigned in the Inspector. Component disabled.", this);
#endif
            enabled = false;
            return;
        }

        morningButton.onClick.AddListener(OnMorningClicked);
        eveningButton.onClick.AddListener(OnEveningClicked);
        quitButton.onClick.AddListener(OnQuitClicked);
        ApplyColors(quitButton, quitColor, quitHoverColor);
        if (HasQuitConfirm())
        {
            quitConfirmButton.onClick.AddListener(OnQuitConfirmed);
            quitCancelButton.onClick.AddListener(OnQuitCancelled);
        }

        if (HasNarration())
        {
            narrationButton.onClick.AddListener(OnNarrationClicked);
            ApplyColors(narrationButton, normalColor, hoverColor);
        }

        if (HasTutorial())
        {
            tutorialButton.onClick.AddListener(OnTutorialClicked);
            ApplyColors(tutorialButton, normalColor, hoverColor);
        }

        menuRoot.SetActive(false);
    }

    void OnEnable()
    {
        if (!HasReferences())
        {
            return;
        }

        inputReader.MenuTogglePressed += OnMenuTogglePressed;
        timeOfDay.TimeOfDayChanged += OnTimeOfDayChanged;
        if (HasNarration())
        {
            narration.PlayingChanged += OnNarrationPlayingChanged;
        }
    }

    void OnDisable()
    {
        if (!HasReferences())
        {
            return;
        }

        inputReader.MenuTogglePressed -= OnMenuTogglePressed;
        timeOfDay.TimeOfDayChanged -= OnTimeOfDayChanged;
        if (HasNarration())
        {
            narration.PlayingChanged -= OnNarrationPlayingChanged;
        }

        Close();
    }

    // TimeOfDayController dat buoi dau trong Awake, co the truoc khi menu kip dang ky -> doc lai o day
    void Start()
    {
        HighlightTimeOfDay(timeOfDay.Current);
        if (HasNarration())
        {
            ShowNarrationState(narration.IsPlaying);
        }
    }

    void OnDestroy()
    {
        RemoveListeners(morningButton);
        RemoveListeners(eveningButton);
        RemoveListeners(quitButton);
        RemoveListeners(quitConfirmButton);
        RemoveListeners(quitCancelButton);
        RemoveListeners(narrationButton);
        RemoveListeners(tutorialButton);
    }

    public void Open()
    {
        PlaceInFrontOfHead();
        // Lan truoc co the dong menu giua luc dang hoi thoat: mo lai phai thay menu binh thuong
        ShowQuitConfirm(false);
        menuRoot.SetActive(true);
        OpenChanged?.Invoke(true);
    }

    public void Close()
    {
        if (menuRoot == null || !menuRoot.activeSelf)
        {
            return;
        }

        menuRoot.SetActive(false);
        OpenChanged?.Invoke(false);
    }

    private void OnMenuTogglePressed()
    {
        if (IsOpen && !IsLeftBehind())
        {
            Close();
            return;
        }

        Open();
    }

    private bool IsLeftBehind()
    {
        return (menuRoot.transform.position - head.position).sqrMagnitude > leftBehindDistance * leftBehindDistance;
    }

    private void OnMorningClicked()
    {
        timeOfDay.TransitionTo(TimeOfDay.Morning);
    }

    private void OnEveningClicked()
    {
        timeOfDay.TransitionTo(TimeOfDay.Evening);
    }

    private void OnNarrationClicked()
    {
        narration.Toggle();
    }

    // Dong menu de bang huong dan hien ra khong bi menu che
    private void OnTutorialClicked()
    {
        Close();
        tutorial.Show();
    }

    private void OnNarrationPlayingChanged(bool isPlaying)
    {
        ShowNarrationState(isPlaying);
    }

    private void ShowNarrationState(bool isPlaying)
    {
        ApplyColors(narrationButton, isPlaying ? selectedColor : normalColor, hoverColor);
        if (narrationLabel != null)
        {
            narrationLabel.text = isPlaying ? NARRATION_STOP_TEXT : NARRATION_PLAY_TEXT;
        }
    }

    private void OnQuitClicked()
    {
        if (HasQuitConfirm())
        {
            ShowQuitConfirm(true);
            return;
        }

        Quit();
    }

    private void OnQuitConfirmed()
    {
        Quit();
    }

    private void OnQuitCancelled()
    {
        ShowQuitConfirm(false);
    }

    private void ShowQuitConfirm(bool show)
    {
        if (quitConfirmRoot != null)
        {
            quitConfirmRoot.SetActive(show);
        }
    }

    private void Quit()
    {
        Close();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void OnTimeOfDayChanged(TimeOfDay newTimeOfDay)
    {
        HighlightTimeOfDay(newTimeOfDay);
    }

    private void HighlightTimeOfDay(TimeOfDay current)
    {
        ApplyColors(morningButton, current == TimeOfDay.Morning ? selectedColor : normalColor, hoverColor);
        ApplyColors(eveningButton, current == TimeOfDay.Evening ? selectedColor : normalColor, hoverColor);
    }

    // Dat bang theo huong nhin ngang (bo goc cui/ngua) de bang luon dung thang
    private void PlaceInFrontOfHead()
    {
        Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        if (forward.sqrMagnitude < MIN_FORWARD_SQR)
        {
            forward = Vector3.ProjectOnPlane(head.up, Vector3.up);
        }

        forward.Normalize();
        menuRoot.transform.SetPositionAndRotation(
            head.position + forward * distance + Vector3.up * heightOffset,
            Quaternion.LookRotation(forward, Vector3.up));
    }

    // Color Tint NHAN voi mau Image -> Image de trang, mau that nam het trong ColorBlock thi hover moi sang hon nen duoc.
    // selectedColor = normal: sau khi bam, EventSystem giu nut o trang thai Selected -> khong de dinh mau
    private void ApplyColors(Button button, Color normal, Color hover)
    {
        if (button.image != null)
        {
            button.image.color = Color.white;
        }

        ColorBlock colors = button.colors;
        colors.normalColor = normal;
        colors.selectedColor = normal;
        colors.highlightedColor = hover;
        colors.pressedColor = pressedColor;
        colors.colorMultiplier = 1f;
        colors.fadeDuration = colorFadeDuration;
        button.colors = colors;
        button.transition = Selectable.Transition.ColorTint;
    }

    private bool HasReferences()
    {
        return inputReader != null && timeOfDay != null && menuRoot != null && head != null
            && morningButton != null && eveningButton != null && quitButton != null;
    }

    private bool HasQuitConfirm()
    {
        return quitConfirmRoot != null && quitConfirmButton != null && quitCancelButton != null;
    }

    private bool HasNarration()
    {
        return narrationButton != null && narration != null;
    }

    private bool HasTutorial()
    {
        return tutorialButton != null && tutorial != null;
    }

    private static void RemoveListeners(Button button)
    {
        if (button != null)
        {
            button.onClick.RemoveAllListeners();
        }
    }
}
