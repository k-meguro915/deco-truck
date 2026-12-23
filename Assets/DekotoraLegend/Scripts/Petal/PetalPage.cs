using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using Button = UnityEngine.UI.Button;
using Navigation = UnityEngine.UI.Navigation;
using RawImage = UnityEngine.UI.RawImage;
using Text = UnityEngine.UI.Text;

namespace DekotoraLegend
{
    /// <summary>
    /// 結果の画面の、雑誌の誌面。大きな 1 枚と、下に並ぶ小さな写真。
    /// 小さな写真を選ぶ（マウスを乗せる・左右キー・ゲームパッド）と、大きな 1 枚が入れ替わる。
    /// </summary>
    public class PetalPage : MonoBehaviour
    {
        public Text placementText;      // 掲載のされ方（右上）
        public RawImage mainPhoto;
        public Text headlineText;
        public Text captionText;
        public Button[] thumbs = new Button[0];
        public RawImage[] thumbPhotos = new RawImage[0];
        public Text[] thumbLabels = new Text[0];

        static readonly Color Blank = new Color(0.2f, 0.19f, 0.22f);

        IReadOnlyList<PetalShot> shots;

        /// <summary>写真を並べて、いちばん最後に撮れた 1 枚を大きく出す。back は「車庫へ戻る」。</summary>
        public void Show(IReadOnlyList<PetalShot> list, string placement, string headline, Button back)
        {
            shots = list;
            if (placementText != null) placementText.text = placement;
            if (headlineText != null) headlineText.text = headline;
            int first = -1;
            List<Button> order = new List<Button>();
            for (int i = 0; i < thumbs.Length; i++)
            {
                PetalShot s = i < shots.Count ? shots[i] : null;
                bool taken = s != null && s.Taken;
                thumbs[i].gameObject.SetActive(s != null);
                thumbs[i].interactable = taken;
                Put(thumbPhotos[i], taken ? s.texture : null);
                if (s != null) thumbLabels[i].text = s.place;
                if (!taken) continue;
                first = i;
                order.Add(thumbs[i]);
                PetalThumb t = thumbs[i].GetComponent<PetalThumb>();
                if (t == null) t = thumbs[i].gameObject.AddComponent<PetalThumb>();
                int index = i;
                t.Chosen = () => Enlarge(index);
            }
            if (back != null) order.Add(back);
            for (int i = 0; i < order.Count; i++)
            {
                Navigation n = new Navigation { mode = Navigation.Mode.Explicit };
                n.selectOnLeft = i > 0 ? order[i - 1] : null;
                n.selectOnRight = i < order.Count - 1 ? order[i + 1] : null;
                if (back != null && order[i] != back) n.selectOnDown = back;
                else if (i > 0) n.selectOnUp = order[i - 1];
                order[i].navigation = n;
            }
            Enlarge(first);
            // はじめは写真を選んでおく（続けてボタンを押しても、見る前に閉じないように）
            if (EventSystem.current != null && order.Count > 0)
                EventSystem.current.SetSelectedGameObject((first >= 0 ? thumbs[first] : order[0]).gameObject);
        }

        void Enlarge(int index)
        {
            PetalShot s = index >= 0 ? shots[index] : null;
            Put(mainPhoto, s != null ? s.texture : null);
            if (captionText != null)
                captionText.text = s == null ? "写真は、次の夜に"
                    : s.place + "　" + s.kmh.ToString("F0") + "km/h　ここまでに舞った花びら " + s.petals.ToString("N0") + "枚";
        }

        static void Put(RawImage image, Texture texture)
        {
            if (image == null) return;
            image.texture = texture;
            image.color = texture != null ? Color.white : Blank;
        }
    }

    /// <summary>小さな写真：選ばれたら知らせる。マウスは、乗せただけで選ぶ（再生時に PetalPage が付ける）。</summary>
    public class PetalThumb : MonoBehaviour, ISelectHandler, IPointerEnterHandler
    {
        public System.Action Chosen;

        public void OnSelect(BaseEventData e) { if (Chosen != null) Chosen(); }

        public void OnPointerEnter(PointerEventData e)
        {
            if (Chosen != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(gameObject);
        }
    }
}
