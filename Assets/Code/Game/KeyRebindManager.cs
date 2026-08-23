using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

public class KeyRebindManager : MonoBehaviour
{
    [Serializable]
    public struct RebindEntry
    {
        public string actionName;
        public int bindingIndex;
        public Button button;
        public TextMeshProUGUI label;
        public bool blockMouseButton;
    }

    [SerializeField] private InputActionAsset inputActions;
    [SerializeField] private RebindEntry[] rebindEntries;
    [SerializeField] private float timeoutSeconds = 5f;

    private int listeningIndex = -1;
    private InputActionRebindingExtensions.RebindingOperation rebindingOperation;
    private float listeningTimer;
    private bool IsListening => listeningIndex >= 0;

    public event Action OnRebindStarted;
    public event Action OnRebindEnded;

    private void OnEnable()
    {
        for (int i = 0; i < rebindEntries.Length; i++)
        {
            int index = i;
            rebindEntries[i].button.onClick.AddListener(() => StartRebind(index));
            UpdateLabel(index);
        }
    }

    private void OnDisable()
    {
        CancelRebind();

        for (int i = 0; i < rebindEntries.Length; i++)
            rebindEntries[i].button.onClick.RemoveAllListeners();
    }

    private void Update()
    {
        if (!IsListening) return;

        listeningTimer -= Time.unscaledDeltaTime;
        if (listeningTimer <= 0f)
        {
            CancelRebind();
            return;
        }

        rebindEntries[listeningIndex].label.text = $"Press a key... ({Mathf.CeilToInt(listeningTimer)}s)";

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            CancelRebind();
            return;
        }
    }

    private void StartRebind(int index)
    {
        if (IsListening)
            CancelRebind();

        listeningIndex = index;
        listeningTimer = timeoutSeconds;

        RebindEntry entry = rebindEntries[index];
        InputAction action = inputActions.FindAction(entry.actionName);
        if (action == null)
        {
            Debug.LogWarning($"[KeyRebindManager] Action '{entry.actionName}' not found.");
            CancelRebind();
            return;
        }

        action.Disable();

        entry.label.text = "Press a key...";

        rebindingOperation = action.PerformInteractiveRebinding(entry.bindingIndex)
            .OnMatchWaitForAnother(0.1f)
            .OnComplete(operation => OnRebindComplete(operation))
            .Start();

        OnRebindStarted?.Invoke();
    }

    private void OnRebindComplete(InputActionRebindingExtensions.RebindingOperation operation)
    {
        RebindEntry entry = rebindEntries[listeningIndex];
        InputAction action = inputActions.FindAction(entry.actionName);

        operation.Dispose();
        rebindingOperation = null;

        string newPath = action.bindings[entry.bindingIndex].overridePath;

        if (entry.blockMouseButton && !string.IsNullOrEmpty(newPath) && newPath.Contains("Mouse"))
        {
            action.RemoveBindingOverride(entry.bindingIndex);
            action.Enable();
            UpdateLabel(listeningIndex);
            listeningTimer = timeoutSeconds;

            rebindingOperation = action.PerformInteractiveRebinding(entry.bindingIndex)
                .OnMatchWaitForAnother(0.1f)
                .OnComplete(operation => OnRebindComplete(operation))
                .Start();
            return;
        }

        if (action != null)
        {
            action.Enable();
            SaveBinding(action, entry.bindingIndex);
        }

        UpdateLabel(listeningIndex);

        listeningIndex = -1;
        OnRebindEnded?.Invoke();
    }

    private void CancelRebind()
    {
        if (rebindingOperation != null)
        {
            rebindingOperation.Cancel();
            rebindingOperation.Dispose();
            rebindingOperation = null;
        }

        if (IsListening)
        {
            RebindEntry entry = rebindEntries[listeningIndex];
            InputAction action = inputActions.FindAction(entry.actionName);
            if (action != null)
                action.Enable();

            UpdateLabel(listeningIndex);
        }

        listeningIndex = -1;
        OnRebindEnded?.Invoke();
    }

    private void UpdateLabel(int index)
    {
        RebindEntry entry = rebindEntries[index];
        InputAction action = inputActions.FindAction(entry.actionName);
        if (action == null || entry.label == null) return;

        InputBinding binding = action.bindings[entry.bindingIndex];
        string display = InputControlPath.ToHumanReadableString(binding.overridePath ?? binding.effectivePath);

        int bracket = display.IndexOf('[');
        int paren = display.IndexOf('(');
        int cut = display.Length;
        if (bracket >= 0 && bracket < cut) cut = bracket;
        if (paren >= 0 && paren < cut) cut = paren;
        display = display.Substring(0, cut).TrimEnd();

        entry.label.text = display;
    }

    private void SaveBinding(InputAction action, int bindingIndex)
    {
        string key = $"Rebind_{action.actionMap.name}_{action.name}_{bindingIndex}";
        string overridePath = action.bindings[bindingIndex].overridePath;
        PlayerPrefs.SetString(key, overridePath ?? "");
        PlayerPrefs.Save();
    }

    public void LoadBindings()
    {
        for (int i = 0; i < rebindEntries.Length; i++)
        {
            RebindEntry entry = rebindEntries[i];
            InputAction action = inputActions.FindAction(entry.actionName);
            if (action == null) continue;

            string key = $"Rebind_{action.actionMap.name}_{action.name}_{entry.bindingIndex}";
            string saved = PlayerPrefs.GetString(key, "");
            if (!string.IsNullOrEmpty(saved))
                action.ApplyBindingOverride(entry.bindingIndex, saved);
        }
    }

    public void ResetToDefaults()
    {
        for (int i = 0; i < rebindEntries.Length; i++)
        {
            RebindEntry entry = rebindEntries[i];
            InputAction action = inputActions.FindAction(entry.actionName);
            if (action == null) continue;

            action.RemoveBindingOverride(entry.bindingIndex);

            string key = $"Rebind_{action.actionMap.name}_{action.name}_{entry.bindingIndex}";
            PlayerPrefs.DeleteKey(key);

            UpdateLabel(i);
        }

        PlayerPrefs.Save();
    }
}
