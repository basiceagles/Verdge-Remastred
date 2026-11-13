using UnityEngine;

/// <summary>
/// Opens the perk menu once when the player enters this trigger.
/// Place on a GameObject with a Collider set to "Is Trigger".
/// </summary>
public class PerkMenuTrigger : MonoBehaviour
{
    [SerializeField] private string playerTag = "Player";

    [Tooltip("If true, the LevelGenerator cycle is advanced before opening the menu, " +
             "so perks unlocked by a previous purchase become available.")]
    [SerializeField] private bool advanceCycle = true;

    [SerializeField] private PerkSelectorScript perkSelector;

    private bool triggered;

    private void Awake()
    {
        ResolveReferences();
    }

    private void Start()
    {
        // Re-resolve here in case the PerkSelectorScript was not ready during Awake.
        ResolveReferences();
    }

    private void ResolveReferences()
    {
        if (perkSelector != null)
        {
            return;
        }

        perkSelector = PerkSelectorScript.Instance;

        if (perkSelector == null)
        {
            perkSelector = FindFirstObjectByType<PerkSelectorScript>();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        ResolveReferences();

        if (triggered)
        {
            return;
        }

        if (!other.CompareTag(playerTag))
        {
            return;
        }

        triggered = true;

        if (advanceCycle)
        {
            LevelGenerator levelGenerator = FindFirstObjectByType<LevelGenerator>();
            if (levelGenerator != null)
            {
                levelGenerator.RestartGeneration();
                levelGenerator.cycle++;
                levelGenerator.numberOfLevels++;
            }
        }

        if (perkSelector != null)
        {
            perkSelector.OpenPerkMenu();
        }
    }
}
