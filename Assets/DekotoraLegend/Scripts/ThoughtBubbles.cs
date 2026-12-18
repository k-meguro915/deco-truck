using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 一般車の思考吹き出しが出るきっかけ。どれもプレイヤーのトラックが関わるときだけ起こる（NPC どうしでは出ない）。
    /// アセットには番号で保存されるので、並びを変えないこと（足すときは後ろへ）。
    /// </summary>
    public enum ThoughtTrigger
    {
        /// <summary>トラックを見た（近づいてきた）。</summary>
        SawTruck = 0,
        /// <summary>トラックに道を譲る（車線を変える・速さを落とす）。</summary>
        YieldToTruck = 1,
        /// <summary>前の遅いトラックを追い越すために車線を変える。</summary>
        OvertakeTruck = 2,
        /// <summary>危ない：トラックに割り込まれた。</summary>
        TruckCutIn = 3,
        /// <summary>危ない：トラックに後ろから詰められた。</summary>
        TruckTailgate = 4,
        /// <summary>危ない：前のトラックのせいで急ブレーキを踏んだ。</summary>
        TruckBrake = 5,
        /// <summary>トラックにぶつけられた。</summary>
        TruckContact = 6,
    }

    /// <summary>きっかけひとつぶんのセリフと、出し方（性格のデータアセットに入れる）。</summary>
    [System.Serializable]
    public class ThoughtLines
    {
        public ThoughtTrigger trigger;
        [Range(0f, 1f), Tooltip("きっかけが起きたときに吹き出しを出す確率")]
        public float chance = 0.5f;
        [Min(0f), Tooltip("きっかけから吹き出しが出るまで（秒）。気づくのが遅い性格は長め")]
        public float delay = 0.3f;
        [Min(0.5f), Tooltip("吹き出しを出しておく時間（秒）")]
        public float duration = 3f;
        [Min(0f), Tooltip("同じ車が、同じきっかけで次に吹き出しを出せるまで（秒）")]
        public float cooldown = 20f;
        [TextArea(1, 3), Tooltip("セリフ（この中から 1 つ選ぶ）")]
        public string[] lines = new string[0];
    }

    /// <summary>
    /// 一般車の頭上に出す思考吹き出し（画面に描く）。車は TrafficCar.ThinkAbout から頼む。
    /// 同時に出す数・続けて出す間・見える距離をここでしぼって、画面が吹き出しだらけにならないようにする。
    /// </summary>
    public class ThoughtBubbles : MonoBehaviour
    {
        /// <summary>true の間は描かない（撮影モード・走っていない場面など）。走る場面が入れる。</summary>
        public static System.Func<bool> Hidden;
        /// <summary>カメラからこれより遠い車の吹き出しは描かない（m）。</summary>
        public static float MaxDistance = 90f;
        /// <summary>同時に出す吹き出しの数。</summary>
        public static int MaxShown = 3;
        /// <summary>吹き出しが出る間隔のいちばん短いもの（秒）。続けて出るときは、ずらして出す。</summary>
        public static float MinInterval = 1.0f;

        class Bubble
        {
            public TrafficCar car;
            public string text;
            public Color tint;
            public float showAt, hideAt;
            public int fontSize;        // 文字の大きさ（ピクセル）。ちらつかないよう、ときどきだけ変える
            public float nextResize;
        }

        static ThoughtBubbles instance;
        readonly List<Bubble> bubbles = new List<Bubble>();
        float lastShowAt = -100f;

        GUIStyle style;
        Texture2D roundTex, dotTex;

        /// <summary>車 car の吹き出しを出す。その車がもう吹き出しを出しているか、数がいっぱいなら出さずに false。</summary>
        public static bool Show(TrafficCar car, string text, float delay, float duration, Color tint)
        {
            if (car == null || string.IsNullOrEmpty(text)) return false;
            if (instance == null)
            {
                GameObject go = new GameObject("ThoughtBubbles");
                instance = go.AddComponent<ThoughtBubbles>();
            }
            return instance.Add(car, text, delay, duration, tint);
        }

        /// <summary>出ている吹き出しを全部消す。</summary>
        public static void ClearAll()
        {
            if (instance != null) instance.bubbles.Clear();
        }

        bool Add(TrafficCar car, string text, float delay, float duration, Color tint)
        {
            foreach (Bubble b in bubbles) if (b.car == car) return false;
            if (bubbles.Count >= MaxShown) return false;
            float at = Mathf.Max(Time.time + delay, lastShowAt + MinInterval);
            if (at - Time.time > delay + 3f) return false;   // 順番待ちが長すぎるなら、もう言わない
            lastShowAt = at;
            bubbles.Add(new Bubble { car = car, text = text, tint = tint, showAt = at, hideAt = at + duration });
            return true;
        }

        void Update()
        {
            float t = Time.time;
            for (int i = bubbles.Count - 1; i >= 0; i--)
            {
                Bubble b = bubbles[i];
                if (b.car == null || !b.car.gameObject.activeInHierarchy || t > b.hideAt) bubbles.RemoveAt(i);
            }
        }

        void EnsureStyle()
        {
            if (style != null) return;
            Font font = Font.CreateDynamicFontFromOSFont(
                new[] { "Yu Gothic UI", "Meiryo UI", "Meiryo", "MS Gothic", "Hiragino Sans", "Noto Sans CJK JP" }, 22);
            roundTex = MakeRound(32, 13f);
            dotTex = MakeRound(16, 8f);
            style = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
                padding = new RectOffset(16, 16, 9, 9),
                border = new RectOffset(13, 13, 13, 13),
            };
            style.normal.background = roundTex;
            style.normal.textColor = new Color(0.12f, 0.12f, 0.15f);
        }

        /// <summary>角の丸い白い四角（または円）の絵。</summary>
        static Texture2D MakeRound(int size, float radius)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, radius, size - radius), cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(radius - dist + 0.5f)));
                }
            tex.Apply();
            return tex;
        }

        void OnGUI()
        {
            if (bubbles.Count == 0 || (Hidden != null && Hidden())) return;
            if (Event.current.type != EventType.Repaint) return;   // 描くだけ（入力は受けない）
            Camera cam = Camera.main;
            if (cam == null) return;
            EnsureStyle();
            // 画面のピクセルの座標でじかに描き、位置はピクセルに丸める。
            // 拡大の行列（GUI.matrix）を使うと、文字だけがピクセルに揃えられて枠とずれ、上下にガクガクする
            float uiScale = Mathf.Min(Screen.height / 1080f, Screen.width / 1760f);
            Color keepColor = GUI.color, keepBg = GUI.backgroundColor;
            float t = Time.time;

            foreach (Bubble b in bubbles)
            {
                if (t < b.showAt) continue;
                Vector3 sp = cam.WorldToScreenPoint(b.car.BubbleAnchor);
                if (sp.z <= 0.5f || sp.z > MaxDistance) continue;
                float alpha = Mathf.Clamp01((t - b.showAt) / 0.2f) * Mathf.Clamp01((b.hideAt - t) / 0.4f);

                // 遠い車ほど小さく。文字の大きさは整数で、0.3 秒に 1 回だけ変える
                float f = uiScale * Mathf.Lerp(1.05f, 0.7f, Mathf.InverseLerp(10f, MaxDistance, sp.z));
                int want = Mathf.Max(11, Mathf.RoundToInt(22f * f));
                if (b.fontSize == 0 || (t >= b.nextResize && want != b.fontSize))
                {
                    b.fontSize = want;
                    b.nextResize = t + 0.3f;
                }
                float k = b.fontSize / 22f;
                style.fontSize = b.fontSize;
                int padX = Mathf.RoundToInt(16f * k), padY = Mathf.RoundToInt(9f * k);
                style.padding = new RectOffset(padX, padX, padY, padY);

                GUIContent content = new GUIContent(b.text);
                float w = Mathf.Ceil(Mathf.Min(style.CalcSize(content).x, 340f * k));
                float h = Mathf.Ceil(style.CalcHeight(content, w));
                float ax = Mathf.Round(sp.x), ay = Mathf.Round(Screen.height - sp.y);
                float d1 = Mathf.Round(10f * k), d2 = Mathf.Round(16f * k), lift = Mathf.Round(34f * k), rim = Mathf.Max(2f, Mathf.Round(3f * k));

                // 思考の吹き出し：車から上へ、小さい丸 2 つでつなぐ。縁は性格の色
                Rect body = new Rect(Mathf.Round(ax - w * 0.5f), ay - lift - h, w, h);
                Color edge = b.tint;
                edge.a = alpha;
                GUI.color = edge;
                GUI.DrawTexture(new Rect(ax - Mathf.Round(d1 * 0.5f), ay - Mathf.Round(12f * k), d1, d1), dotTex);
                GUI.DrawTexture(new Rect(ax - Mathf.Round(d2 * 0.5f), ay - Mathf.Round(30f * k), d2, d2), dotTex);
                GUI.DrawTexture(new Rect(body.x - rim, body.y - rim, body.width + rim * 2f, body.height + rim * 2f), roundTex);
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GUI.backgroundColor = Color.Lerp(Color.white, b.tint, 0.12f);
                GUI.Label(body, content, style);
                GUI.backgroundColor = keepBg;
            }

            GUI.color = keepColor;
            GUI.backgroundColor = keepBg;
        }
    }
}
