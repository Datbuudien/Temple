using System;
using UnityEngine;
using UnityEngine.InputSystem;

// Noi duy nhat doc PlayerControls.inputactions. Di chuyen / teleport do XR Interaction Toolkit tu xu ly, khong qua day
public class InputReader : MonoBehaviour
{
    private const string MAP_PLAYER = "Player";
    private const string ACTION_TOGGLE_MENU = "ToggleMenu";

    [SerializeField] private InputActionAsset actions;

    private InputActionMap playerMap;
    private InputAction toggleMenuAction;

    public event Action MenuTogglePressed;

    void Awake()
    {
        if (actions == null)
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(InputReader)} on '{name}' has no InputActionAsset assigned.", this);
#endif
            enabled = false;
            return;
        }

        playerMap = actions.FindActionMap(MAP_PLAYER, throwIfNotFound: true);
        toggleMenuAction = playerMap.FindAction(ACTION_TOGGLE_MENU, throwIfNotFound: true);
    }

    void OnEnable()
    {
        if (playerMap == null)
        {
            return;
        }

        toggleMenuAction.performed += OnToggleMenuPerformed;
        playerMap.Enable();
    }

    void OnDisable()
    {
        if (playerMap == null)
        {
            return;
        }

        toggleMenuAction.performed -= OnToggleMenuPerformed;
        playerMap.Disable();
    }

    private void OnToggleMenuPerformed(InputAction.CallbackContext context)
    {
        MenuTogglePressed?.Invoke();
    }
}
