using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

public class InteractKeybindDisplay : MonoBehaviour
{
    [SerializeField] private TMP_Text keybindText;

    void Start()
    {
        UpdateDisplay();
    }

    public void UpdateDisplay()
    {
        if (keybindText == null) return;

        InputActionAsset asset = InputSystem.actions;
        if (asset == null) return;

        InputAction action = asset.FindAction("Interact");
        if (action == null) return;

        InputBinding binding = action.bindings[0];
        string path = binding.overridePath ?? binding.effectivePath;
        int lastSlash = path.LastIndexOf('/');
        string keyName = lastSlash >= 0 ? path.Substring(lastSlash + 1) : path;

        keybindText.text = keyName.ToUpper();
    }
}
