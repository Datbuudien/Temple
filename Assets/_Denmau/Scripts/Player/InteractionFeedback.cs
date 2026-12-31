using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.UI;

// Phan hoi khi bam: rung dung tay vua thao tac + tieng nho. Nghe thang XRUIInputModule nen moi nut (menu, huong dan, bien cong) deu co,
// khong phai gan tung nut. Rung luc ngam / dap len be da co san trong Teleport Interactor cua Starter Assets, o day chi them tieng
public class InteractionFeedback : MonoBehaviour
{
    [Header("Nguon su kien")]
    [Tooltip("Input module tren EventSystem.")]
    [SerializeField] private XRUIInputModule uiInputModule;
    [SerializeField] private InputReader inputReader;
    [SerializeField] private TeleportationProvider teleportationProvider;
    [Tooltip("Khong bat buoc: tieng chuong khi toi khu moi.")]
    [SerializeField] private TourGuide tourGuide;
    [Tooltip("Khong bat buoc: dang thuyet minh thi khong danh chuong de len giong doc.")]
    [SerializeField] private NarrationPlayer narration;
    [Tooltip("Cac nut can rung khi tia tro vao. Them nut moi thi chay lai menu Setup Visitor Guide.")]
    [SerializeField] private Button[] buttons;

    [Header("Rung")]
    [SerializeField] private HapticImpulsePlayer leftHaptics;
    [SerializeField] private HapticImpulsePlayer rightHaptics;
    [Range(0f, 1f)]
    [SerializeField] private float hoverAmplitude = 0.15f;
    [Min(0f)]
    [SerializeField] private float hoverDuration = 0.02f;
    [Range(0f, 1f)]
    [SerializeField] private float pressAmplitude = 0.45f;
    [Min(0f)]
    [SerializeField] private float pressDuration = 0.05f;

    [Header("Tieng")]
    [Tooltip("AudioSource 2D rieng, khong nam trong danh sach tat tieng cua NarrationPlayer.")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip hoverClip;
    [SerializeField] private AudioClip clickClip;
    [SerializeField] private AudioClip teleportClip;
    [SerializeField] private AudioClip newStopClip;
    [SerializeField] private AudioClip finishClip;
    [Range(0f, 1f)]
    [SerializeField] private float hoverVolume = 0.25f;
    [Range(0f, 1f)]
    [SerializeField] private float clickVolume = 0.6f;
    [Range(0f, 1f)]
    [SerializeField] private float teleportVolume = 0.35f;
    [Range(0f, 1f)]
    [SerializeField] private float bellVolume = 0.5f;

    void Awake()
    {
        if (!HasReferences())
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(InteractionFeedback)} on '{name}' needs UI Input Module, InputReader, Teleportation Provider, both Haptics, Buttons and Audio Source assigned in the Inspector (run Setup Visitor Guide). Component disabled.", this);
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

        uiInputModule.pointerEnter += OnPointerEnter;
        uiInputModule.pointerClick += OnPointerClick;
        inputReader.MenuTogglePressed += OnMenuTogglePressed;
        inputReader.MinimapTogglePressed += OnMinimapTogglePressed;
        inputReader.FlashlightTogglePressed += OnFlashlightTogglePressed;
        teleportationProvider.locomotionEnded += OnTeleportEnded;
        if (tourGuide != null)
        {
            tourGuide.StopVisited += OnStopVisited;
            tourGuide.Finished += OnTourFinished;
        }
    }

    void OnDisable()
    {
        if (!HasReferences())
        {
            return;
        }

        uiInputModule.pointerEnter -= OnPointerEnter;
        uiInputModule.pointerClick -= OnPointerClick;
        inputReader.MenuTogglePressed -= OnMenuTogglePressed;
        inputReader.MinimapTogglePressed -= OnMinimapTogglePressed;
        inputReader.FlashlightTogglePressed -= OnFlashlightTogglePressed;
        teleportationProvider.locomotionEnded -= OnTeleportEnded;
        if (tourGuide != null)
        {
            tourGuide.StopVisited -= OnStopVisited;
            tourGuide.Finished -= OnTourFinished;
        }
    }

    // Module bao cho ca chu, nen va moi object cha: chi phan hoi khi vao dung nut
    private void OnPointerEnter(GameObject target, PointerEventData eventData)
    {
        if (!IsButton(target))
        {
            return;
        }

        Vibrate(GetHaptics(eventData), hoverAmplitude, hoverDuration);
        Play(hoverClip, hoverVolume);
    }

    private void OnPointerClick(GameObject target, PointerEventData eventData)
    {
        Vibrate(GetHaptics(eventData), pressAmplitude, pressDuration);
        Play(clickClip, clickVolume);
    }

    private void OnMenuTogglePressed()
    {
        Vibrate(rightHaptics, pressAmplitude, pressDuration);
        Play(clickClip, clickVolume);
    }

    private void OnMinimapTogglePressed()
    {
        Vibrate(leftHaptics, pressAmplitude, pressDuration);
        Play(clickClip, clickVolume);
    }

    private void OnFlashlightTogglePressed()
    {
        Vibrate(leftHaptics, pressAmplitude, pressDuration);
        Play(clickClip, clickVolume);
    }

    private void OnTeleportEnded(LocomotionProvider provider)
    {
        Play(teleportClip, teleportVolume);
    }

    private void OnStopVisited()
    {
        PlayBell(newStopClip);
    }

    private void OnTourFinished()
    {
        PlayBell(finishClip);
    }

    private void PlayBell(AudioClip clip)
    {
        if (narration != null && narration.IsPlaying)
        {
            return;
        }

        Play(clip, bellVolume);
    }

    private void Play(AudioClip clip, float volume)
    {
        if (clip != null)
        {
            audioSource.PlayOneShot(clip, volume);
        }
    }

    private bool IsButton(GameObject target)
    {
        foreach (Button button in buttons)
        {
            if (button != null && button.gameObject == target)
            {
                return true;
            }
        }

        return false;
    }

    // Chuot trong Editor khong co interactor: khong rung
    private HapticImpulsePlayer GetHaptics(PointerEventData eventData)
    {
        TrackedDeviceEventData trackedEvent = eventData as TrackedDeviceEventData;
        XRBaseInteractor interactor = trackedEvent != null ? trackedEvent.interactor as XRBaseInteractor : null;
        if (interactor == null)
        {
            return null;
        }

        return interactor.handedness == InteractorHandedness.Left ? leftHaptics : rightHaptics;
    }

    private static void Vibrate(HapticImpulsePlayer haptics, float amplitude, float duration)
    {
        if (haptics != null)
        {
            haptics.SendHapticImpulse(amplitude, duration);
        }
    }

    private bool HasReferences()
    {
        return uiInputModule != null && inputReader != null && teleportationProvider != null && leftHaptics != null && rightHaptics != null
            && buttons != null && audioSource != null;
    }
}
