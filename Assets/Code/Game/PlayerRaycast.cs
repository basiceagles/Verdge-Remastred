using UnityEngine;
using UnityEngine.InputSystem;

public interface IInteractable
{
    void OnFocus();
    void OnLoseFocus();
    void OnInteract();
}

public class PlayerRaycast : MonoBehaviour
{
    [SerializeField] private float maxDistance = 5f;
    [SerializeField] private LayerMask interactableLayers;
    [SerializeField] private PlayerController playerController;

    private Camera cam;
    private IInteractable currentInteractable;
    private IInteractable previousInteractable;
    private InputAction interactAction;

    void Start()
    {
        cam = GetComponent<Camera>();
        if (cam == null)
            cam = Camera.main;

        if (playerController == null)
        {
            playerController = FindFirstObjectByType<PlayerController>();
            if (playerController == null)
                Debug.LogWarning($"[PlayerRaycast] No PlayerController found in scene on {gameObject.name}.");
        }
    }

    void OnEnable()
    {
        var asset = InputSystem.actions;
        if (asset != null)
        {
            interactAction = asset.FindAction("Interact");
            interactAction?.Enable();
        }
    }

    void OnDisable()
    {
        interactAction?.Disable();
    }

    void Update()
    {
        PerformRaycast();
        HandleInteractInput();
    }

    private void PerformRaycast()
    {
        Ray ray = new Ray(cam.transform.position, cam.transform.forward);
        currentInteractable = null;

        if (Physics.Raycast(ray, out RaycastHit hit, maxDistance, interactableLayers))
        {
            IInteractable interactable = hit.collider.GetComponentInParent<IInteractable>();
            if (interactable == null)
                interactable = hit.collider.GetComponent<IInteractable>();

            currentInteractable = interactable;
        }

        if (currentInteractable != previousInteractable)
        {
            if (previousInteractable != null)
                previousInteractable.OnLoseFocus();

            if (currentInteractable != null)
                currentInteractable.OnFocus();
        }

        previousInteractable = currentInteractable;
    }

    private void HandleInteractInput()
    {
        if (currentInteractable == null)
            return;

        if (interactAction != null && interactAction.WasPressedThisFrame())
        {
            currentInteractable.OnInteract();
        }
    }
}
