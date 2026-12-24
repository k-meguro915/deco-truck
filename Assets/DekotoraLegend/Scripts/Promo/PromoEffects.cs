using System.Collections.Generic;
using UnityEngine;
using Image = UnityEngine.UI.Image;

namespace DekotoraLegend
{
    /// <summary>
    /// 宣伝走行で、見てもらえた瞬間の演出。気づいた人の頭の上に「！」が跳ねて出て、
    /// そこから光が左上の人数へ飛ぶ。光が着いたときに画面の人数が増える（精算は実際の人数を使う）。
    /// 画面の部品は再生時にここで作るので、シーンの UI を作り直さなくてよい。
    /// </summary>
    [DefaultExecutionOrder(200)]   // カメラが動いた後に、人の位置を画面に合わせる
    public class PromoEffects : MonoBehaviour
    {
        // ---- 調整 ----
        const int MaxMarks = 24, MaxLights = 24;      // 同時に出す数。超えた分は演出を省いて、すぐ数える
        const float MarkSeconds = 0.9f;
        const float LightDelay = 0.18f, LightSeconds = 0.55f;
        const float MarkBig = 50f, MarkSmall = 24f;   // 「！」の大きさ（近い人・遠い人。1920×1080 の画面で）
        const float MarkFullDistance = 14f;           // カメラからこの距離までは大きいまま
        const float LightSize = 46f;

        class Item
        {
            public Image image;
            public Vector3 world;
            public Vector2 from;
            public float start, size;
            public bool busy, launched;
        }

        readonly List<Item> marks = new List<Item>(), lights = new List<Item>();
        RectTransform layer, target;
        Canvas canvas;
        Camera cam;
        Texture2D markTex, lightTex;
        Sprite markSprite, lightSprite;

        /// <summary>まだ人数の表示に着いていない光の数。</summary>
        public int Flying { get; private set; }
        /// <summary>最後に光が着いた時刻（数字を弾ませる）。</summary>
        public float LastArrive { get; private set; } = -10f;

        public static PromoEffects Create(RectTransform hud, RectTransform target, Camera cam)
        {
            GameObject go = new GameObject("PromoEffects", typeof(RectTransform));
            go.layer = hud.gameObject.layer;
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(hud, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.SetAsLastSibling();
            PromoEffects e = go.AddComponent<PromoEffects>();
            e.layer = rt;
            e.target = target;
            e.cam = cam;
            e.canvas = hud.GetComponentInParent<Canvas>();
            e.Prepare();
            return e;
        }

        void Prepare()
        {
            markTex = MarkTexture();
            lightTex = LightTexture();
            markSprite = Sprite.Create(markTex, new Rect(0, 0, markTex.width, markTex.height), new Vector2(0.5f, 0.5f));
            lightSprite = Sprite.Create(lightTex, new Rect(0, 0, lightTex.width, lightTex.height), new Vector2(0.5f, 0.5f));
            for (int i = 0; i < MaxMarks; i++) marks.Add(NewItem("Mark", markSprite));
            for (int i = 0; i < MaxLights; i++) lights.Add(NewItem("Light", lightSprite));   // 光は「！」の手前
        }

        Item NewItem(string name, Sprite sprite)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.layer = gameObject.layer;
            go.transform.SetParent(layer, false);
            Image img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            go.SetActive(false);
            return new Item { image = img };
        }

        void OnDestroy()
        {
            Destroy(markSprite);
            Destroy(lightSprite);
            Destroy(markTex);
            Destroy(lightTex);
        }

        /// <summary>1 人（1 台）に見てもらえた。head は頭の上の位置。</summary>
        public void Play(Vector3 head)
        {
            Vector2 p;
            if (!ToLayer(head, out p)) return;   // 画面の外の人は、演出なしですぐ数える
            Item mark = Free(marks), light = Free(lights);
            float dist = Vector3.Distance(cam.transform.position, head);
            if (mark != null) Begin(mark, head, Mathf.Clamp(MarkBig * MarkFullDistance / Mathf.Max(1f, dist), MarkSmall, MarkBig));
            if (light != null)
            {
                Begin(light, head, LightSize);
                Flying++;
            }
        }

        static Item Free(List<Item> list)
        {
            foreach (Item i in list) if (!i.busy) return i;
            return null;
        }

        static void Begin(Item i, Vector3 world, float size)
        {
            i.busy = true;
            i.launched = false;
            i.world = world;
            i.size = size;
            i.start = Time.time;
        }

        static void End(Item i)
        {
            i.busy = false;
            i.image.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            foreach (Item m in marks) if (m.busy) MoveMark(m);
            Vector2 goal = layer.InverseTransformPoint(target.TransformPoint(target.rect.center));
            foreach (Item l in lights) if (l.busy) MoveLight(l, goal);
        }

        void MoveMark(Item m)
        {
            float t = (Time.time - m.start) / MarkSeconds;
            Vector2 p;
            if (t >= 1f || !ToLayer(m.world, out p)) { End(m); return; }
            // 大きめに跳ねて出て、少し浮きながら消える
            float scale = t < 0.15f ? Mathf.Lerp(0.3f, 1.3f, t / 0.15f) : Mathf.Lerp(1.3f, 1f, (t - 0.15f) / 0.12f);
            float alpha = Mathf.Clamp01((1f - t) / 0.3f);
            Put(m, p + Vector2.up * (m.size * (0.5f + 0.5f * t)), m.size * scale, alpha);
        }

        void MoveLight(Item l, Vector2 goal)
        {
            float t = (Time.time - l.start - LightDelay) / LightSeconds;
            if (t < 0f) return;
            if (!l.launched)
            {
                l.launched = true;
                if (!ToLayer(l.world, out l.from)) t = 1f;   // 飛び出す前に画面の外へ出た
            }
            if (t >= 1f)
            {
                End(l);
                Flying--;
                LastArrive = Time.time;
                return;
            }
            // ゆっくり出て、吸い込まれるように速くなる。上へふくらむ弧を描く
            float k = t * t * (1.6f - 0.6f * t);
            Vector2 mid = (l.from + goal) * 0.5f + Vector2.up * 120f;
            Vector2 p = Vector2.Lerp(Vector2.Lerp(l.from, mid, k), Vector2.Lerp(mid, goal, k), k);
            Put(l, p, l.size * Mathf.Lerp(1.15f, 0.7f, t), Mathf.Clamp01(t / 0.1f));
        }

        static void Put(Item i, Vector2 pos, float size, float alpha)
        {
            if (!i.image.gameObject.activeSelf) i.image.gameObject.SetActive(true);
            i.image.rectTransform.localPosition = pos;
            i.image.rectTransform.sizeDelta = new Vector2(size, size);
            i.image.color = new Color(1f, 1f, 1f, alpha);
        }

        /// <summary>世界の位置を、画面の部品の位置に直す。カメラの後ろ・画面の外なら false。</summary>
        bool ToLayer(Vector3 world, out Vector2 local)
        {
            local = Vector2.zero;
            Vector3 v = cam.WorldToViewportPoint(world);
            if (v.z < 0.5f || v.x < 0f || v.x > 1f || v.y < 0f || v.y > 1f) return false;
            Rect r = layer.rect;
            local = new Vector2(Mathf.Lerp(r.xMin, r.xMax, v.x), Mathf.Lerp(r.yMin, r.yMax, v.y));
            return true;
        }

        // =====================================================================
        // 絵
        // =====================================================================
        /// <summary>黄色い丸に「！」。</summary>
        static Texture2D MarkTexture()
        {
            Color yellow = new Color(1f, 0.8f, 0.25f), dark = new Color(0.3f, 0.15f, 0.02f);
            return Paint(64, (x, y) =>
            {
                float edge = Mathf.Clamp01((0.94f - Mathf.Sqrt(x * x + y * y)) * 32f);
                // 縦の棒（下ほど細い）と、下の点
                float bar = y > -0.12f && y < 0.6f ? 0.1f + 0.06f * (y + 0.12f) / 0.72f - Mathf.Abs(x) : -1f;
                float dot = 0.13f - Mathf.Sqrt(x * x + (y + 0.42f) * (y + 0.42f));
                Color c = Color.Lerp(yellow, dark, Mathf.Clamp01(Mathf.Max(bar, dot) * 32f + 0.5f));
                c.a = edge;
                return c;
            });
        }

        /// <summary>中心が白く、まわりが橙ににじむ光。</summary>
        static Texture2D LightTexture()
        {
            return Paint(48, (x, y) =>
            {
                float d = Mathf.Sqrt(x * x + y * y);
                Color c = Color.Lerp(new Color(1f, 0.98f, 0.85f), new Color(1f, 0.62f, 0.15f), Mathf.InverseLerp(0.25f, 0.6f, d));
                c.a = Mathf.Pow(Mathf.Clamp01(1f - Mathf.InverseLerp(0.3f, 1f, d)), 1.6f);
                return c;
            });
        }

        static Texture2D Paint(int size, System.Func<float, float, Color> at)
        {
            Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    t.SetPixel(x, y, at((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f));
            t.Apply();
            return t;
        }
    }
}
