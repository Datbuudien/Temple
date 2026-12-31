using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

// Trong den cho chat, be ngay duoi chan che san va do tho -> dung len be nao thi an hinh be do, roi di thi hien lai.
// Chi tat hinh, collider van con. Chi tinh lai sau moi lan teleport: khong ton Update, va cui nguoi nhin do khong lam be chop tat
public class StandingPadHider : MonoBehaviour
{
    [SerializeField] private TeleportationProvider teleportationProvider;
    [Tooltip("Main Camera cua rig: vi tri dau nguoi choi.")]
    [SerializeField] private Transform head;
    [Tooltip("Hinh cua cac be can an. Them / sinh lai be thi chay lai menu Hide Pad Under Player.")]
    [SerializeField] private Renderer[] padRenderers;
    [Tooltip("Be cach nguoi choi duoi muc nay theo phuong ngang (m) = dang dung tren no.")]
    [Min(0.1f)]
    [SerializeField] private float standingRadius = 0.6f;

    private Renderer hiddenPad;

    void Awake()
    {
        if (!HasReferences())
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(StandingPadHider)} on '{name}' needs Teleportation Provider, Head and Pad Renderers assigned in the Inspector. Component disabled.", this);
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

        teleportationProvider.locomotionEnded += OnTeleportEnded;
    }

    void OnDisable()
    {
        if (!HasReferences())
        {
            return;
        }

        teleportationProvider.locomotionEnded -= OnTeleportEnded;
        SetHiddenPad(null);
    }

    // Public cho ban xem tren may tinh (CastBindings): may tinh khong co su kien teleport
    public void Refresh()
    {
        SetHiddenPad(FindStandingPad());
    }

    private void OnTeleportEnded(LocomotionProvider provider)
    {
        Refresh();
    }

    private Renderer FindStandingPad()
    {
        Renderer nearest = null;
        float nearestSqrDistance = standingRadius * standingRadius;
        foreach (Renderer pad in padRenderers)
        {
            // Be bi xoa tay trong scene de lai o trong
            if (pad == null)
            {
                continue;
            }

            Vector3 offset = pad.transform.position - head.position;
            offset.y = 0f;
            if (offset.sqrMagnitude < nearestSqrDistance)
            {
                nearestSqrDistance = offset.sqrMagnitude;
                nearest = pad;
            }
        }

        return nearest;
    }

    private void SetHiddenPad(Renderer pad)
    {
        if (hiddenPad != null)
        {
            hiddenPad.enabled = true;
        }

        hiddenPad = pad;
        if (hiddenPad != null)
        {
            hiddenPad.enabled = false;
        }
    }

    private bool HasReferences()
    {
        return teleportationProvider != null && head != null && padRenderers != null && padRenderers.Length > 0;
    }
}
