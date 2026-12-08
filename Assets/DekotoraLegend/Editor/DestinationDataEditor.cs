// 届け先アセットのインスペクター（エディタ専用）
// ・種類が「高速」のときだけ、高速の項目を出す。到着IC は路線の IC の一覧から、町の届け先は町の届け先の一覧から選ぶ
// ・種類が「町」のときは、高速の項目を隠す
using System.Collections.Generic;
using DekotoraLegend;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(DestinationData))]
public class DestinationDataEditor : Editor
{
    static readonly string[] HighwayFields = { "highwayRoute", "exitIc", "centerName", "townDestinationId" };

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        DestinationData d = (DestinationData)target;
        bool highway = d.IsHighway;

        SerializedProperty p = serializedObject.GetIterator();
        bool enter = true;
        while (p.NextVisible(enter))
        {
            enter = false;
            if (p.name == "m_Script") continue;
            if (System.Array.IndexOf(HighwayFields, p.name) >= 0) continue;      // 下でまとめて描く
            if (highway && p.name == "courseIndex") continue;                    // 高速は町の道筋を使わない
            EditorGUILayout.PropertyField(p, true);
        }

        if (highway) DrawHighway(d);
        serializedObject.ApplyModifiedProperties();
    }

    void DrawHighway(DestinationData d)
    {
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("高速", EditorStyles.boldLabel);
        SerializedProperty route = serializedObject.FindProperty("highwayRoute");
        EditorGUILayout.PropertyField(route, new GUIContent("路線データ"));
        HighwayRoute r = HighwayRoute.Load(route.stringValue);
        if (r == null)
        {
            EditorGUILayout.HelpBox("路線データ「" + route.stringValue + "」が Resources に無い", MessageType.Error);
            return;
        }

        // 到着IC：出口のある IC の一覧から選ぶ
        List<string> ics = new List<string>();
        foreach (HighwayRoute.Joint j in r.Joints)
            if (j.Selectable && (j.CanExit(1f) || j.CanExit(-1f))) ics.Add(j.Label);
        SerializedProperty exit = serializedObject.FindProperty("exitIc");
        int cur = ics.IndexOf(exit.stringValue);
        List<string> shown = new List<string>(ics);
        if (cur < 0) { shown.Insert(0, exit.stringValue.Length > 0 ? "（路線に無い：" + exit.stringValue + "）" : "（選ぶ）"); cur = 0; }
        int pick = EditorGUILayout.Popup("到着IC", cur, shown.ToArray());
        string picked = shown.Count != ics.Count ? (pick > 0 ? ics[pick - 1] : exit.stringValue) : ics[pick];
        if (picked != exit.stringValue) exit.stringValue = picked;

        SerializedProperty center = serializedObject.FindProperty("centerName");
        EditorGUILayout.PropertyField(center, new GUIContent("物流センターの名前"));

        // 降りた後の町の届け先：町の届け先の一覧から選ぶ（空なら高速だけ）
        List<string> ids = new List<string> { "" };
        List<string> labels = new List<string> { "（なし：高速だけ走る）" };
        foreach (DestinationData t in DestinationCatalog.All)
            if (!t.IsHighway) { ids.Add(t.Id); labels.Add(t.Id + "（" + t.displayName + "）"); }
        SerializedProperty town = serializedObject.FindProperty("townDestinationId");
        int ti = ids.IndexOf(town.stringValue);
        if (ti < 0) { ids.Add(town.stringValue); labels.Add("（無い届け先：" + town.stringValue + "）"); ti = ids.Count - 1; }
        int tp = EditorGUILayout.Popup("降りた後の町の届け先", ti, labels.ToArray());
        if (ids[tp] != town.stringValue) town.stringValue = ids[tp];

        if (GUILayout.Button("表示名・物流センター名を到着IC から入れる") && exit.stringValue.Length > 0)
        {
            int k = HighwayJobs.FindIc(r, exit.stringValue);
            if (k >= 0)
            {
                serializedObject.FindProperty("displayName").stringValue = r.Joints[k].Label;
                center.stringValue = r.Joints[k].Place + "物流センター";
                serializedObject.FindProperty("placeName").stringValue = center.stringValue;
            }
        }
        if (town.stringValue.Length > 0)
            EditorGUILayout.HelpBox("IC を降りた後、町の届け先まで走る（本番の走行シーンが高速に対応してから）。", MessageType.Info);
    }
}
