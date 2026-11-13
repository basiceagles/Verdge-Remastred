using UnityEditor;
using UnityEngine;

/// <summary>
/// One-shot helper that adds the missing PerkButtonScript component to the root of
/// PerkButton.prefab and saves it. Safe to run repeatedly: it does nothing if the
/// component is already present.
/// </summary>
[InitializeOnLoad]
public static class PerkButtonPrefabFixer
{
    private const string PrefabPath = "Assets/Prefabs/UI/PerkButton.prefab";

    static PerkButtonPrefabFixer()
    {
        // Run once per domain reload, after Unity has finished initializing.
        EditorApplication.delayCall += TryFix;
    }

    [MenuItem("Tools/Fix Perk Button Prefab")]
    public static void TryFix()
    {
        GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefabAsset == null)
        {
            Debug.LogWarning("PerkButtonPrefabFixer: prefab not found at " + PrefabPath);
            return;
        }

        if (prefabAsset.GetComponent<PerkButtonScript>() != null)
        {
            // Already fixed; nothing to do.
            return;
        }

        GameObject contents = PrefabUtility.LoadPrefabContents(PrefabPath);
        if (contents == null)
        {
            Debug.LogWarning("PerkButtonPrefabFixer: could not load prefab contents.");
            return;
        }

        try
        {
            if (contents.GetComponent<PerkButtonScript>() == null)
            {
                contents.AddComponent<PerkButtonScript>();
                PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
                Debug.Log("PerkButtonPrefabFixer: added PerkButtonScript to " + PrefabPath);
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }
}
