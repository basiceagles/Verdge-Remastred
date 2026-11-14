using UnityEditor;
using UnityEngine;

// Настройки звука печати с русскими подписями и подсказкой про длинные клипы
[CustomPropertyDrawer(typeof(DialogueTypingSound))]
public class DialogueTypingSoundDrawer : PropertyDrawer
{
    private const float LongClipSeconds = 1f;
    private static readonly string[] ModeNames = { "Пока печатается", "На каждую букву" };

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        float line = EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;
        if (!property.isExpanded)
            return line;

        int rows = 4;
        if (IsPerLetter(property))
            rows += 2;

        float height = line * rows;
        if (NeedsLongClipWarning(property))
            height += WarningHeight + EditorGUIUtility.standardVerticalSpacing;
        return height;
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);

        float line = EditorGUIUtility.singleLineHeight;
        float step = line + EditorGUIUtility.standardVerticalSpacing;
        var row = new Rect(position.x, position.y, position.width, line);

        property.isExpanded = EditorGUI.Foldout(row, property.isExpanded, label, true);
        if (!property.isExpanded)
        {
            EditorGUI.EndProperty();
            return;
        }

        EditorGUI.indentLevel++;

        row.y += step;
        EditorGUI.PropertyField(row, property.FindPropertyRelative("clip"), new GUIContent("Клип", "Без клипа звука нет"));

        row.y += step;
        SerializedProperty mode = property.FindPropertyRelative("mode");
        mode.enumValueIndex = EditorGUI.Popup(row, "Режим", mode.enumValueIndex, ModeNames);

        row.y += step;
        EditorGUI.PropertyField(row, property.FindPropertyRelative("volume"), new GUIContent("Громкость"));

        if (IsPerLetter(property))
        {
            row.y += step;
            EditorGUI.PropertyField(row, property.FindPropertyRelative("lettersPerSound"), new GUIContent("Каждые N букв"));

            row.y += step;
            EditorGUI.PropertyField(row, property.FindPropertyRelative("pitchVariation"), new GUIContent("Разброс высоты"));
        }

        if (NeedsLongClipWarning(property))
        {
            var warning = new Rect(position.x, row.y + step, position.width, WarningHeight);
            EditorGUI.HelpBox(EditorGUI.IndentedRect(warning),
                "Клип длинный. В режиме «На каждую букву» будет звучать только его начало. Для длинного звука выбери «Пока печатается».",
                MessageType.Warning);
        }

        EditorGUI.indentLevel--;
        EditorGUI.EndProperty();
    }

    private static float WarningHeight
    {
        get { return EditorGUIUtility.singleLineHeight * 2.5f; }
    }

    private static bool IsPerLetter(SerializedProperty property)
    {
        return property.FindPropertyRelative("mode").enumValueIndex == (int)DialogueTypingSoundMode.PerLetter;
    }

    private static bool NeedsLongClipWarning(SerializedProperty property)
    {
        var clip = property.FindPropertyRelative("clip").objectReferenceValue as AudioClip;
        return clip != null && IsPerLetter(property) && clip.length > LongClipSeconds;
    }
}
