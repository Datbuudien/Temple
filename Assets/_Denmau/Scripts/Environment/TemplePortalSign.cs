using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

// Bien qua khu (vao den chinh / ra ngoai san): tro tia tay cam vao bien va bop co nhu bam nut menu thi sang khu kia.
// Khong con la diem teleport (nguoi dung yeu cau 18/12/2026): tia teleport khong dung vao bien, nguoi moi khoi phai hoc ngam
public class TemplePortalSign : MonoBehaviour
{
    [Tooltip("Nut UI phu kin bien (anh trong suot), tia tay cam bam vao day.")]
    [SerializeField] private Button button;
    [SerializeField] private TeleportationProvider teleportationProvider;
    [Tooltip("Noi nguoi choi dap xuong o khu kia (huong cua object = huong nhin khi toi).")]
    [SerializeField] private Transform destination;

    // TempleAreaCulling nghe de mo den va doi khu
    public event Action Used;

    public Transform Destination => destination;

    void Awake()
    {
        if (button == null || teleportationProvider == null || destination == null)
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(TemplePortalSign)} on '{name}' needs Button, Teleportation Provider and Destination assigned in the Inspector. Component disabled.", this);
#endif
            enabled = false;
            return;
        }

        button.onClick.AddListener(OnClicked);
    }

    void OnDestroy()
    {
        if (button != null)
        {
            button.onClick.RemoveListener(OnClicked);
        }
    }

    private void OnClicked()
    {
        if (!enabled)
        {
            return;
        }

        // Bao truoc khi xep yeu cau: TempleAreaCulling dat do tre (mo den) kip cho chinh lan dich chuyen nay
        Used?.Invoke();
        TeleportRequest request = new TeleportRequest
        {
            destinationPosition = destination.position,
            destinationRotation = destination.rotation,
            requestTime = Time.time,
            matchOrientation = MatchOrientation.TargetUpAndForward,
        };
        teleportationProvider.QueueTeleportRequest(request);
    }
}
