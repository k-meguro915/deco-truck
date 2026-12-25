using System.Collections.Generic;
using DekotoraLegend;
using UnityEditor;
using UnityEngine;

/// <summary>[BrandId] を付けた文字列を、ブランドの一覧（Resources/Brands）から選ぶ欄にする。一覧に無い ID はそのまま残して「（無い）」と出す。</summary>
[CustomPropertyDrawer(typeof(BrandIdAttribute))]
public class BrandIdDrawer : PropertyDrawer
{
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        string cur = property.stringValue;
        List<string> ids = new List<string> { "" };
        List<GUIContent> names = new List<GUIContent> { new GUIContent("（なし）") };
        foreach (BrandData b in BrandCatalog.All)
        {
            if (b == null) continue;   // 消したアセット
            ids.Add(b.Id);
            names.Add(new GUIContent(b.displayName + "（" + b.Id + "）"));
        }
        int index = ids.IndexOf(cur);
        if (index < 0)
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
