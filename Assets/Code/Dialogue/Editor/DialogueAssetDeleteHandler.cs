using System.Collections.Generic;
using UnityEditor;

// При удалении разговора из окна Project предлагает убрать и его тексты из таблицы локализации
public class DialogueAssetDeleteHandler : AssetModificationProcessor
{
    private static AssetDeleteResult OnWillDeleteAsset(string assetPath, RemoveAssetOptions options)
    {
        var dialogues = FindDialogues(assetPath);
        if (dialogues.Count == 0) return AssetDeleteResult.DidNotDelete;

        var keys = new List<DialogueLocalizationSync.KeyRef>();
        foreach (var data in dialogues)
            keys.AddRange(DialogueLocalizationSync.CollectNodeKeys(data));

        if (keys.Count == 0) return AssetDeleteResult.DidNotDelete;

        bool removeTexts = EditorUtility.DisplayDialog("Удаление разговора",
            "Удалить вместе с " + assetPath + " его тексты из таблицы локализации?\n"
            + "Тексты, которые используются где-то еще, останутся.",
            "Удалить тексты", "Оставить тексты");

        if (removeTexts)
        {
            // Файл удаляется без Undo, поэтому и таблицы правим без него
            DialogueLocalizationSync.RemoveUnusedKeys(keys, dialogues, false);
            EditorApplication.delayCall += AssetDatabase.SaveAssets;
        }

        // Сам файл удаляет Unity
        return AssetDeleteResult.DidNotDelete;
    }

    private static List<DialogueDataNPC> FindDialogues(string assetPath)
    {
        var result = new List<DialogueDataNPC>();

        if (AssetDatabase.IsValidFolder(assetPath))
        {
            foreach (string guid in AssetDatabase.FindAssets("t:DialogueDataNPC", new[] { assetPath }))
            {
                var data = AssetDatabase.LoadAssetAtPath<DialogueDataNPC>(AssetDatabase.GUIDToAssetPath(guid));
                if (data != null) result.Add(data);
            }
            return result;
        }

        var single = AssetDatabase.LoadAssetAtPath<DialogueDataNPC>(assetPath);
        if (single != null) result.Add(single);
        return result;
    }
}
