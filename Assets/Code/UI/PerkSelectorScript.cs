using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

public class PerkSelectorScript : MonoBehaviour
{
    public static PerkSelectorScript Instance { get; private set; }

    [Header("Menu")]
    [Tooltip("The object that is shown/hidden when the perk menu opens/closes. If empty, the closest parent named 'PerksMenu' is used.")]
    [SerializeField] private GameObject menuRoot;
    [Tooltip("Hide the menu one frame after the scene starts so it is not visible during normal gameplay.")]
    [SerializeField] private bool startHidden = true;

    [Header("UI References")]
    [SerializeField] private TextMeshProUGUI cycleText;
    [SerializeField] private TextMeshProUGUI stableCoinsModifierText;
    [SerializeField] private Button exitButton;

    [Header("Perk Button")]
    [SerializeField] private GameObject perkButtonPrefab;
    [Tooltip("The transform that spawned perk buttons are parented to. If empty, the first child named 'Content' is used.")]
    [SerializeField] private Transform perkButtonParent;

    [Header("Selection")]
    [Tooltip("How many perk choices should appear at once.")]
    [SerializeField, Min(0)] private int amountOfPerksToShow = 3;
    [SerializeField] private bool allowMultipleSelections = false;

    [Header("Stable Coins")]
    [SerializeField] private int stableCoinsModifier = 100;

    [Header("Prop Spawning")]
    [Tooltip("Whether normal props should be spawned by PropRandomSpawner components.")]
    public bool spawnProps = true;

    [Tooltip("Whether grinder props should be spawned by PropRandomSpawner components.")]
    public bool spawnGrinder = false;

    [Tooltip("Spawn chance (0-100) used by grinder PropRandomSpawner components.")]
    [Range(0f, 100f)]
    public float grinderSpawnChance = 50f;

    [Header("Perks")]
    [Tooltip("All perks live in this list. Perks with 'Locked By Default' ticked do not appear " +
             "at the start; another perk can unlock them through its 'Perks Unlocks' list.")]
    [FormerlySerializedAs("rootPerks")]
    [SerializeField] private List<PerkDefinition> perks = new List<PerkDefinition>();

    // Hidden marker used once to flatten old nested perk trees into the list above.
    [HideInInspector]
    [SerializeField] private int perkDataVersion = 0;

    [Header("Scene References")]
    [SerializeField] private LevelGenerator levelGenerator;
    [SerializeField] private PlayerController playerController;
    [SerializeField] private Grappling grappling;
    [SerializeField] private Timer timer;

    public bool isPerkMenuOpen { get; private set; }

    [HideInInspector]
    public bool regenerateLevelsOnClose;

    private bool regeneratedThisSession;
    public int StableCoinsModifier => stableCoinsModifier;
    public IReadOnlyList<PerkDefinition> Perks => perks;
    public Button ExitButton => exitButton;

    private readonly HashSet<PerkDefinition> purchasedPerks = new HashSet<PerkDefinition>();
    private readonly HashSet<PerkDefinition> unlockedPerks = new HashSet<PerkDefinition>();
    private readonly HashSet<PerkDefinition> pendingUnlocks = new HashSet<PerkDefinition>();
    private readonly List<GameObject> spawnedPerkButtons = new List<GameObject>();
    private readonly List<PerkChoice> currentChoices = new List<PerkChoice>();
    private int initialAmountOfPerksToShow;
    private int pendingUnlockCycle = -1;

    private class PerkChoice
    {
        public PerkDefinition perk;
    }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }

        initialAmountOfPerksToShow = amountOfPerksToShow;
        MigratePerkData();
        InitializeUnlockedPerks();
        ResolveReferences();
        UpdateStableCoinsModifierText();
    }

    private System.Collections.IEnumerator Start()
    {
        ResolveReferences();
        UpdateCycleText();
        UpdateStableCoinsModifierText();

        if (!startHidden || menuRoot == null)
        {
            yield break;
        }

        // Wait one frame so other Start methods (for example EndLevelTrigger)
        // can still find this component before the menu is deactivated.
        yield return null;

        if (!isPerkMenuOpen)
        {
            menuRoot.SetActive(false);
        }
    }

    private void OnEnable()
    {
        ResolveReferences();
        UpdateCycleText();
        UpdateStableCoinsModifierText();
    }

    [ContextMenu("Open Perk Menu")]
    public void OpenPerkMenu()
    {
        if (isPerkMenuOpen)
        {
            return;
        }

        isPerkMenuOpen = true;
        regeneratedThisSession = false;
        ResolveReferences();

        if (menuRoot != null)
        {
            menuRoot.SetActive(true);
        }

        SetPlayerControl(false);
        UpdateCycleText();
        UpdateStableCoinsModifierText();
        ShowExitButton();

        // No animations: the menu is simply activated above.

        // Unlocks earned in an earlier cycle become available here, before the
        // new choices are built for this cycle.
        ApplyPendingUnlocks();
        SelectAndShowPerks();
    }

    [ContextMenu("Close Perk Menu")]
    public void ClosePerkMenu()
    {
        if (!isPerkMenuOpen)
        {
            return;
        }

        isPerkMenuOpen = false;
        ClearSpawnedButtons();
        SetPlayerControl(true);

        if (menuRoot != null)
        {
            menuRoot.SetActive(false);
        }

        // Hide the hover explainer panel when the menu closes.
        PerkExplainer explainer = FindFirstObjectByType<PerkExplainer>(FindObjectsInactive.Include);
        if (explainer != null)
        {
            explainer.Hide();
        }

        // Regenerate levels when leaving the perk menu, unless a perk was
        // already chosen this session (which already regenerated the levels).
        if (!regeneratedThisSession && levelGenerator != null)
        {
            levelGenerator.RestartGeneration();
        }

        // If this menu was opened at the end of a level, also bump the level
        // count for the next cycle.
        if (regenerateLevelsOnClose)
        {
            regenerateLevelsOnClose = false;

            if (levelGenerator != null)
            {
                levelGenerator.numberOfLevels++;
            }
        }

        regeneratedThisSession = false;
    }

    public void SelectAndShowPerks()
    {
        ClearSpawnedButtons();
        currentChoices.Clear();

        List<PerkChoice> available = BuildAvailableChoices();
        Shuffle(available);

        int count = Mathf.Clamp(amountOfPerksToShow, 0, available.Count);
        for (int i = 0; i < count; i++)
        {
            currentChoices.Add(available[i]);
        }

        foreach (PerkChoice choice in currentChoices)
        {
            SpawnPerkButton(choice);
        }
    }

    public void ResetPerkProgress()
    {
        purchasedPerks.Clear();
        unlockedPerks.Clear();
        pendingUnlocks.Clear();
        pendingUnlockCycle = -1;
        stableCoinsModifier = 100;
        amountOfPerksToShow = initialAmountOfPerksToShow;
        MigratePerkData();
        InitializeUnlockedPerks();
        UpdateStableCoinsModifierText();
    }

    private void ResolveReferences()
    {
        if (levelGenerator == null)
        {
            levelGenerator = FindFirstObjectByType<LevelGenerator>();
        }

        if (playerController == null)
        {
            playerController = FindFirstObjectByType<PlayerController>();
        }

        if (grappling == null && playerController != null)
        {
            grappling = playerController.GetComponentInChildren<Grappling>(true);
        }

        if (grappling == null)
        {
            grappling = FindFirstObjectByType<Grappling>();
        }

        if (timer == null)
        {
            timer = Timer.Instance != null ? Timer.Instance : FindFirstObjectByType<Timer>();
        }

        if (menuRoot == null)
        {
            menuRoot = FindMenuRoot();
        }

        if (perkButtonParent == null)
        {
            perkButtonParent = FindChildByName(transform, "Content");
        }

        // Optional fallbacks so the menu still works if a reference was not
        // dragged in yet. Explicit inspector references always win.
        if (cycleText == null)
        {
            cycleText = FindTextByName("TMProCycleText");
        }

        if (stableCoinsModifierText == null)
        {
            stableCoinsModifierText = FindTextByName("TMProStableCoinText");
        }

        if (exitButton == null)
        {
            Transform exit = FindChildByName(menuRoot != null ? menuRoot.transform : transform, "ExitButton");
            if (exit != null)
            {
                exitButton = exit.GetComponent<Button>();
            }
        }

        // Wire the exit button in code so the menu works even if the OnClick
        // list in the scene or prefab was not filled in.
        if (exitButton != null)
        {
            exitButton.onClick.RemoveListener(ClosePerkMenu);
            exitButton.onClick.AddListener(ClosePerkMenu);
        }
    }

    private void OnDestroy()
    {
        if (exitButton != null)
        {
            exitButton.onClick.RemoveListener(ClosePerkMenu);
        }
    }

    private TextMeshProUGUI FindTextByName(string objectName)
    {
        Transform root = menuRoot != null ? menuRoot.transform : transform;
        Transform found = FindChildByName(root, objectName);
        return found != null ? found.GetComponent<TextMeshProUGUI>() : null;
    }

    private GameObject FindMenuRoot()
    {
        Transform current = transform;

        while (current != null)
        {
            if (string.Equals(current.name, "PerksMenu", StringComparison.OrdinalIgnoreCase))
            {
                return current.gameObject;
            }

            current = current.parent;
        }

        GameObject foundMenu = GameObject.Find("PerksMenu");
        if (foundMenu != null)
        {
            return foundMenu;
        }

        return gameObject;
    }

    private Transform FindChildByName(Transform parent, string childName)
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

    private void ShowExitButton()
    {
        if (exitButton == null)
        {
            return;
        }

        exitButton.gameObject.SetActive(true);
        exitButton.transform.SetAsFirstSibling();
    }

    private void SetPlayerControl(bool enabled)
    {
        if (playerController != null)
        {
            playerController.SetCameraMovementEnabled(enabled);
            return;
        }

        Cursor.lockState = enabled ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !enabled;
    }

    private List<PerkChoice> BuildAvailableChoices()
    {
        List<PerkChoice> available = new List<PerkChoice>();

        if (perks == null)
        {
            return available;
        }

        foreach (PerkDefinition perk in perks)
        {
            if (perk != null && unlockedPerks.Contains(perk) && !purchasedPerks.Contains(perk))
            {
                available.Add(new PerkChoice
                {
                    perk = perk
                });
            }
        }

        return available;
    }

    /// <summary>
    /// Flattens old nested perk trees into the single perks list and makes sure
    /// every perk has a stable id. Safe to call repeatedly.
    /// </summary>
    public bool MigratePerkData()
    {
        bool changed = false;

        if (perks == null)
        {
            perks = new List<PerkDefinition>();
            changed = true;
        }

        if (perkDataVersion < 1)
        {
            List<PerkDefinition> flattened = new List<PerkDefinition>();
            HashSet<PerkDefinition> visited = new HashSet<PerkDefinition>();
            HashSet<string> seenIds = new HashSet<string>();

            foreach (PerkDefinition perk in perks)
            {
                FlattenPerk(perk, flattened, visited, seenIds, true);
            }

            perks = flattened;
            perkDataVersion = 1;
            changed = true;
        }

        if (EnsurePerkIds())
        {
            changed = true;
        }

        if (MigratePerkEffects())
        {
            changed = true;
        }

        return changed;
    }

    private void FlattenPerk(PerkDefinition perk, List<PerkDefinition> flattened,
        HashSet<PerkDefinition> visited, HashSet<string> seenIds, bool isRoot)
    {
        if (perk == null || !visited.Add(perk))
        {
            return;
        }

        if (perk.availabilityVersion == 0)
        {
            // Old scene data did not have lockedByDefault. Roots were available
            // at the start, while children waited for their parent to be bought.
            perk.lockedByDefault = !isRoot;
            perk.availabilityVersion = 1;
        }

        if (string.IsNullOrWhiteSpace(perk.perkId) || seenIds.Contains(perk.perkId))
        {
            perk.perkId = Guid.NewGuid().ToString("N");
        }

        seenIds.Add(perk.perkId);

        if (perk.perksUnlocks == null)
        {
            perk.perksUnlocks = new List<string>();
        }

        flattened.Add(perk);

        if (perk.legacyUnlocks == null || perk.legacyUnlocks.Count == 0)
        {
            return;
        }

        // Copy before clearing because the old list is converted in place.
        List<PerkDefinition> children = new List<PerkDefinition>(perk.legacyUnlocks);
        perk.legacyUnlocks.Clear();

        foreach (PerkDefinition child in children)
        {
            if (child == null)
            {
                continue;
            }

            FlattenPerk(child, flattened, visited, seenIds, false);

            if (!string.IsNullOrWhiteSpace(child.perkId) && !perk.perksUnlocks.Contains(child.perkId))
            {
                perk.perksUnlocks.Add(child.perkId);
            }
        }
    }

    private bool EnsurePerkIds()
    {
        if (perks == null)
        {
            return false;
        }

        bool changed = false;
        HashSet<string> seenIds = new HashSet<string>();

        foreach (PerkDefinition perk in perks)
        {
            if (perk == null)
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(perk.perkId) || seenIds.Contains(perk.perkId))
            {
                perk.perkId = Guid.NewGuid().ToString("N");
                changed = true;
            }

            seenIds.Add(perk.perkId);

            if (perk.perksUnlocks == null)
            {
                perk.perksUnlocks = new List<string>();
                changed = true;
            }
        }

        return changed;
    }

    /// <summary>
    /// Copies the old single effectType/effectAmount fields into the new
    /// effects list once. Safe to call repeatedly.
    /// </summary>
    private bool MigratePerkEffects()
    {
        if (perks == null)
        {
            return false;
        }

        bool changed = false;

        foreach (PerkDefinition perk in perks)
        {
            if (perk == null || perk.effectsVersion > 0)
            {
                continue;
            }

            if (perk.effects == null)
            {
                perk.effects = new List<PerkEffect>();
            }

            if (perk.effects.Count == 0 && perk.legacyEffectType != PerkEffectType.None)
            {
                perk.effects.Add(new PerkEffect(perk.legacyEffectType, perk.legacyEffectAmount));
            }

            perk.legacyEffectType = PerkEffectType.None;
            perk.legacyEffectAmount = 0;
            perk.effectsVersion = 1;
            changed = true;
        }

        return changed;
    }

    private void InitializeUnlockedPerks()
    {
        unlockedPerks.Clear();

        if (perks == null)
        {
            return;
        }

        foreach (PerkDefinition perk in perks)
        {
            if (perk != null && !perk.lockedByDefault)
            {
                unlockedPerks.Add(perk);
            }
        }
    }

    private void SpawnPerkButton(PerkChoice choice)
    {
        if (perkButtonPrefab == null || perkButtonParent == null)
        {
            Debug.LogWarning("PerkSelectorScript: perkButtonPrefab or perkButtonParent is not assigned.", this);
            return;
        }

        GameObject instance = Instantiate(perkButtonPrefab, perkButtonParent);
        instance.SetActive(true);
        spawnedPerkButtons.Add(instance);

        PerkButtonScript perkButton = instance.GetComponent<PerkButtonScript>();
        if (perkButton == null)
        {
            perkButton = instance.GetComponentInChildren<PerkButtonScript>(true);
        }

        if (perkButton == null)
        {
            Debug.LogWarning("PerkSelectorScript: PerkButton prefab is missing a PerkButtonScript component.", instance);
            return;
        }

        perkButton.Setup(choice.perk, () => OnPerkSelected(choice));
    }

    private void OnPerkSelected(PerkChoice choice)
    {
        if (choice == null || choice.perk == null || purchasedPerks.Contains(choice.perk))
        {
            return;
        }

        purchasedPerks.Add(choice.perk);
        ApplyPerkEffect(choice.perk);
        QueueUnlockedPerks(choice.perk);
        choice.perk.onPerkBought?.Invoke();

        // Regenerate levels after a perk is chosen so level-affecting perks
        // (e.g. AddLevelsToCurrentCycle / AddLevelsPerCycle) take effect.
        if (levelGenerator != null)
        {
            levelGenerator.RestartGeneration();
            regeneratedThisSession = true;
        }

        UpdateStableCoinsModifierText();
        UpdateCycleText();

        if (allowMultipleSelections)
        {
            ApplyPendingUnlocks();
            SelectAndShowPerks();
        }
        else
        {
            ClosePerkMenu();
        }
    }

    private void QueueUnlockedPerks(PerkDefinition perk)
    {
        if (perk == null || perk.perksUnlocks == null || perk.perksUnlocks.Count == 0)
        {
            return;
        }

        bool queuedAny = false;

        foreach (string perkId in perk.perksUnlocks)
        {
            if (string.IsNullOrWhiteSpace(perkId))
            {
                continue;
            }

            PerkDefinition unlockedPerk = FindPerkById(perkId);
            if (unlockedPerk == null)
            {
                Debug.LogWarning($"PerkSelectorScript: perk '{perk.perkId}' unlocks unknown perk id '{perkId}'.", this);
                continue;
            }

            if (!purchasedPerks.Contains(unlockedPerk) && pendingUnlocks.Add(unlockedPerk))
            {
                queuedAny = true;
            }
        }

        // Remember the cycle the unlocks were earned in. They apply only when
        // the cycle counter has advanced, which makes them appear next cycle.
        if (queuedAny && pendingUnlockCycle < 0)
        {
            pendingUnlockCycle = GetCurrentCycle();
        }
    }

    private void ApplyPendingUnlocks()
    {
        if (pendingUnlocks.Count == 0)
        {
            return;
        }

        // Apply pending unlocks as soon as the menu opens. The previous cycle
        // gate (levelGenerator.cycle <= pendingUnlockCycle) prevented unlocks
        // from ever appearing when the menu was not reopened after a cycle
        // advance, which made bought perks' unlocks invisible.
        foreach (PerkDefinition perk in pendingUnlocks)
        {
            if (perk != null)
            {
                unlockedPerks.Add(perk);
            }
        }

        pendingUnlocks.Clear();
        pendingUnlockCycle = -1;
    }

    private PerkDefinition FindPerkById(string perkId)
    {
        if (string.IsNullOrWhiteSpace(perkId) || perks == null)
        {
            return null;
        }

        foreach (PerkDefinition perk in perks)
        {
            if (perk != null && perk.perkId == perkId)
            {
                return perk;
            }
        }

        return null;
    }

    private int GetCurrentCycle()
    {
        if (levelGenerator == null)
        {
            levelGenerator = FindFirstObjectByType<LevelGenerator>();
        }

        return levelGenerator != null ? levelGenerator.cycle : 0;
    }

    private void ApplyPerkEffect(PerkDefinition perk)
    {
        if (perk == null)
        {
            return;
        }

        if (perk.effects != null && perk.effects.Count > 0)
        {
            foreach (PerkEffect effect in perk.effects)
            {
                ApplySinglePerkEffect(effect);
            }

            return;
        }

        // Fallback for data that has not been migrated yet (for example, a perk
        // created at runtime without going through MigratePerkData).
        if (perk.legacyEffectType != PerkEffectType.None)
        {
            ApplySinglePerkEffect(new PerkEffect(perk.legacyEffectType, perk.legacyEffectAmount));
        }
    }

    private void ApplySinglePerkEffect(PerkEffect effect)
    {
        if (effect == null)
        {
            return;
        }

        switch (effect.effectType)
        {
            case PerkEffectType.AddTimerSeconds:
                if (timer != null)
                {
                    // AddMaxTime also updates the configured countdown length so the
                    // bonus survives StopAndReset() at the end of a cycle.
                    timer.AddMaxTime(effect.effectAmount);
                }
                break;

            case PerkEffectType.AddLevelsToCurrentCycle:
                if (levelGenerator != null)
                {
                    levelGenerator.numberOfLevels += effect.effectAmount;
                }
                break;

            case PerkEffectType.AddLevelsPerCycle:
                if (levelGenerator != null)
                {
                    levelGenerator.numberOfLevelsToAdd += effect.effectAmount;
                }
                break;

            case PerkEffectType.AddStableCoinsModifier:
                stableCoinsModifier += effect.effectAmount;
                break;

            case PerkEffectType.UnlockGrapple:
                // Grapple lives on the separate Grappling component in this project.
                if (grappling != null)
                {
                    grappling.SetGrapplingEnabled(true);
                }

                if (levelGenerator != null)
                {
                    levelGenerator.grappleChance = 25;
                }
                break;

            case PerkEffectType.UnlockSwing:
                // PlayerController's swing system is currently commented out, so
                // this perk only unlocks the level-generation chance for now.
                // Re-add playerController.SetSwingingEnabled(true) when the swing
                // system is restored, or wire it through perk.onPerkBought.
                if (levelGenerator != null)
                {
                    levelGenerator.swingChance = 25;
                }
                break;

            case PerkEffectType.ExtraPerkChoices:
                amountOfPerksToShow += effect.effectAmount;
                break;

            case PerkEffectType.Custom:
            case PerkEffectType.None:
            default:
                break;
        }
    }

    private void UpdateCycleText()
    {
        if (cycleText == null)
        {
            return;
        }

        if (levelGenerator == null)
        {
            levelGenerator = FindFirstObjectByType<LevelGenerator>();
        }

        if (levelGenerator != null)
        {
            cycleText.text = levelGenerator.cycle.ToString();
        }
    }

    private void UpdateStableCoinsModifierText()
    {
        if (stableCoinsModifierText == null)
        {
            return;
        }

        stableCoinsModifierText.text = $"{stableCoinsModifier}%";
    }

    private void ClearSpawnedButtons()
    {
        foreach (GameObject button in spawnedPerkButtons)
        {
            if (button != null)
            {
                Destroy(button);
            }
        }

        spawnedPerkButtons.Clear();
    }

    private void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int randomIndex = UnityEngine.Random.Range(0, i + 1);
            T temp = list[i];
            list[i] = list[randomIndex];
            list[randomIndex] = temp;
        }
    }
}
