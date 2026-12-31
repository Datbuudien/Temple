using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Doi mau be teleport khi tia tro vao. Thay cho Interaction Affordance cua XRI: ban do chay Update + LateUpdate moi frame
// tren TUNG be va gan MaterialPropertyBlock lam SRP Batcher khong gop duoc.
// O day chi chay khi co su kien hover, va doi qua lai 2 material dung chung
public class TeleportPadHighlight : MonoBehaviour
{
    [Tooltip("Teleportation Anchor tren goc be.")]
    [SerializeField] private XRBaseInteractable anchor;
    [SerializeField] private Renderer padRenderer;
    [SerializeField] private Material normalMaterial;
    [Tooltip("Material khi tia tro vao be.")]
    [SerializeField] private Material hoverMaterial;

    public bool IsHovered { get; private set; }

    void Awake()
    {
        if (!HasReferences())
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(TeleportPadHighlight)} on '{name}' needs Anchor, Pad Renderer, Normal Material and Hover Material assigned in the Inspector. Component disabled.", this);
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

        anchor.firstHoverEntered.AddListener(OnFirstHoverEntered);
        anchor.lastHoverExited.AddListener(OnLastHoverExited);
    }

    void OnDisable()
    {
        if (!HasReferences())
        {
            return;
        }

        anchor.firstHoverEntered.RemoveListener(OnFirstHoverEntered);
        anchor.lastHoverExited.RemoveListener(OnLastHoverExited);
        SetHovered(false);
    }

    // Public cho ban xem tren may tinh (CastBindings): be sang theo tia cua kinh
    public void SetHovered(bool hovered)
    {
        IsHovered = hovered;
        padRenderer.sharedMaterial = hovered ? hoverMaterial : normalMaterial;
    }

    private void OnFirstHoverEntered(HoverEnterEventArgs args)
    {
        SetHovered(true);
    }

    private void OnLastHoverExited(HoverExitEventArgs args)
    {
        SetHovered(false);
    }

    private bool HasReferences()
    {
        return anchor != null && padRenderer != null && normalMaterial != null && hoverMaterial != null;
    }
}
