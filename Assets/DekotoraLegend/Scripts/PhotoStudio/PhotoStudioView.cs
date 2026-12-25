using System.Collections.Generic;
using UnityEngine;
using Text = UnityEngine.UI.Text;
using Button = UnityEngine.UI.Button;
using Slider = UnityEngine.UI.Slider;

namespace DekotoraLegend
{
    /// <summary>撮影スタジオで、どの場面でも変えられるもの（画面の行もこの順に並ぶ）。場所ごとの演出は IPhotoEffect。</summary>
    public enum StudioValue { Glow, Blur, Bright, Flash, Zoom, Roll }

    /// <summary>
    /// 撮影スタジオの画面の部品（右：演出の調整、下：時間・瞬間・角度、中央：切り取る枠）。動きは PhotoStudio。
    /// プレハブ Resources/UI/PhotoStudio を、開くときに読み込んで出す（どのシーンにも置いておかなくてよい）。組み立ては PhotoStudioBuilder。
    /// </summary>
    public class PhotoStudioView : MonoBehaviour
    {
        public const string ResourcePath = "UI/PhotoStudio";

        [System.Serializable]
        public class Row
        {
            public GameObject root;
            public Text label;
            public Slider slider;
            public Text value;
        }

        /// <summary>調整する値の名前・範囲・はじめの値。</summary>
        public struct Spec
        {
            public string name;
            public float min, max, start;
            public Spec(string name, float min, float max, float start) { this.name = name; this.min = min; this.max = max; this.start = start; }
        }

        /// <summary>StudioValue の順。</summary>
        public static readonly Spec[] Specs =
        {
            new Spec("光のにじみ", 0f, 1.5f, 0.2f),
            new Spec("背景のぼかし", 0f, 1f, 0f),
            new Spec("明るさ", -2f, 2f, 0f),
            new Spec("車を照らす光", 0f, 3f, 1f),
            new Spec("画角", 12f, 75f, 40f),
            new Spec("傾き", -25f, 25f, 0f),
        };

        [Tooltip("画面をまとめて隠す（撮るとき・Tab）")]
        public CanvasGroup group;

        [Header("時間")]
        public Slider time;
        public Text timeText;
        public Button play, back, forward;
        public Text playText;

        [Header("瞬間と角度（瞬間のボタンは、ひな形を写して並べる）")]
        public GameObject momentRow;
        public Button momentTemplate;
        public Button[] angles;

        [Header("演出の調整（rows は StudioValue の順。場所ごとの演出の行は、ひな形を写して並べる）")]
        public Row effectTemplate;
        public Row[] rows;
        public Button lights, daytime, frame, reset;
        public Text lightsText, daytimeText, frameText;

        [Header("保存と、その後")]
        public Button save, retry, leave;
        public Text retryText, leaveText;
        public GameObject savedBox;
        public UnityEngine.UI.RawImage savedPhoto;
        public UnityEngine.UI.AspectRatioFitter savedFitter;
        public Text savedText;

        [Header("お知らせ")]
        public GameObject messageBox;
        public Text messageText;

        [Header("切り取る枠の外（画面の枠と一緒に隠れる）")]
        public RectTransform maskA;
        public RectTransform maskB;

        /// <summary>プレハブがあるか（無ければ、撮影スタジオは開けない）。</summary>
        public static bool Exists { get { return Resources.Load<PhotoStudioView>(ResourcePath) != null; } }

        public static PhotoStudioView Create(Transform parent)
        {
            PhotoStudioView prefab = Resources.Load<PhotoStudioView>(ResourcePath);
            if (prefab == null) return null;
            PhotoStudioView v = Instantiate(prefab, parent);
            v.savedBox.SetActive(false);
            v.messageBox.SetActive(false);
            if (v.GetComponent<UiBaked>() == null) UiTheme.ApplyTo(v.gameObject);   // デザインを書き込む前のプレハブ
            return v;
        }

        /// <summary>場所ごとの演出の行を足す。</summary>
        public Row AddEffectRow()
        {
            Transform t = Copy(effectTemplate.root);
            return new Row
            {
                root = t.gameObject,
                label = t.Find(effectTemplate.label.name).GetComponent<Text>(),
                slider = t.Find(effectTemplate.slider.name).GetComponent<Slider>(),
                value = t.Find(effectTemplate.value.name).GetComponent<Text>(),
            };
        }

        /// <summary>おすすめの瞬間のボタンを足す。</summary>
        public Button AddMoment(string text)
        {
            Button b = Copy(momentTemplate.gameObject).GetComponent<Button>();
            b.transform.Find("Label").GetComponent<Text>().text = text;
            return b;
        }

        /// <summary>ひな形を写して、ひな形のすぐ前（＝足した順）に並べる。</summary>
        static Transform Copy(GameObject template)
        {
            GameObject go = Instantiate(template, template.transform.parent);
            go.transform.SetSiblingIndex(template.transform.GetSiblingIndex());
            go.SetActive(true);
            UiTheme.ApplyTo(go);
            return go.transform;
        }

        /// <summary>切り取る形（横 ÷ 縦。0 なら画面そのまま）に合わせて、外側を暗くする。</summary>
        public void ShowFrame(float aspect)
        {
            if (maskA == null || maskB == null) return;
            float screen = (float)Screen.width / Mathf.Max(1, Screen.height);
            bool cut = aspect > 0f && Mathf.Abs(aspect - screen) > 0.01f;
            maskA.gameObject.SetActive(cut);
            maskB.gameObject.SetActive(cut);
            if (!cut) return;
            if (aspect < screen)
            {
                float side = (1f - aspect / screen) * 0.5f;
                Fill(maskA, 0f, 0f, side, 1f);
                Fill(maskB, 1f - side, 0f, 1f, 1f);
            }
            else
            {
                float side = (1f - screen / aspect) * 0.5f;
                Fill(maskA, 0f, 0f, 1f, side);
                Fill(maskB, 0f, 1f - side, 1f, 1f);
            }
        }

        static void Fill(RectTransform rt, float x0, float y0, float x1, float y1)
        {
            rt.anchorMin = new Vector2(x0, y0);
            rt.anchorMax = new Vector2(x1, y1);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
