using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Be teleport chi hien khi dang ngam (day can ra tia teleport), luc dao quanh khong bi be rai khap san.
// Starter Assets bat / tat object Teleport Interactor theo nut: nghe registered / unregistered cua interactor thay vi doc input.
// Dung forceRenderingOff chu khong dung enabled: StandingPadHider dang dung enabled, 2 ben khong de len nhau.
// Chi tat hinh, collider van con nen tia van trung be ngay frame dau
public class TeleportPadVisibility : MonoBehaviour
{
    [Tooltip("Teleport Interactor cua 2 tay cam (con cua Left / Right Controller).")]
    [SerializeField] private XRBaseInteractor[] teleportInteractors;
    [Tooltip("Hinh cac be can an. Them / sinh lai be thi chay lai menu Show Pads Only When Aiming.")]
    [SerializeField] private Renderer[] padRenderers;

    public bool ArePadsVisible { get; private set; }

    void Awake()
    {
        if (!HasReferences())
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(TeleportPadVisibility)} on '{name}' needs Teleport Interactors and Pad Renderers assigned in the Inspector. Component disabled.", this);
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

        foreach (XRBaseInteractor interactor in teleportInteractors)
        {
            if (interactor == null)
            {
                continue;
            }

            interactor.registered += OnInteractorRegistered;
            interactor.unregistered += OnInteractorUnregistered;
        }

        SetPadsVisible(IsAnyAiming(null));
    }

    void OnDisable()
    {
        if (!HasReferences())
        {
            return;
        }

        foreach (XRBaseInteractor interactor in teleportInteractors)
        {
            // Luc doi scene interactor co the da bi huy truoc
            if (ReferenceEquals(interactor, null))
            {
                continue;
            }

            interactor.registered -= OnInteractorRegistered;
            interactor.unregistered -= OnInteractorUnregistered;
        }

        SetPadsVisible(true);
    }

    // Public cho ban xem tren may tinh (CastBindings): be hien / an theo kinh
    public void SetPadsVisible(bool visible)
    {
        ArePadsVisible = visible;
        foreach (Renderer pad in padRenderers)
        {
            // Be bi xoa tay trong scene de lai o trong
            if (pad != null)
            {
                pad.forceRenderingOff = !visible;
            }
        }
    }

    private void OnInteractorRegistered(InteractorRegisteredEventArgs args)
    {
        SetPadsVisible(true);
    }

    // Luc nay interactor dang tat van co the bao isActiveAndEnabled: bo qua no, chi xet tay con lai
    private void OnInteractorUnregistered(InteractorUnregisteredEventArgs args)
    {
        SetPadsVisible(IsAnyAiming(args.interactorObject as XRBaseInteractor));
    }

    private bool IsAnyAiming(XRBaseInteractor leaving)
    {
        foreach (XRBaseInteractor interactor in teleportInteractors)
        {
            if (interactor != null && interactor != leaving && interactor.isActiveAndEnabled)
            {
                return true;
            }
        }

        return false;
    }

    private bool HasReferences()
    {
        return teleportInteractors != null && teleportInteractors.Length > 0 && padRenderers != null && padRenderers.Length > 0;
    }
}
