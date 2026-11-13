using System;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Components;
using UnityEngine.UI;

public class PerkButtonScript : MonoBehaviour
{
    [Header("Perk Text")]
    [SerializeField] private TextMeshProUGUI perkNameText;
    [SerializeField] private TextMeshProUGUI perkDescriptionText;

    [Header("Optional Localization Events")]
    [Tooltip("If assigned, the localized name is sent through this event instead of directly to the TMP text.")]
    [SerializeField] private LocalizeStringEvent perkNameLocalizeEvent;
    [SerializeField] private LocalizeStringEvent perkDescriptionLocalizeEvent;

    [Header("Perk Icon")]
    [SerializeField] private Image perkIconImage;

    [Header("Stable Coins Modifier Display")]
    [Tooltip("TMP text that shows the total stable-coins modifier this perk gives, e.g. +5%, -4%.")]
    [SerializeField] private TextMeshProUGUI scModifierText;

    [Tooltip("Color used for the stable-coins modifier text when the value is positive.")]
    [SerializeField] private Color positiveColor = new Color(0.2f, 0.8f, 0.2f, 1f);

    [Tooltip("Color used for the stable-coins modifier text when the value is negative.")]
    [SerializeField] private Color negativeColor = new Color(0.9f, 0.2f, 0.2f, 1f);

    [Tooltip("Color used for the stable-coins modifier text when the value is zero.")]
    [SerializeField] private Color zeroColor = Color.white;

    [Header("Button")]
    [SerializeField] private Button perkButton;

    [Header("Runtime Localized Strings")]
    [SerializeField] private LocalizedString perkName = new LocalizedString();
    [SerializeField] private LocalizedString perkDescription = new LocalizedString();

    private Action selectedCallback;
    private int scModifierTotal;

    public Button Button => perkButton != null ? perkButton : GetComponent<Button>();
    public LocalizedString PerkName => perkName;
    public LocalizedString PerkDescription => perkDescription;

    private void Awake()
    {
        ResolveReferences();
    }

    private void OnEnable()
    {
        ResolveReferences();
        RefreshText();
    }

    private void OnDestroy()
    {
        if (perkButton != null)
        {
            perkButton.onClick.RemoveListener(HandleClick);
        }
    }

    private void ResolveReferences()
    {
        if (perkButton == null)
        {
            perkButton = GetComponent<Button>();
        }

        if (perkButton != null)
        {
            perkButton.onClick.RemoveListener(HandleClick);
            perkButton.onClick.AddListener(HandleClick);
        }

        if (perkNameText == null)
        {
            Transform nameTransform = FindChildByName(transform, "PerkNameTMP");
            if (nameTransform != null)
            {
                perkNameText = nameTransform.GetComponent<TextMeshProUGUI>();
            }
        }

        if (perkDescriptionText == null)
        {
            Transform descriptionTransform = FindChildByName(transform, "PerkDescTMP");
            if (descriptionTransform != null)
            {
                perkDescriptionText = descriptionTransform.GetComponent<TextMeshProUGUI>();
            }
        }

        if (perkIconImage == null)
        {
            Transform iconTransform = FindChildByName(transform, "PerkIcon");
            if (iconTransform != null)
            {
                perkIconImage = iconTransform.GetComponent<Image>();
            }
        }

        if (scModifierText == null)
        {
            string[] candidateNames = { "SCModifierTMP", "StableCoinsModifierTMP", "StableCoinModifierTMP", "CoinsModifierTMP" };
            foreach (string candidate in candidateNames)
            {
                Transform found = FindChildByName(transform, candidate);
                if (found != null)
                {
                    scModifierText = found.GetComponent<TextMeshProUGUI>();
                    if (scModifierText != null)
                    {
                        break;
                    }
                }
            }
        }

        if (perkNameText != null && perkNameLocalizeEvent == null)
        {
            perkNameLocalizeEvent = perkNameText.GetComponent<LocalizeStringEvent>();
        }

        if (perkDescriptionText != null && perkDescriptionLocalizeEvent == null)
        {
            perkDescriptionLocalizeEvent = perkDescriptionText.GetComponent<LocalizeStringEvent>();
        }
    }

    private static Transform FindChildByName(Transform parent, string childName)
    {
        if (parent == null)
        {
            return null;
        }

        foreach (Transform child in parent)
        {
            if (string.Equals(child.name, childName, StringComparison.OrdinalIgnoreCase))
            {
                return child;
            }

            Transform found = FindChildByName(child, childName);
            if (found != null)
            {
                return found;
            }
        }

        return null;
    }

    public void Setup(PerkDefinition definition, Action onSelected)
    {
        if (definition == null)
        {
            return;
        }

        selectedCallback = onSelected;
        perkName = definition.perkName;
        perkDescription = definition.perkDescription;

        if (perkIconImage != null)
        {
            perkIconImage.sprite = definition.perkIcon;
            perkIconImage.enabled = definition.perkIcon != null;
        }

        scModifierTotal = 0;
        if (definition.effects != null)
        {
            foreach (PerkEffect effect in definition.effects)
            {
                if (effect != null && effect.effectType == PerkEffectType.AddStableCoinsModifier)
                {
                    scModifierTotal += effect.effectAmount;
                }
            }
        }

        RefreshText();
    }

    public void RefreshText()
    {
        ApplyLocalizedString(perkNameLocalizeEvent, perkNameText, perkName);
        ApplyLocalizedString(perkDescriptionLocalizeEvent, perkDescriptionText, perkDescription);
        RefreshScModifierText();
    }

    private void RefreshScModifierText()
    {
        if (scModifierText == null)
        {
            return;
        }

        string sign = scModifierTotal > 0 ? "+" : string.Empty;
        scModifierText.text = sign + scModifierTotal + "%";

        if (scModifierTotal > 0)
        {
            scModifierText.color = positiveColor;
        }
        else if (scModifierTotal < 0)
        {
            scModifierText.color = negativeColor;
        }
        else
        {
            scModifierText.color = zeroColor;
        }
    }

    private void ApplyLocalizedString(LocalizeStringEvent localizeEvent, TextMeshProUGUI text, LocalizedString localizedString)
    {
        bool hasLocalizedString = localizedString != null && !localizedString.IsEmpty;

        if (!hasLocalizedString)
        {
            Debug.LogWarning("PerkButtonScript: no localization key linked (LocalizedString is empty). " +
                             "Link the perk in the inspector via 'Create / Link Entries'.", this);
            return;
        }

        if (text == null)
        {
            Debug.LogWarning("PerkButtonScript: target TMP text is null.", this);
            return;
        }

        // Make sure the LocalizeStringEvent (if present) is wired to update this
        // TMP text. Prefabs created by hand often have the component but no
        // listener attached, so RefreshString() would never update the text.
        if (localizeEvent != null)
        {
            bool hasListener = false;
            int listenerCount = localizeEvent.OnUpdateString.GetPersistentEventCount();
            for (int i = 0; i < listenerCount; i++)
            {
                if (localizeEvent.OnUpdateString.GetPersistentTarget(i) == text)
                {
                    hasListener = true;
                    break;
                }
            }

            if (!hasListener)
            {
                localizeEvent.OnUpdateString.AddListener(value =>
                {
                    if (text != null && !string.IsNullOrEmpty(value))
                    {
                        text.text = value;
                    }
                });
            }

            localizeEvent.StringReference = localizedString;
            localizeEvent.RefreshString();
        }

        // Always try a synchronous fetch as well, so the text updates immediately
        // when the table is already loaded (instead of waiting for async).
        string localizedValue = localizedString.GetLocalizedString();
        if (!string.IsNullOrEmpty(localizedValue))
        {
            text.text = localizedValue;
        }
        else if (localizeEvent == null)
        {
            // No event and no synchronous value: add a runtime event so the text
            // updates once the string finishes loading asynchronously.
            var runtimeEvent = text.gameObject.AddComponent<LocalizeStringEvent>();
            runtimeEvent.StringReference = localizedString;
            runtimeEvent.OnUpdateString.AddListener(value =>
            {
                if (text != null && !string.IsNullOrEmpty(value))
                {
                    text.text = value;
                }
            });
            runtimeEvent.RefreshString();
        }
    }

    private void HandleClick()
    {
        selectedCallback?.Invoke();
    }
}
