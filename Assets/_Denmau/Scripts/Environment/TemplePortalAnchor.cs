using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

// Cong dich chuyen: ngam vao be o day nhung toi noi khac. XRI luon keo dau tia + vong tron ve Teleport Anchor Transform,
// nen o do phai la chinh cai be; neu dat diem den vao do thi tia bay toi diem den thay vi nam tren be
public class TemplePortalAnchor : TeleportationAnchor
{
    [Tooltip("Noi nguoi choi dap xuong. Teleport Anchor Transform cua be thi de nguyen la chinh cai be.")]
    [SerializeField] private Transform destination;

    protected override void Awake()
    {
        base.Awake();
        if (destination == null)
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(TemplePortalAnchor)} on '{name}' needs Destination assigned in the Inspector. Component disabled.", this);
#endif
            enabled = false;
        }
    }

    protected override bool GenerateTeleportRequest(IXRInteractor interactor, RaycastHit raycastHit, ref TeleportRequest teleportRequest)
    {
        if (destination == null)
        {
            return false;
        }

        teleportRequest.destinationPosition = destination.position;
        teleportRequest.destinationRotation = destination.rotation;
        return true;
    }
}
