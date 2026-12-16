using System.Collections.Generic;
using DekotoraLegend;
using UnityEditor;
using UnityEngine;

/// <summary>[AreaId] を付けた文字列を、エリアの一覧（Resources/Areas）から選ぶ欄にする。一覧に無い ID はそのまま残して「（無い）」と出す。</summary>
[CustomPropertyDrawer(typeof(AreaIdAttribute))]
public class AreaIdDrawer : PropertyDrawer
{
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        if (property.propertyType != SerializedPropertyType.String)
        {
            EditorGUI.PropertyField(position, property, label);
            return;
        }
        IReadOnlyList<AreaData> areas = AreaCatalog.All;
        List<string> ids = new List<string>();
        List<GUIContent> names = new List<GUIContent>();
        string cur = property.stringValue;
        ids.Add("");
        names.Add(new GUIContent("（空：" + AreaCatalog.Name(AreaCatalog.HomeId) + "）"));
        int index = 0;
        foreach (AreaData a in areas)
        {
            if (a.Id == cur) index = ids.Count;
            ids.Add(a.Id);
            names.Add(new GUIContent(a.displayName + "（" + a.Id + "）"));
        }
        if (!string.IsNullOrEmpty(cur) && index == 0)
        {
            index = ids.Count;
            ids.Add(cur);
            names.Add(new GUIContent(cur + "（無い）"));
        }
        EditorGUI.BeginProperty(position, label, property);
        int next = EditorGUI.Popup(position, label, index, names.ToArray());
        if (next != index) property.stringValue = ids[next];
        EditorGUI.EndProperty();
    }
}
