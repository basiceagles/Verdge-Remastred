using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Localization;
using UnityEngine.Serialization;
using UnityEngine.Video;

public enum PerkEffectType
{
    None = 0,
    AddTimerSeconds = 1,
    AddLevelsToCurrentCycle = 2,
    AddLevelsPerCycle = 3,
    AddStableCoinsModifier = 4,
    UnlockGrapple = 5,
    UnlockSwing = 6,
    ExtraPerkChoices = 7,
    Custom = 100
}

[Serializable]
public class PerkEffect
{
    public PerkEffectType effectType = PerkEffectType.None;
    public int effectAmount = 0;

    public PerkEffect()
    {
    }

    public PerkEffect(PerkEffectType type, int amount)
    {
        effectType = type;
        effectAmount = amount;
    }
}

[Serializable]
public class PerkDefinition
{
    [HideInInspector]
    public string perkId;

    [Header("Localization")]
    public LocalizedString perkName = new LocalizedString();

    public LocalizedString perkDescription = new LocalizedString();

    [Tooltip("Separate description shown in the perk explainer panel (hover). " +
             "Editable in all project languages via the PerkSelectorScript inspector.")]
    public LocalizedString perkExplainerDescription = new LocalizedString();

    [Header("Visuals")]
    public Sprite perkIcon;

    [Tooltip("Optional looped video clip shown in the perk explainer panel when this perk is highlighted.")]
    public VideoClip explanationVideo;

    [Header("Availability")]
    [Tooltip("If true, this perk does not appear at the start. It becomes available when another perk " +
             "lists it in its 'Perks Unlocks' list.")]
    public bool lockedByDefault = false;

    // Used once to migrate old scene data where the lockedByDefault field did
    // not exist yet. Roots become available, children start locked.
    [HideInInspector]
    public int availabilityVersion = 0;

    [Header("Perks Unlocks")]
    [Tooltip("Perks that become available on the next cycle after this perk is bought. " +
             "Each entry is the id of another perk in the main Perks list.")]
    public List<string> perksUnlocks = new List<string>();

    // Old nested unlock data from the previous perk-tree format. It is only
    // used once to flatten existing scenes into the main Perks list. The custom
    // inspector never shows this field.
    [SerializeField, HideInInspector, FormerlySerializedAs("unlocks"), SerializeReference]
    public List<PerkDefinition> legacyUnlocks = new List<PerkDefinition>();

    [Header("Effects")]
    [Tooltip("All built-in effects applied when this perk is bought. Effects are applied in order.")]
    public List<PerkEffect> effects = new List<PerkEffect>();

    // Old single-effect fields. They are migrated into 'effects' once and then
    // hidden, so existing scenes keep their effect without manual setup.
    [SerializeField, HideInInspector, FormerlySerializedAs("effectType")]
    public PerkEffectType legacyEffectType = PerkEffectType.None;

    [SerializeField, HideInInspector, FormerlySerializedAs("effectAmount")]
    public int legacyEffectAmount = 0;

    [HideInInspector]
    public int effectsVersion = 0;

    [Tooltip("Optional extra effect for this perk. Invoked after all built-in effects.")]
    public UnityEvent onPerkBought = new UnityEvent();

    public string GetId()
    {
        if (string.IsNullOrWhiteSpace(perkId))
        {
            perkId = Guid.NewGuid().ToString("N");
        }

        return perkId;
    }
}
