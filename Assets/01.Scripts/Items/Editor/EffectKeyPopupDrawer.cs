using System;
using UnityEditor;
using UnityEngine;

/// <summary>
/// [EffectKeyPopup] 이 붙은 글자 칸을 EffectKey 드롭다운으로 그린다.
/// 목록에 없는 글자(오타 등)가 들어 있으면 빨간 경고와 함께 그 글자를 맨 위에 보여 준다.
/// </summary>
[CustomPropertyDrawer(typeof(EffectKeyPopupAttribute))]
internal sealed class EffectKeyPopupDrawer : PropertyDrawer
{
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        // 글자 칸이 아니면 기본 모양으로
        if (property.propertyType != SerializedPropertyType.String)
        {
            EditorGUI.PropertyField(position, property, label);
            return;
        }

        string[] names = EffectKeys.Names();
        string current = property.stringValue;
        bool known = EffectKeys.TryParse(current, out EffectKey key) || string.IsNullOrWhiteSpace(current);
        int index = known ? Array.IndexOf(names, (string.IsNullOrWhiteSpace(current) ? EffectKey.None : key).ToString()) : -1;

        // 알 수 없는 글자는 목록 맨 앞에 "(알 수 없음)" 으로 붙여서 지우지 않고 보여 준다
        string[] options = names;
        if (!known)
        {
            options = new string[names.Length + 1];
            options[0] = $"{current} (알 수 없음)";
            Array.Copy(names, 0, options, 1, names.Length);
            index = 0;
        }

        EditorGUI.BeginProperty(position, label, property);
        Color previous = GUI.color;
        if (!known) GUI.color = new Color(1f, 0.55f, 0.55f);
        int picked = EditorGUI.Popup(position, label.text, index, options);
        GUI.color = previous;

        // 다른 값을 고르면 그 이름을 글자로 저장한다
        if (picked != index)
            property.stringValue = known ? names[picked] : picked == 0 ? current : names[picked - 1];
        EditorGUI.EndProperty();
    }
}
