using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

// Окно прогона: разговор проигрывается текстом на своих флагах
public class DialoguePlaytestWindow : EditorWindow
{
    private readonly DialoguePlaytest playtest = new DialoguePlaytest();
    private readonly List<string> flagList = new List<string>();

    private DialogueDataNPC data;
    private string locale = "ru";
    private string newFlag = string.Empty;
    private Vector2 flagsScroll;
    private Vector2 logScroll;
    private GUIStyle npcStyle;
    private GUIStyle playerStyle;
    private Action<string> onNodeChanged;
    private string lastNodeId;

    public static void Open(DialogueDataNPC dialogue, string localeCode, Action<string> nodeChanged)
    {
        var window = GetWindow<DialoguePlaytestWindow>();
        window.titleContent = new GUIContent("Прогон");
        window.data = dialogue;
        window.locale = string.IsNullOrEmpty(localeCode) ? "ru" : localeCode;
        window.onNodeChanged = nodeChanged;
        window.Restart(true);
        window.Show();
    }

    private void Restart(bool keepFlags)
    {
        if (!keepFlags)
            playtest.flags.Clear();

        playtest.Start(data);
        lastNodeId = null;
        NotifyNode();
    }

    private void NotifyNode()
    {
        string nodeId = playtest.CurrentNodeId;
        if (nodeId == lastNodeId) return;

        lastNodeId = nodeId;
        if (!string.IsNullOrEmpty(nodeId))
            onNodeChanged?.Invoke(nodeId);
    }

    private void OnGUI()
    {
        if (npcStyle == null)
        {
            npcStyle = new GUIStyle(EditorStyles.wordWrappedLabel) { richText = true };
            playerStyle = new GUIStyle(EditorStyles.wordWrappedLabel) { richText = true, alignment = TextAnchor.UpperRight };
        }

        if (data == null)
        {
            EditorGUILayout.HelpBox("Открой прогон кнопкой «▶ Прогон» в окне «Сюжет».", MessageType.Info);
            return;
        }

        DrawToolbar();

        EditorGUILayout.BeginHorizontal();
        DrawFlags();
        DrawConversation();
        EditorGUILayout.EndHorizontal();
    }

    private void DrawToolbar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        GUILayout.Label(data.name, EditorStyles.boldLabel);
        GUILayout.FlexibleSpace();

        if (GUILayout.Button("Заново", EditorStyles.toolbarButton))
            Restart(false);
        if (GUILayout.Button(new GUIContent("Заново с этими флагами", "Начать сначала, не сбрасывая галочки"), EditorStyles.toolbarButton))
            Restart(true);
        if (GUILayout.Button(new GUIContent("Взять флаги игрока", "Скопировать флаги из сохранения, само сохранение не меняется"), EditorStyles.toolbarButton))
        {
            playtest.flags.Clear();
            playtest.flags.UnionWith(DialogueProgress.GetAllFlags());
        }
        if (GUILayout.Button("Очистить флаги", EditorStyles.toolbarButton))
            playtest.flags.Clear();

        EditorGUILayout.EndHorizontal();
    }

    private void DrawFlags()
    {
        EditorGUILayout.BeginVertical(GUILayout.Width(220f));
        EditorGUILayout.LabelField("Флаги прогона", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Не трогают сохранение игрока", EditorStyles.miniLabel);

        flagList.Clear();
        flagList.AddRange(DialogueFlagGUI.GetRegistryFlags());
        foreach (string flag in playtest.flags)
        {
            if (!flagList.Contains(flag))
                flagList.Add(flag);
        }
        flagList.Sort(StringComparer.Ordinal);

        flagsScroll = EditorGUILayout.BeginScrollView(flagsScroll);
        foreach (string flag in flagList)
        {
            bool has = playtest.flags.Contains(flag);
            bool newHas = EditorGUILayout.ToggleLeft(flag, has);
            if (newHas == has) continue;

            if (newHas)
                playtest.flags.Add(flag);
            else
                playtest.flags.Remove(flag);
        }
        EditorGUILayout.EndScrollView();

        EditorGUILayout.BeginHorizontal();
        newFlag = EditorGUILayout.TextField(newFlag);
        if (GUILayout.Button("+", GUILayout.Width(22f)) && !string.IsNullOrEmpty(newFlag.Trim()))
        {
            playtest.flags.Add(newFlag.Trim());
            newFlag = string.Empty;
            GUI.FocusControl(null);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndVertical();
    }

    private void DrawConversation()
    {
        EditorGUILayout.BeginVertical();

        string npcName = DialogueLocalizationGUI.GetText(data.npcName, locale);
        if (string.IsNullOrEmpty(npcName)) npcName = "NPC";

        logScroll = EditorGUILayout.BeginScrollView(logScroll);
        foreach (var entry in playtest.log)
        {
            if (entry.isPlayer)
            {
                string text = DialogueLocalizationGUI.GetText(entry.choice.text, locale);
                string mode = entry.choice.showAsLine ? " <color=#888888>(репликой)</color>" : " <color=#888888>(только кнопка)</color>";
                GUILayout.Label("<b>Герой:</b> " + text + mode + Effects(entry.choice.effects), playerStyle);
            }
            else
            {
                string text = DialogueLocalizationGUI.GetText(entry.line.text, locale);
                GUILayout.Label("<color=#888888>[" + entry.nodeId + "]</color> <b>" + npcName + ":</b> " + text
                    + Animation(entry.line) + Effects(entry.line.effects), npcStyle);
            }
            GUILayout.Space(4f);
        }
        EditorGUILayout.EndScrollView();

        EditorGUILayout.Space(6f);
        DrawControls();

        EditorGUILayout.EndVertical();
    }

    private void DrawControls()
    {
        switch (playtest.state)
        {
            case DialoguePlaytest.State.Line:
                if (GUILayout.Button("Дальше", GUILayout.Height(28f)))
                    Step(() => playtest.Next());
                break;

            case DialoguePlaytest.State.Choices:
                for (int i = 0; i < playtest.visibleChoices.Count; i++)
                {
                    int index = i;
                    string text = DialogueLocalizationGUI.GetText(playtest.visibleChoices[i].text, locale);
                    if (GUILayout.Button((i + 1) + ". " + (string.IsNullOrEmpty(text) ? "(пустой вариант)" : text), GUILayout.Height(24f)))
                        Step(() => playtest.Choose(index));
                }

                foreach (var hidden in playtest.hiddenChoices)
                {
                    string text = DialogueLocalizationGUI.GetText(hidden.text, locale);
                    EditorGUILayout.LabelField("Скрыт: «" + text + "», условие: " + Conditions(hidden.conditions), EditorStyles.miniLabel);
                }
                break;

            default:
                EditorGUILayout.HelpBox("Разговор окончен.", MessageType.Info);
                break;
        }
    }

    private void Step(Action action)
    {
        action();
        logScroll.y = float.MaxValue;
        NotifyNode();
        GUIUtility.ExitGUI();
    }

    private static string Animation(DialogueNodeLine line)
    {
        if (line.animationMode == DialogueAnimationMode.Clip && line.animation != null)
            return " <color=#8cc8ff>▶ " + line.animation.name + "</color>";
        if (line.animationMode == DialogueAnimationMode.Clear)
            return " <color=#8cc8ff>▶ стоять как в мире</color>";
        return string.Empty;
    }

    private static string Effects(DialogueFlagEffect[] effects)
    {
        if (effects == null || effects.Length == 0) return string.Empty;

        var builder = new StringBuilder();
        foreach (var effect in effects)
        {
            if (effect == null || string.IsNullOrEmpty(effect.flag)) continue;
            builder.Append(' ').Append(effect.set ? "+" : "-").Append(effect.flag);
        }
        return builder.Length > 0 ? " <color=#8ce68c>" + builder + "</color>" : string.Empty;
    }

    private static string Conditions(DialogueFlagCondition[] conditions)
    {
        var builder = new StringBuilder();
        foreach (var condition in conditions)
        {
            if (condition == null || string.IsNullOrEmpty(condition.flag)) continue;
            if (builder.Length > 0) builder.Append(", ");
            builder.Append(condition.mustHave ? condition.flag : "нет " + condition.flag);
        }
        return builder.ToString();
    }
}
