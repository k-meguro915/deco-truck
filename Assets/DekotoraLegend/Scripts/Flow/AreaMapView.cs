using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// 依頼一覧の右の地図（天気予報図）。エリア（AreaCatalog）の形・名前・今夜の天気の絵を再生時に並べ、
    /// 選んでいるエリアをハイライトし、ほかは暗くする。
    /// エリアのアセットを足せば地図にも出る（形 outline が3点以上あるもの）。地図の板（map）は全エリアの形が入る大きさにし、
    /// この枠に収まるように縮める。名前の文字は labelTemplate を写して作る。
    /// 組み立てはメニュー「車庫の UI を作る」（GarageSceneBuilder.BuildAreaMap）。
    /// </summary>
    public class AreaMapView : MonoBehaviour
    {
        [Tooltip("地図の板（エリアの形と名前を入れる。大きさは再生時に決める）")]
        public RectTransform map;
        [Tooltip("名前の文字の見本（非表示のまま置いておく）")]
        public Text labelTemplate;
        [Tooltip("今夜の天気の絵の見本（非表示のまま置いておく）。名前の横に出す")]
        public WeatherIconView iconTemplate;
        [Tooltip("天気の絵を、名前の位置からどれだけずらすか（地図の座標。x は右・y は下）")]
        public Vector2 iconOffset = new Vector2(50f, 0f);

        [Header("色")]
        public Color onFill = new Color(1f, 0.45f, 0.35f, 0.32f);
        public Color onLine = new Color(1f, 0.45f, 0.35f, 1f);
        public Color offFill = new Color(0.094f, 0.106f, 0.153f, 1f);
        public Color offLine = new Color(0.21f, 0.23f, 0.31f, 1f);
        public Color onLabel = Color.white;
        public Color offLabel = new Color(0.44f, 0.46f, 0.53f, 1f);
        public float onLineWidth = 3f;
        public float offLineWidth = 1.5f;
        [Tooltip("枠に対する地図の大きさ（1 で枠いっぱい）")]
        [Range(0.5f, 1f)] public float fit = 0.94f;
        [Tooltip("形のまわりの余白（地図の座標）")]
        public float margin = 20f;

        readonly List<PrefectureShape> shapes = new List<PrefectureShape>();
        readonly List<Text> labels = new List<Text>();
        readonly Dictionary<string, WeatherIconView> icons = new Dictionary<string, WeatherIconView>();
        bool built;

        void OnEnable() { Fit(); }
        void OnRectTransformDimensionsChange() { Fit(); }

        void Fit()
        {
            if (map == null) return;
            Rect r = ((RectTransform)transform).rect;
            Vector2 size = map.sizeDelta;
            if (r.width <= 0f || r.height <= 0f || size.x <= 0f || size.y <= 0f) return;
            float s = Mathf.Min(r.width / size.x, r.height / size.y) * fit;
            map.localScale = new Vector3(s, s, 1f);
        }

        /// <summary>エリアの形と名前を並べる（最初の1回だけ）。</summary>
        void Build()
        {
            if (built || map == null) return;
            built = true;
            // 前に置いたもの（エディタで作った見本の形など）を片付ける。名前の見本は残す
            for (int i = map.childCount - 1; i >= 0; i--)
            {
                Transform c = map.GetChild(i);
                if (labelTemplate != null && c == labelTemplate.transform) continue;
                if (iconTemplate != null && c == iconTemplate.transform) continue;
                Destroy(c.gameObject);
            }
            if (labelTemplate != null) labelTemplate.gameObject.SetActive(false);
            if (iconTemplate != null) iconTemplate.gameObject.SetActive(false);

            // 全エリアの形が入る大きさ
            bool any = false;
            Vector2 min = Vector2.zero, max = Vector2.zero;
            foreach (AreaData a in AreaCatalog.All)
            {
                if (!a.HasOutline) continue;
                foreach (Vector2 p in a.outline)
                {
                    if (!any) { min = max = p; any = true; }
                    min = Vector2.Min(min, p);
                    max = Vector2.Max(max, p);
                }
            }
            if (!any) return;
            Vector2 origin = min - Vector2.one * margin;
            map.sizeDelta = max - min + Vector2.one * margin * 2f;

            foreach (AreaData a in AreaCatalog.All)
            {
                if (!a.HasOutline) continue;
                RectTransform rt = new GameObject("Shape_" + a.Id, typeof(RectTransform)).GetComponent<RectTransform>();
                rt.gameObject.layer = gameObject.layer;
                rt.SetParent(map, false);
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                PrefectureShape s = rt.gameObject.AddComponent<PrefectureShape>();
                s.areaId = a.Id;
                Vector2[] pts = new Vector2[a.outline.Length];
                for (int i = 0; i < pts.Length; i++) pts[i] = a.outline[i] - origin;
                s.SetPoints(pts);
                s.SetLook(offFill, offLine, offLineWidth);
                shapes.Add(s);
            }
            if (labelTemplate != null)
                foreach (AreaData a in AreaCatalog.All)
                {
                    if (!a.HasOutline) continue;
                    Text t = Instantiate(labelTemplate, map);
                    t.name = "Label_" + a.Id;
                    t.text = a.displayName;
                    t.gameObject.SetActive(true);
                    RectTransform rt = t.rectTransform;
                    rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    Vector2 p = a.labelPosition - origin;
                    rt.anchoredPosition = new Vector2(p.x, -p.y);
                    labels.Add(t);
                }
            if (iconTemplate != null)
                foreach (AreaData a in AreaCatalog.All)
                {
                    if (!a.HasOutline) continue;
                    WeatherIconView v = Instantiate(iconTemplate, map);
                    v.name = "Weather_" + a.Id;
                    v.gameObject.SetActive(true);
                    RectTransform rt = (RectTransform)v.transform;
                    rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    Vector2 p = a.labelPosition + iconOffset - origin;
                    rt.anchoredPosition = new Vector2(p.x, -p.y);
                    icons[a.Id] = v;
                }
            Fit();
        }

        /// <summary>このエリアをハイライトする。</summary>
        public void Highlight(string areaId)
        {
            Build();
            foreach (PrefectureShape s in shapes)
            {
                if (s == null) continue;
                bool on = s.areaId == areaId;
                s.SetLook(on ? onFill : offFill, on ? onLine : offLine, on ? onLineWidth : offLineWidth);
                if (on) s.transform.SetAsLastSibling();   // 太い縁取りがとなりのエリアに隠れないように
            }
            foreach (Text t in labels)
            {
                if (t == null) continue;
                bool on = t.name == "Label_" + areaId;
                t.color = on ? onLabel : offLabel;
                t.fontStyle = on ? FontStyle.Bold : FontStyle.Normal;
                t.transform.SetAsLastSibling();   // 名前は形より手前
            }
            foreach (WeatherIconView v in icons.Values)
                if (v != null) v.transform.SetAsLastSibling();   // 天気の絵も形より手前
        }

        /// <summary>天気予報図：エリアごとに今夜の天気の絵を出す。</summary>
        public void ShowWeather(PlayerState s)
        {
            Build();
            foreach (KeyValuePair<string, WeatherIconView> kv in icons)
                if (kv.Value != null) kv.Value.Set(s != null ? s.AreaWeather(kv.Key) : WeatherKind.Clear);
        }
    }
}
