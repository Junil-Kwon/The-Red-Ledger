using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// [UnlockId] 가 붙은 string 필드를 드롭다운으로 그린다.
/// 선택지는 StoryIds.Unlock 의 const string 을 그대로 읽어 만들므로, 상수를 하나 추가하면 여기에도 바로 나타난다.
/// </summary>
[CustomPropertyDrawer(typeof(UnlockIdAttribute))]
public class UnlockIdDrawer : PropertyDrawer
{
    private const string NoneLabel = "(없음)";

    private static string[] _ids;          // [0] 은 "" (없음)
    private static GUIContent[] _labels;

    private static void EnsureOptions()
    {
        if (_ids != null) return;

        var ids = new List<string> { "" };
        var labels = new List<GUIContent> { new GUIContent(NoneLabel) };

        foreach (FieldInfo field in typeof(StoryIds.Unlock).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            if (!field.IsLiteral || field.FieldType != typeof(string)) continue;

            string id = (string)field.GetRawConstantValue();
            ids.Add(id);
            labels.Add(new GUIContent($"{field.Name}  ({id})"));
        }

        _ids = ids.ToArray();
        _labels = labels.ToArray();
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        if (property.propertyType != SerializedPropertyType.String)
        {
            EditorGUI.PropertyField(position, property, label);
            return;
        }

        EnsureOptions();

        string[] ids = _ids;
        GUIContent[] labels = _labels;
        int index = Array.IndexOf(ids, property.stringValue ?? "");

        // 상수가 지워졌거나 이름이 바뀌어 더는 없는 ID. 값을 몰래 지우지 않고 그대로 보여 주며 경고한다.
        if (index < 0)
        {
            ids = new List<string>(_ids) { property.stringValue }.ToArray();
            labels = new List<GUIContent>(_labels) { new GUIContent($"! {property.stringValue}  (StoryIds.Unlock 에 없음)") }.ToArray();
            index = ids.Length - 1;
        }

        EditorGUI.BeginProperty(position, label, property);
        EditorGUI.showMixedValue = property.hasMultipleDifferentValues;
        EditorGUI.BeginChangeCheck();
        int picked = EditorGUI.Popup(position, label, index, labels);
        if (EditorGUI.EndChangeCheck()) property.stringValue = ids[picked];
        EditorGUI.showMixedValue = false;
        EditorGUI.EndProperty();
    }
}
