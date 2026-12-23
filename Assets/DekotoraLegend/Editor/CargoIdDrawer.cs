using System.Collections.Generic;
using DekotoraLegend;
using UnityEditor;
using UnityEngine;

/// <summary>[CargoId] を付けた文字列を、荷物の一覧（Resources/Cargo）から選ぶ欄にする。一覧に無い ID はそのまま残して「（無い）」と出す。</summary>
[CustomPropertyDrawer(typeof(CargoIdAttribute))]
public class CargoIdDrawer : PropertyDrawer
{
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        if (property.propertyType != SerializedPropertyType.String)
        {
            EditorGUI.PropertyField(position, property, label);
            return;
        }
        string cur = property.stringValue;
        List<string> ids = new List<string>();
        List<GUIContent> names = new List<GUIContent>();
        foreach (CargoData c in CargoCatalog.All)
        {
            if (c == null) continue;   // 消したアセット
            ids.Add(c.Id);
            names.Add(new GUIContent(c.displayName + "（" + c.Id + "）"));
        }
        int index = ids.IndexOf(cur);
        if (index < 0)
        {
            index = ids.Count;
            ids.Add(cur);
            names.Add(new GUIContent(string.IsNullOrEmpty(cur) ? "（選んでいない）" : cur + "（無い）"));
        }
        EditorGUI.BeginProperty(position, label, property);
        int next = EditorGUI.Popup(position, label, index, names.ToArray());
        if (next != index) property.stringValue = ids[next];
        EditorGUI.EndProperty();
    }
}
