using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

[CustomEditor(typeof(PerkSelectorScript))]
public class PerkSelectorEditor : Editor
{
    private SerializedProperty perks;
    private readonly Dictionary<string, bool> foldouts = new Dictionary<string, bool>();
    private readonly Dictionary<string, string> localizationKeyDrafts = new Dictionary<string, string>();

    private void OnEnable()
    {
        TryMigrate();
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        TryMigrate();
        serializedObject.Update();
        perks = serializedObject.FindProperty("perks");

        // Draw every normal field except the flat perk list, then draw the list
        // with readable headers, icons and ID-based unlock dropdowns.
        DrawPropertiesExcluding(serializedObject, "perks", "perkDataVersion");

        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("Perks", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "All perks live in this list. 'Locked By Default' means the perk does not appear at the start. " +
            "The 'Perks Unlocks' list contains perks that become available on the next cycle after this perk is bought.",
            MessageType.Info);

        if (perks != null)
        {
            PerkSelectorScript selector = (PerkSelectorScript)target;

            for (int i = 0; i < perks.arraySize; i++)
            {
                SerializedProperty perk = perks.GetArrayElementAtIndex(i);
                PerkDefinition definition = i < selector.Perks.Count ? selector.Perks[i] : null;
                DrawPerk(perk, definition, i, $"Perk {i + 1}");

                if (GUILayout.Button("Remove Perk", EditorStyles.miniButton))
                {
                    RemovePerk(i);
                    break;
                }
            }

            if (GUILayout.Button("Add Perk"))
            {
                AddPerk();
            }
        }

        serializedObject.ApplyModifiedProperties();
    }

    private void TryMigrate()
    {
        PerkSelectorScript selector = target as PerkSelectorScript;
        if (selector == null)
        {
            return;
        }

        if (selector.MigratePerkData())
        {
            EditorUtility.SetDirty(selector);
            serializedObject.Update();
            perks = serializedObject.FindProperty("perks");
        }
        else if (perks == null)
        {
            perks = serializedObject.FindProperty("perks");
        }
    }

    private void AddPerk()
    {
        if (perks == null)
        {
            return;
        }

        perks.arraySize++;
        SerializedProperty newPerk = perks.GetArrayElementAtIndex(perks.arraySize - 1);
        newPerk.FindPropertyRelative("perkId").stringValue = Guid.NewGuid().ToString("N");
        newPerk.FindPropertyRelative("lockedByDefault").boolValue = false;
        newPerk.FindPropertyRelative("availabilityVersion").intValue = 1;

        SerializedProperty unlocks = newPerk.FindPropertyRelative("perksUnlocks");
        if (unlocks != null)
        {
            unlocks.arraySize = 0;
        }
    }

    private void RemovePerk(int index)
    {
        if (perks == null || index < 0 || index >= perks.arraySize)
        {
            return;
        }

        SerializedProperty removedPerk = perks.GetArrayElementAtIndex(index);
        SerializedProperty idProperty = removedPerk.FindPropertyRelative("perkId");
        string removedId = idProperty != null ? idProperty.stringValue : null;

        // Remove every reference to the deleted perk so no entry points at a
        // perk that no longer exists.
        if (!string.IsNullOrWhiteSpace(removedId))
        {
            for (int i = 0; i < perks.arraySize; i++)
            {
                SerializedProperty other = perks.GetArrayElementAtIndex(i);
                RemoveIdFromArray(other.FindPropertyRelative("perksUnlocks"), removedId);
            }
        }

        DeleteArrayElement(perks, index);
    }

    private void DrawPerk(SerializedProperty perk, PerkDefinition definition, int index, string fallbackName)
    {
        if (perk == null)
        {
            return;
        }

        SerializedProperty perkId = perk.FindPropertyRelative("perkId");
        SerializedProperty perkName = perk.FindPropertyRelative("perkName");
        SerializedProperty perkDescription = perk.FindPropertyRelative("perkDescription");
        SerializedProperty perkExplainerDescription = perk.FindPropertyRelative("perkExplainerDescription");
        SerializedProperty explanationVideo = perk.FindPropertyRelative("explanationVideo");
        SerializedProperty perkIcon = perk.FindPropertyRelative("perkIcon");
        SerializedProperty lockedByDefault = perk.FindPropertyRelative("lockedByDefault");
        SerializedProperty effects = perk.FindPropertyRelative("effects");
        SerializedProperty onPerkBought = perk.FindPropertyRelative("onPerkBought");
        SerializedProperty unlocks = perk.FindPropertyRelative("perksUnlocks");

        if (perkIcon == null || lockedByDefault == null || onPerkBought == null || unlocks == null)
        {
            Debug.LogError(
                "PerkSelectorEditor: missing serialized property on PerkDefinition " +
                "(perkIcon=" + (perkIcon == null) +
                ", lockedByDefault=" + (lockedByDefault == null) +
                ", onPerkBought=" + (onPerkBought == null) +
                ", unlocks=" + (unlocks == null) +
                ", effects=" + (effects == null) + ").",
                target);
        }

        string ownerId = perkId != null ? perkId.stringValue : string.Empty;
        string displayName = GetPerkDisplayName(definition, fallbackName);
        Sprite icon = definition != null ? definition.perkIcon : perkIcon != null ? perkIcon.objectReferenceValue as Sprite : null;

        GUIContent header = new GUIContent(displayName);
        if (icon != null)
        {
            header.image = EditorGUIUtility.ObjectContent(icon, typeof(Sprite)).image;
        }

        string foldoutKey = !string.IsNullOrWhiteSpace(ownerId) ? ownerId : perk.propertyPath;
        foldouts.TryGetValue(foldoutKey, out bool expanded);
        expanded = EditorGUILayout.BeginFoldoutHeaderGroup(expanded, header);
        foldouts[foldoutKey] = expanded;

        if (expanded)
        {
            EditorGUI.indentLevel++;

            if (lockedByDefault != null)
            {
                EditorGUILayout.PropertyField(lockedByDefault);
            }

            DrawLocalizationSection(perkName, perkDescription, definition, foldoutKey);

            DrawExplainerLocalizationSection(perkExplainerDescription, explanationVideo, definition, foldoutKey);

            if (perkIcon != null)
            {
                EditorGUILayout.PropertyField(perkIcon);
            }

            EditorGUILayout.Space(4f);
            DrawEffectsSection(effects);
            if (onPerkBought != null)
            {
                EditorGUILayout.PropertyField(onPerkBought, true);
            }

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Perks Unlocks", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "These perks appear in the next cycle after this perk is bought.",
                MessageType.None);

            if (unlocks != null)
            {
                for (int i = 0; i < unlocks.arraySize; i++)
                {
                    if (DrawUnlockEntry(unlocks, i, ownerId))
                    {
                        break;
                    }
                }

                if (GUILayout.Button("Add Perk To Unlock"))
                {
                    unlocks.arraySize++;
                    SerializedProperty entry = unlocks.GetArrayElementAtIndex(unlocks.arraySize - 1);
                    entry.stringValue = FindFirstOtherPerkId(ownerId);
                }
            }

            EditorGUI.indentLevel--;
        }

        EditorGUILayout.EndFoldoutHeaderGroup();
    }

    private void DrawEffectsSection(SerializedProperty effects)
    {
        EditorGUILayout.LabelField("Effects", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "All effects below are applied when this perk is bought, in order.",
            MessageType.None);

        if (effects == null)
        {
            return;
        }

        for (int i = 0; i < effects.arraySize; i++)
        {
            SerializedProperty effect = effects.GetArrayElementAtIndex(i);
            SerializedProperty effectType = effect.FindPropertyRelative("effectType");
            SerializedProperty effectAmount = effect.FindPropertyRelative("effectAmount");

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"Effect {i + 1}", EditorStyles.boldLabel);
            if (GUILayout.Button("Remove", GUILayout.Width(70f)))
            {
                effects.DeleteArrayElementAtIndex(i);
                i--;
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
                continue;
            }
            EditorGUILayout.EndHorizontal();

            if (effectType != null)
            {
                EditorGUILayout.PropertyField(effectType);
            }

            if (effectAmount != null && effectType != null &&
                EffectUsesAmount((PerkEffectType)effectType.intValue))
            {
                EditorGUILayout.PropertyField(effectAmount);
            }

            EditorGUILayout.EndVertical();
        }

        if (GUILayout.Button("Add Effect"))
        {
            effects.arraySize++;
            SerializedProperty effect = effects.arraySize > 0
                ? effects.GetArrayElementAtIndex(effects.arraySize - 1)
                : null;
            SerializedProperty typeProp = effect != null ? effect.FindPropertyRelative("effectType") : null;
            SerializedProperty amountProp = effect != null ? effect.FindPropertyRelative("effectAmount") : null;
            if (typeProp != null)
            {
                typeProp.intValue = (int)PerkEffectType.None;
            }
            if (amountProp != null)
            {
                amountProp.intValue = 0;
            }
        }
    }

    private static bool EffectUsesAmount(PerkEffectType effectType)
    {
        switch (effectType)
        {
            case PerkEffectType.AddTimerSeconds:
            case PerkEffectType.AddLevelsToCurrentCycle:
            case PerkEffectType.AddLevelsPerCycle:
            case PerkEffectType.AddStableCoinsModifier:
            case PerkEffectType.ExtraPerkChoices:
                return true;
            default:
                return false;
        }
    }

    private void DrawLocalizationSection(
        SerializedProperty perkNameProperty,
        SerializedProperty perkDescriptionProperty,
        PerkDefinition definition,
        string foldoutKey)
    {
        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField("Localization", EditorStyles.boldLabel);

        if (definition == null)
        {
            EditorGUILayout.HelpBox("The perk data is missing. Remove and re-add this perk.", MessageType.Warning);
            DrawRawLocalizationFields(perkNameProperty, perkDescriptionProperty, foldoutKey);
            return;
        }

        StringTableCollection collection = GetPerkCollection(definition);
        if (collection == null)
        {
            EditorGUILayout.HelpBox(
                "No String Table Collection was found. Check the Localization Settings.",
                MessageType.Warning);
            DrawRawLocalizationFields(perkNameProperty, perkDescriptionProperty, foldoutKey);
            return;
        }

        string linkedNameKey = GetReferencedKey(definition.perkName, collection);
        string linkedDescriptionKey = GetReferencedKey(definition.perkDescription, collection);

        string linkedSuffix = GetKeySuffix(linkedNameKey);
        if (string.IsNullOrWhiteSpace(linkedSuffix))
        {
            linkedSuffix = GetKeySuffix(linkedDescriptionKey);
        }

        string draftKey = localizationKeyDrafts.TryGetValue(foldoutKey, out string storedKey)
            ? storedKey
            : linkedSuffix;

        if (draftKey == null)
        {
            draftKey = string.Empty;
        }

        GUIContent keyLabel = new GUIContent(
            "Key",
            "The part between 'Perk.' and '.Name'/'.Desc'. For example, 'Grappling' uses " +
            "Perk.Grappling.Name and Perk.Grappling.Desc.");

        string newDraftKey = EditorGUILayout.TextField(keyLabel, draftKey);
        if (!string.Equals(newDraftKey, draftKey, StringComparison.Ordinal))
        {
            draftKey = newDraftKey;
            localizationKeyDrafts[foldoutKey] = draftKey;
        }

        List<string> existingKeys = GetExistingPerkSuffixes(collection);
        if (existingKeys.Count > 0)
        {
            int currentIndex = existingKeys.FindIndex(
                key => string.Equals(key, draftKey, StringComparison.OrdinalIgnoreCase));
            string[] options = new string[existingKeys.Count + 1];
            options[0] = "— Select an existing perk key —";
            for (int i = 0; i < existingKeys.Count; i++)
            {
                options[i + 1] = existingKeys[i];
            }

            int selectedIndex = EditorGUILayout.Popup(
                "Existing",
                currentIndex >= 0 ? currentIndex + 1 : 0,
                options);

            if (selectedIndex > 0)
            {
                string selectedKey = existingKeys[selectedIndex - 1];
                if (!string.Equals(selectedKey, draftKey, StringComparison.Ordinal))
                {
                    draftKey = selectedKey;
                    localizationKeyDrafts[foldoutKey] = draftKey;
                }
            }
        }

        EditorGUILayout.BeginHorizontal();
        using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(draftKey)))
        {
            if (GUILayout.Button("Create / Link Entries"))
            {
                LinkPerkLocalization(
                    perkNameProperty,
                    perkDescriptionProperty,
                    definition,
                    collection,
                    draftKey);
            }
        }

        if (GUILayout.Button("Clear Link", GUILayout.Width(90f)))
        {
            ClearPerkLocalization(perkNameProperty, perkDescriptionProperty, definition);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.LabelField(
            "Name Key",
            string.IsNullOrWhiteSpace(linkedNameKey) ? "(not linked)" : linkedNameKey);
        EditorGUILayout.LabelField(
            "Description Key",
            string.IsNullOrWhiteSpace(linkedDescriptionKey) ? "(not linked)" : linkedDescriptionKey);

        DrawPerkTranslations(definition, collection);
        DrawRawLocalizationFields(perkNameProperty, perkDescriptionProperty, foldoutKey);
    }

    private void DrawExplainerLocalizationSection(
        SerializedProperty property,
        SerializedProperty videoProperty,
        PerkDefinition definition,
        string foldoutKey)
    {
        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField("Explainer Description Localization", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Separate description shown in the perk explainer panel (hover). " +
            "Create/link a key, then edit it in every project language.",
            MessageType.None);

        if (videoProperty != null)
        {
            EditorGUILayout.PropertyField(videoProperty, new GUIContent("Explanation Video (looped clip)"));
        }

        if (property == null || definition == null)
        {
            return;
        }

        StringTableCollection collection = GetPerkExplainerCollection();
        if (collection == null)
        {
            EditorGUILayout.HelpBox(
                "No 'PerkExplainer' String Table Collection was found. Check the Localization Settings.",
                MessageType.Warning);
            return;
        }

        string linkedKey = GetReferencedKey(definition.perkExplainerDescription, collection);

        // List every existing key in the PerkExplainer table so the user can pick one.
        List<string> allKeys = new List<string>();
        if (collection.SharedData != null)
        {
            foreach (SharedTableData.SharedTableEntry entry in collection.SharedData.Entries)
            {
                if (entry != null && !string.IsNullOrWhiteSpace(entry.Key) && !allKeys.Contains(entry.Key))
                {
                    allKeys.Add(entry.Key);
                }
            }
        }
        allKeys.Sort(StringComparer.OrdinalIgnoreCase);

        string draftKey = localizationKeyDrafts.TryGetValue(foldoutKey + "_explainer", out string storedKey)
            ? storedKey
            : linkedKey;
        if (draftKey == null)
        {
            draftKey = string.Empty;
        }

        // Dropdown of existing keys.
        if (allKeys.Count > 0)
        {
            int currentIndex = allKeys.IndexOf(draftKey);
            string[] options = new string[allKeys.Count + 1];
            options[0] = "— Select an existing key —";
            for (int i = 0; i < allKeys.Count; i++)
            {
                options[i + 1] = allKeys[i];
            }

            int selectedIndex = EditorGUILayout.Popup(
                "Existing Key",
                currentIndex >= 0 ? currentIndex + 1 : 0,
                options);

            if (selectedIndex > 0)
            {
                string selectedKey = allKeys[selectedIndex - 1];
                if (!string.Equals(selectedKey, draftKey, StringComparison.Ordinal))
                {
                    draftKey = selectedKey;
                    localizationKeyDrafts[foldoutKey + "_explainer"] = draftKey;
                }
            }
        }

        // Text field for typing a custom (or new) key.
        GUIContent keyLabel = new GUIContent(
            "Key",
            "Full key in the PerkExplainer table, e.g. 'Explainer.Grappling.desc'.");
        string newDraftKey = EditorGUILayout.TextField(keyLabel, draftKey);
        if (!string.Equals(newDraftKey, draftKey, StringComparison.Ordinal))
        {
            draftKey = newDraftKey;
            localizationKeyDrafts[foldoutKey + "_explainer"] = draftKey;
        }

        using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(draftKey)))
        {
            if (GUILayout.Button("Create / Link Entry"))
            {
                LinkExplainerLocalization(property, definition, collection, draftKey);
            }
        }

        string linkedNow = GetReferencedKey(definition.perkExplainerDescription, collection);
        if (!string.IsNullOrWhiteSpace(linkedNow))
        {
            EditorGUILayout.LabelField("Linked Key", linkedNow);
        }

        DrawSingleLocalizationEntries(property, collection, linkedNow);
    }

    private void LinkExplainerLocalization(SerializedProperty property, PerkDefinition definition, StringTableCollection collection, string fullKey)
    {
        if (property == null || definition == null || collection == null || string.IsNullOrWhiteSpace(fullKey))
        {
            return;
        }

        fullKey = fullKey.Trim();

        serializedObject.ApplyModifiedProperties();

        Undo.RecordObject(target, "Link Perk Localization");

        SharedTableData shared = collection.SharedData;
        if (shared != null)
        {
            if (shared.GetEntry(fullKey) == null)
            {
                Undo.RecordObject(shared, "Add Localization Key");
                shared.AddKey(fullKey);
                EditorUtility.SetDirty(shared);
                AssetDatabase.SaveAssetIfDirty(shared);
            }
        }

        definition.perkExplainerDescription.SetReference(collection.TableCollectionNameReference, fullKey);

        SetSerializedLocalizedString(property, collection, fullKey);

        foreach (StringTable table in collection.StringTables)
        {
            if (table == null)
            {
                continue;
            }

            SharedTableData.SharedTableEntry sharedEntry = shared != null ? shared.GetEntry(fullKey) : null;
            if (sharedEntry == null)
            {
                continue;
            }

            if (table.GetEntry(sharedEntry.Id) == null)
            {
                Undo.RecordObject(table, "Add Localization Entry");
                table.AddEntryFromReference(definition.perkExplainerDescription.TableEntryReference, string.Empty);
                EditorUtility.SetDirty(table);
                AssetDatabase.SaveAssetIfDirty(table);
            }
        }

        serializedObject.Update();
        Repaint();
    }

    private void DrawSingleLocalizationEntries(SerializedProperty property, StringTableCollection collection, string linkedKey)
    {
        if (property == null || collection == null || string.IsNullOrWhiteSpace(linkedKey))
        {
            return;
        }

        foreach (StringTable table in collection.StringTables)
        {
            if (table == null)
            {
                continue;
            }

            Locale locale = null;
            foreach (Locale candidate in LocalizationEditorSettings.GetLocales())
            {
                if (candidate != null && candidate.Identifier == table.LocaleIdentifier)
                {
                    locale = candidate;
                    break;
                }
            }

            string localeName = locale != null ? locale.name : table.LocaleIdentifier.Code;
            SharedTableData.SharedTableEntry sharedEntry = collection.SharedData != null
                ? collection.SharedData.GetEntry(linkedKey)
                : null;
            StringTableEntry entry = sharedEntry != null ? table.GetEntry(sharedEntry.Id) : null;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField(localeName, EditorStyles.boldLabel);

            if (entry == null)
            {
                EditorGUILayout.HelpBox("No entry for this locale. Use 'Create / Link Entries'.", MessageType.Warning);
            }
            else
            {
                string value = entry.Value ?? string.Empty;
                EditorGUILayout.LabelField("Description");
                Rect rect = EditorGUILayout.GetControlRect(false, 48f);
                string newValue = EditorGUI.DelayedTextField(rect, value, EditorStyles.textArea);
                if (!string.Equals(newValue, value, StringComparison.Ordinal))
                {
                    Undo.RecordObject(table, "Edit Localization Value");
                    entry.Value = newValue;
                    EditorUtility.SetDirty(table);
                    AssetDatabase.SaveAssetIfDirty(table);
                    Repaint();
                }
            }

            EditorGUILayout.EndVertical();
        }
    }

    private void DrawRawLocalizationFields(
        SerializedProperty perkNameProperty,
        SerializedProperty perkDescriptionProperty,
        string foldoutKey)
    {
        string rawKey = foldoutKey + ".raw";
        bool expanded = foldouts.TryGetValue(rawKey, out bool stored) && stored;
        expanded = EditorGUILayout.Foldout(expanded, "Raw Localization References", true);
        foldouts[rawKey] = expanded;

        if (!expanded)
        {
            return;
        }

        EditorGUI.indentLevel++;
        EditorGUILayout.PropertyField(perkNameProperty, true);
        EditorGUILayout.PropertyField(perkDescriptionProperty, true);
        EditorGUI.indentLevel--;
    }

    private void DrawPerkTranslations(PerkDefinition definition, StringTableCollection collection)
    {
        bool hasName = definition != null && definition.perkName != null && !definition.perkName.IsEmpty;
        bool hasDescription = definition != null && definition.perkDescription != null && !definition.perkDescription.IsEmpty;

        if (!hasName && !hasDescription)
        {
            EditorGUILayout.HelpBox("Create or link the entries above to edit translations.", MessageType.None);
            return;
        }

        IReadOnlyList<Locale> locales = LocalizationEditorSettings.GetLocales();
        if (locales.Count == 0)
        {
            EditorGUILayout.HelpBox("No locales are configured in the Localization Settings.", MessageType.Warning);
            return;
        }

        bool anyMissing = false;
        for (int i = 0; i < locales.Count; i++)
        {
            StringTable table = collection.GetTable(locales[i].Identifier) as StringTable;
            if (table == null)
            {
                anyMissing = true;
                continue;
            }

            if (hasName && table.GetEntryFromReference(definition.perkName.TableEntryReference) == null)
            {
                anyMissing = true;
            }

            if (hasDescription && table.GetEntryFromReference(definition.perkDescription.TableEntryReference) == null)
            {
                anyMissing = true;
            }
        }

        if (anyMissing)
        {
            EditorGUILayout.HelpBox("Some languages are missing entries for this perk.", MessageType.Warning);
            if (GUILayout.Button("Create Missing Language Entries"))
            {
                CreateMissingLanguageEntries(definition, collection, locales);
            }
        }

        for (int i = 0; i < locales.Count; i++)
        {
            Locale locale = locales[i];
            StringTable table = collection.GetTable(locale.Identifier) as StringTable;
            if (table == null)
            {
                EditorGUILayout.HelpBox(
                    $"The '{collection.TableCollectionName}' collection has no table for {locale.LocaleName}.",
                    MessageType.Warning);
                continue;
            }

            string localeName = string.IsNullOrWhiteSpace(locale.LocaleName)
                ? locale.Identifier.Code
                : locale.LocaleName;

            EditorGUILayout.Space(2f);
            EditorGUILayout.LabelField(localeName, EditorStyles.boldLabel);

            if (hasName)
            {
                StringTableEntry nameEntry = table.GetEntryFromReference(definition.perkName.TableEntryReference);
                if (nameEntry != null)
                {
                    string value = nameEntry.Value ?? string.Empty;
                    string newValue = EditorGUILayout.DelayedTextField("Name", value);
                    if (!string.Equals(newValue, value, StringComparison.Ordinal))
                    {
                        Undo.RecordObject(table, "Edit Perk Name");
                        nameEntry.Value = newValue;
                        EditorUtility.SetDirty(table);
                        AssetDatabase.SaveAssetIfDirty(table);
                        Repaint();
                    }
                }
            }

            if (hasDescription)
            {
                StringTableEntry descriptionEntry = table.GetEntryFromReference(definition.perkDescription.TableEntryReference);
                if (descriptionEntry != null)
                {
                    string value = descriptionEntry.Value ?? string.Empty;
                    EditorGUILayout.LabelField("Description");
                    Rect descriptionRect = EditorGUILayout.GetControlRect(false, 48f);
                    string newValue = EditorGUI.DelayedTextField(descriptionRect, value, EditorStyles.textArea);
                    if (!string.Equals(newValue, value, StringComparison.Ordinal))
                    {
                        Undo.RecordObject(table, "Edit Perk Description");
                        descriptionEntry.Value = newValue;
                        EditorUtility.SetDirty(table);
                        AssetDatabase.SaveAssetIfDirty(table);
                        Repaint();
                    }
                }
            }
        }
    }

    private void CreateMissingLanguageEntries(
        PerkDefinition definition,
        StringTableCollection collection,
        IReadOnlyList<Locale> locales)
    {
        if (definition == null || collection == null)
        {
            return;
        }

        for (int i = 0; i < locales.Count; i++)
        {
            StringTable table = collection.GetTable(locales[i].Identifier) as StringTable;
            if (table == null)
            {
                continue;
            }

            if (definition.perkName != null && !definition.perkName.IsEmpty &&
                table.GetEntryFromReference(definition.perkName.TableEntryReference) == null)
            {
                Undo.RecordObject(table, "Add Perk Name Entry");
                table.AddEntryFromReference(definition.perkName.TableEntryReference, string.Empty);
                EditorUtility.SetDirty(table);
                AssetDatabase.SaveAssetIfDirty(table);
            }

            if (definition.perkDescription != null && !definition.perkDescription.IsEmpty &&
                table.GetEntryFromReference(definition.perkDescription.TableEntryReference) == null)
            {
                Undo.RecordObject(table, "Add Perk Description Entry");
                table.AddEntryFromReference(definition.perkDescription.TableEntryReference, string.Empty);
                EditorUtility.SetDirty(table);
                AssetDatabase.SaveAssetIfDirty(table);
            }
        }

        Repaint();
    }

    private void LinkPerkLocalization(
        SerializedProperty perkNameProperty,
        SerializedProperty perkDescriptionProperty,
        PerkDefinition definition,
        StringTableCollection collection,
        string keySuffix)
    {
        if (definition == null || collection == null || string.IsNullOrWhiteSpace(keySuffix))
        {
            return;
        }

        string suffix = GetKeySuffix(keySuffix);
        if (string.IsNullOrWhiteSpace(suffix))
        {
            return;
        }

        // Reuse the existing key's exact casing when possible so typing "none"
        // links Perk.None.* instead of creating a second Perk.none.* key.
        List<string> existingKeys = GetExistingPerkSuffixes(collection);
        string matchingKey = existingKeys.Find(
            key => string.Equals(key, suffix, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrEmpty(matchingKey))
        {
            suffix = matchingKey;
        }

        string nameKey = $"Perk.{suffix}.Name";
        string descriptionKey = $"Perk.{suffix}.Desc";

        // Commit any pending inspector edits before changing the actual perk
        // object, then mirror the new references into the serialized properties
        // so the final ApplyModifiedProperties keeps them.
        serializedObject.ApplyModifiedProperties();
        Undo.RecordObject(target, "Link Perk Localization");

        EnsureEntry(collection, nameKey);
        EnsureEntry(collection, descriptionKey);

        definition.perkName.SetReference(
            collection.TableCollectionNameReference,
            nameKey);
        definition.perkDescription.SetReference(
            collection.TableCollectionNameReference,
            descriptionKey);

        SetSerializedLocalizedString(perkNameProperty, collection, nameKey);
        SetSerializedLocalizedString(perkDescriptionProperty, collection, descriptionKey);

        EditorUtility.SetDirty(target);
        Repaint();
    }

    private void ClearPerkLocalization(
        SerializedProperty perkNameProperty,
        SerializedProperty perkDescriptionProperty,
        PerkDefinition definition)
    {
        if (definition == null)
        {
            return;
        }

        serializedObject.ApplyModifiedProperties();
        Undo.RecordObject(target, "Clear Perk Localization");

        definition.perkName.SetReference(default(TableReference), default(TableEntryReference));
        definition.perkDescription.SetReference(default(TableReference), default(TableEntryReference));

        ClearSerializedLocalizedString(perkNameProperty);
        ClearSerializedLocalizedString(perkDescriptionProperty);

        EditorUtility.SetDirty(target);
        Repaint();
    }

    private static SharedTableData.SharedTableEntry EnsureEntry(
        StringTableCollection collection,
        string key)
    {
        if (collection == null || collection.SharedData == null || string.IsNullOrWhiteSpace(key))
        {
            return null;
        }

        SharedTableData shared = collection.SharedData;
        SharedTableData.SharedTableEntry sharedEntry = shared.GetEntry(key);
        if (sharedEntry == null)
        {
            Undo.RecordObject(shared, "Add Localization Key");
            sharedEntry = shared.AddKey(key);
            EditorUtility.SetDirty(shared);
            AssetDatabase.SaveAssetIfDirty(shared);
        }

        if (sharedEntry == null)
        {
            return null;
        }

        foreach (StringTable table in collection.StringTables)
        {
            if (table == null || table.GetEntry(sharedEntry.Id) != null)
            {
                continue;
            }

            Undo.RecordObject(table, "Add Localization Entry");
            table.AddEntry(sharedEntry.Id, string.Empty);
            EditorUtility.SetDirty(table);
            AssetDatabase.SaveAssetIfDirty(table);
        }

        return sharedEntry;
    }

    private static void SetSerializedLocalizedString(
        SerializedProperty localizedStringProperty,
        StringTableCollection collection,
        string key)
    {
        if (localizedStringProperty == null || collection == null || collection.SharedData == null)
        {
            return;
        }

        string serializedTableReference = "GUID:" + collection.SharedData.TableCollectionNameGuid.ToString("N");

        SerializedProperty tableReference = localizedStringProperty.FindPropertyRelative("m_TableReference");
        if (tableReference != null)
        {
            SerializedProperty tableName = tableReference.FindPropertyRelative("m_TableCollectionName");
            if (tableName != null)
            {
                tableName.stringValue = serializedTableReference;
            }
        }

        SerializedProperty entryReference = localizedStringProperty.FindPropertyRelative("m_TableEntryReference");
        if (entryReference != null)
        {
            SerializedProperty keyId = entryReference.FindPropertyRelative("m_KeyId");
            if (keyId != null)
            {
                keyId.longValue = 0;
            }

            SerializedProperty keyProperty = entryReference.FindPropertyRelative("m_Key");
            if (keyProperty != null)
            {
                keyProperty.stringValue = key;
            }
        }
    }

    private static void ClearSerializedLocalizedString(SerializedProperty localizedStringProperty)
    {
        if (localizedStringProperty == null)
        {
            return;
        }

        SerializedProperty tableReference = localizedStringProperty.FindPropertyRelative("m_TableReference");
        if (tableReference != null)
        {
            SerializedProperty tableName = tableReference.FindPropertyRelative("m_TableCollectionName");
            if (tableName != null)
            {
                tableName.stringValue = string.Empty;
            }
        }

        SerializedProperty entryReference = localizedStringProperty.FindPropertyRelative("m_TableEntryReference");
        if (entryReference != null)
        {
            SerializedProperty keyId = entryReference.FindPropertyRelative("m_KeyId");
            if (keyId != null)
            {
                keyId.longValue = 0;
            }

            SerializedProperty keyProperty = entryReference.FindPropertyRelative("m_Key");
            if (keyProperty != null)
            {
                keyProperty.stringValue = string.Empty;
            }
        }
    }

    private static StringTableCollection GetPerkCollection(PerkDefinition definition)
    {
        if (definition != null)
        {
            if (definition.perkName != null && !definition.perkName.IsEmpty)
            {
                StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection(definition.perkName.TableReference);
                if (collection != null)
                {
                    return collection;
                }
            }

            if (definition.perkDescription != null && !definition.perkDescription.IsEmpty)
            {
                StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection(definition.perkDescription.TableReference);
                if (collection != null)
                {
                    return collection;
                }
            }
        }

        StringTableCollection defaultCollection = LocalizationEditorSettings.GetStringTableCollection("StringTable");
        if (defaultCollection != null)
        {
            return defaultCollection;
        }

        IReadOnlyList<StringTableCollection> collections = LocalizationEditorSettings.GetStringTableCollections();
        return collections.Count > 0 ? collections[0] : null;
    }

    private static StringTableCollection GetPerkExplainerCollection()
    {
        StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection("PerkExplainer");
        if (collection != null)
        {
            return collection;
        }

        // Fall back to any collection whose name contains "PerkExplainer".
        foreach (StringTableCollection candidate in LocalizationEditorSettings.GetStringTableCollections())
        {
            if (candidate != null && candidate.name.IndexOf("PerkExplainer", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return candidate;
            }
        }

        return null;
    }

    private static string GetReferencedKey(LocalizedString localizedString, StringTableCollection collection)
    {
        if (localizedString == null || localizedString.IsEmpty)
        {
            return null;
        }

        string key = localizedString.TableEntryReference.Key;
        if (string.IsNullOrWhiteSpace(key) && collection != null && collection.SharedData != null)
        {
            long id = localizedString.TableEntryReference.KeyId;
            if (id != 0)
            {
                key = collection.SharedData.GetKey(id);
            }
        }

        return key;
    }

    private static List<string> GetExistingPerkSuffixes(StringTableCollection collection, string tail = ".Name")
    {
        List<string> suffixes = new List<string>();

        if (collection == null || collection.SharedData == null)
        {
            return suffixes;
        }

        foreach (SharedTableData.SharedTableEntry entry in collection.SharedData.Entries)
        {
            if (entry == null || string.IsNullOrWhiteSpace(entry.Key))
            {
                continue;
            }

            if (!entry.Key.StartsWith("Perk.", StringComparison.Ordinal) ||
                !entry.Key.EndsWith(tail, StringComparison.Ordinal))
            {
                continue;
            }

            string suffix = GetKeySuffix(entry.Key);
            if (!string.IsNullOrWhiteSpace(suffix) && !suffixes.Contains(suffix))
            {
                suffixes.Add(suffix);
            }
        }

        suffixes.Sort(StringComparer.OrdinalIgnoreCase);
        return suffixes;
    }

    private bool DrawUnlockEntry(SerializedProperty unlocks, int index, string ownerId)
    {
        SerializedProperty entry = unlocks.GetArrayElementAtIndex(index);
        if (entry == null)
        {
            return false;
        }

        PerkSelectorScript selector = (PerkSelectorScript)target;
        string currentId = entry.stringValue;

        List<string> displayNames = new List<string> { "None" };
        List<string> ids = new List<string> { string.Empty };
        int selected = 0;

        for (int i = 0; i < selector.Perks.Count; i++)
        {
            PerkDefinition perk = selector.Perks[i];
            if (perk == null || string.IsNullOrWhiteSpace(perk.perkId) || perk.perkId == ownerId)
            {
                continue;
            }

            displayNames.Add(GetPerkDisplayName(perk, $"Perk {i + 1}"));
            ids.Add(perk.perkId);

            if (!string.IsNullOrWhiteSpace(currentId) && perk.perkId == currentId)
            {
                selected = ids.Count - 1;
            }
        }

        EditorGUILayout.BeginHorizontal();

        int newSelected = EditorGUILayout.Popup(selected, displayNames.ToArray(), GUILayout.ExpandWidth(true));

        if (GUILayout.Button("X", EditorStyles.miniButton, GUILayout.Width(24)))
        {
            DeleteArrayElement(unlocks, index);
            EditorGUILayout.EndHorizontal();
            return true;
        }

        EditorGUILayout.EndHorizontal();

        if (newSelected != selected)
        {
            entry.stringValue = ids[newSelected];
        }

        if (!string.IsNullOrWhiteSpace(currentId))
        {
            if (currentId == ownerId)
            {
                EditorGUILayout.HelpBox("A perk cannot unlock itself.", MessageType.Warning);
            }
            else if (!ids.Contains(currentId))
            {
                EditorGUILayout.HelpBox(
                    $"Missing perk with id '{currentId}'. Pick another perk or remove this entry.",
                    MessageType.Warning);
            }
        }

        return false;
    }

    private string FindFirstOtherPerkId(string ownerId)
    {
        PerkSelectorScript selector = (PerkSelectorScript)target;

        for (int i = 0; i < selector.Perks.Count; i++)
        {
            PerkDefinition perk = selector.Perks[i];
            if (perk != null && !string.IsNullOrWhiteSpace(perk.perkId) && perk.perkId != ownerId)
            {
                return perk.perkId;
            }
        }

        return string.Empty;
    }

    private static void RemoveIdFromArray(SerializedProperty array, string id)
    {
        if (array == null || string.IsNullOrWhiteSpace(id))
        {
            return;
        }

        for (int i = array.arraySize - 1; i >= 0; i--)
        {
            SerializedProperty element = array.GetArrayElementAtIndex(i);
            if (element != null && element.stringValue == id)
            {
                DeleteArrayElement(array, i);
            }
        }
    }

    private static string GetPerkDisplayName(PerkDefinition perk, string fallbackName)
    {
        if (perk == null)
        {
            return fallbackName;
        }

        string localizedName = GetLocalizedPerkName(perk);
        if (!string.IsNullOrWhiteSpace(localizedName))
        {
            return localizedName;
        }

        if (perk.perkName != null)
        {
            try
            {
                StringTableCollection collection = GetPerkCollection(perk);
                string friendlyKey = GetKeySuffix(GetReferencedKey(perk.perkName, collection));
                if (!string.IsNullOrWhiteSpace(friendlyKey))
                {
                    return friendlyKey;
                }
            }
            catch
            {
                // Localization may not be ready while the editor is loading.
            }
        }

        return fallbackName;
    }

    private static string GetLocalizedPerkName(PerkDefinition perk)
    {
        if (perk == null || perk.perkName == null || perk.perkName.IsEmpty)
        {
            return null;
        }

        try
        {
            StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection(perk.perkName.TableReference);
            if (collection == null)
            {
                return null;
            }

            Locale selectedLocale = LocalizationSettings.SelectedLocale;
            if (selectedLocale != null)
            {
                string selectedValue = GetLocalizedValue(collection, selectedLocale, perk.perkName);
                if (!string.IsNullOrWhiteSpace(selectedValue))
                {
                    return selectedValue;
                }
            }

            IReadOnlyList<Locale> locales = LocalizationEditorSettings.GetLocales();
            for (int i = 0; i < locales.Count; i++)
            {
                Locale locale = locales[i];
                if (selectedLocale != null && locale.Identifier == selectedLocale.Identifier)
                {
                    continue;
                }

                string value = GetLocalizedValue(collection, locale, perk.perkName);
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return value;
                }
            }
        }
        catch
        {
            // The localization system may not be initialized while the editor is
            // loading. Falling back to the key keeps the header useful.
        }

        return null;
    }

    private static string GetLocalizedValue(
        StringTableCollection collection,
        Locale locale,
        LocalizedString localizedString)
    {
        if (collection == null || locale == null || localizedString == null)
        {
            return null;
        }

        StringTable table = collection.GetTable(locale.Identifier) as StringTable;
        StringTableEntry entry = table?.GetEntryFromReference(localizedString.TableEntryReference);
        return entry != null ? entry.Value : null;
    }

    private static string GetKeySuffix(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return null;
        }

        string result = key.Trim();

        if (result.StartsWith("Perk.", StringComparison.Ordinal))
        {
            result = result.Substring("Perk.".Length);

            if (result.EndsWith(".Name", StringComparison.Ordinal))
            {
                result = result.Substring(0, result.Length - ".Name".Length);
            }
            else if (result.EndsWith(".Desc", StringComparison.Ordinal))
            {
                result = result.Substring(0, result.Length - ".Desc".Length);
            }
        }

        return result.Trim();
    }

    private static void DeleteArrayElement(SerializedProperty array, int index)
    {
        if (array == null)
        {
            return;
        }

        int oldSize = array.arraySize;
        array.DeleteArrayElementAtIndex(index);

        // Reference arrays sometimes only clear the reference on the first call.
        if (array.arraySize == oldSize)
        {
            array.DeleteArrayElementAtIndex(index);
        }
    }
}
