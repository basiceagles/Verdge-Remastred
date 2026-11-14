using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class DialogueFlagGUI
{
    private const string RegistryPath = "Assets/Dialogues/DialogueFlags.asset";
    private const float LabelWidth = 90f;

    private static readonly Color KnownOnColor = new Color(0.55f, 0.9f, 0.55f);
    private static readonly Color KnownOffColor = new Color(0.95f, 0.55f, 0.55f);
    private static readonly Color UnknownColor = new Color(1f, 0.85f, 0.3f);

    // Ширина для переноса чипов, если они рисуются не во всю ширину окна. 0 значит ширина окна
    public static float maxWidthOverride;

    private static DialogueFlagRegistry registry;
    private static bool registrySearched;

    static DialogueFlagGUI()
    {
        EditorApplication.projectChanged += () => registrySearched = false;
    }

    public static DialogueFlagRegistry Registry
    {
        get
        {
            if (registry == null && !registrySearched)
            {
                registrySearched = true;
                string[] guids = AssetDatabase.FindAssets("t:DialogueFlagRegistry");
                if (guids.Length > 0)
                {
                    registry = AssetDatabase.LoadAssetAtPath<DialogueFlagRegistry>(AssetDatabase.GUIDToAssetPath(guids[0]));
                }
            }
            return registry;
        }
    }

    public static bool IsKnown(string flag)
    {
        return Registry != null && Registry.Contains(flag);
    }

    public static List<string> GetRegistryFlags()
    {
        var result = new List<string>();
        if (Registry == null) return result;

        foreach (var flag in Registry.flags)
        {
            if (flag != null && !string.IsNullOrEmpty(flag.name) && !result.Contains(flag.name))
                result.Add(flag.name);
        }
        result.Sort(StringComparer.Ordinal);
        return result;
    }

    public static void AddToRegistry(string flagName)
    {
        if (string.IsNullOrEmpty(flagName)) return;

        if (Registry == null)
        {
            registry = ScriptableObject.CreateInstance<DialogueFlagRegistry>();
            AssetDatabase.CreateAsset(registry, AssetDatabase.GenerateUniqueAssetPath(RegistryPath));
        }

        if (registry.Contains(flagName)) return;

        Undo.RecordObject(registry, "Add Dialogue Flag");
        registry.flags.Add(new DialogueFlagRegistry.Flag { name = flagName });
        EditorUtility.SetDirty(registry);
        AssetDatabase.SaveAssets();
    }

    // Условия: зеленый чип "есть", красный "нет". Клик переключает
    public static void DrawConditions(SerializedProperty array, string label, string newFlagPrefix)
    {
        DrawChips(array, label, "mustHave", "есть ", "нет ", newFlagPrefix);
    }

    // Эффекты: "+" ставит флаг, "-" снимает
    public static void DrawEffects(SerializedProperty array, string label, string newFlagPrefix)
    {
        DrawChips(array, label, "set", "+ ", "- ", newFlagPrefix);
    }

    private static void DrawChips(SerializedProperty array, string label, string stateField, string onPrefix, string offPrefix, string newFlagPrefix)
    {
        float maxWidth = maxWidthOverride > 0f ? maxWidthOverride : EditorGUIUtility.currentViewWidth - 40f;
        float x = LabelWidth;
        bool changed = false;
        int removeIndex = -1;

        EditorGUILayout.BeginHorizontal();
        GUILayout.Label(label, EditorStyles.miniLabel, GUILayout.Width(LabelWidth));

        for (int i = 0; i < array.arraySize; i++)
        {
            SerializedProperty item = array.GetArrayElementAtIndex(i);
            SerializedProperty flagProp = item.FindPropertyRelative("flag");
            SerializedProperty stateProp = item.FindPropertyRelative(stateField);

            bool known = IsKnown(flagProp.stringValue);
            var content = new GUIContent(
                (stateProp.boolValue ? onPrefix : offPrefix) + flagProp.stringValue,
                known ? "Клик переключает" : "Флага нет в реестре. Клик переключает");

            float width = EditorStyles.miniButtonLeft.CalcSize(content).x + 22f;
            if (x + width > maxWidth && x > LabelWidth)
            {
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.BeginHorizontal();
                GUILayout.Space(LabelWidth + 4f);
                x = LabelWidth;
            }

            Color oldColor = GUI.backgroundColor;
            GUI.backgroundColor = !known ? UnknownColor : (stateProp.boolValue ? KnownOnColor : KnownOffColor);

            if (GUILayout.Button(content, EditorStyles.miniButtonLeft))
            {
                stateProp.boolValue = !stateProp.boolValue;
                changed = true;
            }
            if (GUILayout.Button("x", EditorStyles.miniButtonRight, GUILayout.Width(18f)))
            {
                removeIndex = i;
            }

            GUI.backgroundColor = oldColor;
            x += width;
        }

        Rect plusRect = GUILayoutUtility.GetRect(new GUIContent("+"), EditorStyles.miniButton, GUILayout.Width(24f));
        if (GUI.Button(plusRect, new GUIContent("+", "Добавить флаг"), EditorStyles.miniButton))
        {
            Vector2 screenPos = GUIUtility.GUIToScreenPoint(new Vector2(plusRect.x, plusRect.yMax));
            ShowAddMenu(array.Copy(), stateField, newFlagPrefix, screenPos);
        }

        GUILayout.FlexibleSpace();
        EditorGUILayout.EndHorizontal();

        if (removeIndex >= 0)
        {
            array.DeleteArrayElementAtIndex(removeIndex);
            changed = true;
        }

        if (changed)
        {
            array.serializedObject.ApplyModifiedProperties();
            GUIUtility.ExitGUI();
        }
    }

    private static void ShowAddMenu(SerializedProperty array, string stateField, string newFlagPrefix, Vector2 screenPos)
    {
        var menu = new GenericMenu();
        List<string> flags = GetRegistryFlags();

        foreach (var flag in flags)
        {
            string flagName = flag;
            menu.AddItem(new GUIContent(flagName), false, () => AddChip(array, stateField, flagName));
        }

        if (flags.Count > 0)
            menu.AddSeparator("");

        menu.AddItem(new GUIContent("Новый флаг..."), false, () =>
        {
            DialogueNewFlagWindow.Open(screenPos, newFlagPrefix, flagName =>
            {
                AddToRegistry(flagName);
                AddChip(array, stateField, flagName);
            });
        });

        menu.ShowAsContext();
    }

    private static void AddChip(SerializedProperty array, string stateField, string flagName)
    {
        array.serializedObject.Update();

        array.arraySize++;
        SerializedProperty item = array.GetArrayElementAtIndex(array.arraySize - 1);
        item.FindPropertyRelative("flag").stringValue = flagName;
        item.FindPropertyRelative(stateField).boolValue = true;

        array.serializedObject.ApplyModifiedProperties();
    }
}

public class DialogueNewFlagWindow : EditorWindow
{
    private string flagName = string.Empty;
    private Action<string> onCreate;
    private bool focusSet;

    public static void Open(Vector2 screenPos, string prefix, Action<string> onCreate)
    {
        var window = CreateInstance<DialogueNewFlagWindow>();
        window.titleContent = new GUIContent("Новый флаг");
        window.flagName = prefix ?? string.Empty;
        window.onCreate = onCreate;
        window.position = new Rect(screenPos.x, screenPos.y, 320f, 80f);
        window.ShowAuxWindow();
    }

    private void OnGUI()
    {
        Event e = Event.current;
        bool enterPressed = e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter);

        EditorGUILayout.LabelField("Имя флага, например Cube/Helped", EditorStyles.miniLabel);

        GUI.SetNextControlName("FlagName");
        flagName = EditorGUILayout.TextField(flagName);
        if (!focusSet)
        {
            EditorGUI.FocusTextInControl("FlagName");
            focusSet = true;
        }

        string trimmed = flagName.Trim();
        bool valid = trimmed.Length > 0 && !trimmed.EndsWith("/");

        GUI.enabled = valid;
        bool create = GUILayout.Button("Создать");
        GUI.enabled = true;

        if (valid && (create || enterPressed))
        {
            onCreate?.Invoke(trimmed);
            Close();
            GUIUtility.ExitGUI();
        }
    }
}
