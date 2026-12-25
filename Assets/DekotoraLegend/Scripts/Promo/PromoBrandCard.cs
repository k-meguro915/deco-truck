using UnityEngine;
using Text = UnityEngine.UI.Text;

namespace DekotoraLegend
{
    /// <summary>
    /// 宣伝走行の左上のカード：依頼主のブランドの名前・宣伝文句・マークと、目標の 3 段階。色は依頼のブランドに合わせて変わる。
    /// 人数・次の目標・帯・注目度の文字は PromoHud が持つ。組み立ては PromoSceneBuilder.BuildCount。
    /// </summary>
    public class PromoBrandCard : MonoBehaviour
    {
        [Header("ブランドの色で塗るところ・地")]
        public UnityEngine.UI.Graphic[] tinted;
        public UnityEngine.UI.Graphic paper;

        [Header("ブランド")]
        public BrandIcon logo;
        public Text nameText;
        public Text sloganText;

        [Header("目標の 3 段階（帯の上の印）")]
        public BrandIcon[] rankIcons;
        public Text[] rankTexts;

        public static readonly Color Ink = new Color(0.09f, 0.09f, 0.11f), SubInk = new Color(0.27f, 0.27f, 0.3f);
        static readonly Color Off = new Color(0.6f, 0.6f, 0.66f);

        BrandData brand;
        int shownRank = -1;
        float rankAt = -10f;   // 段階が上がった時刻（印を弾ませる）

        /// <summary>ブランドの色（文字に色を付けるとき用）。</summary>
        public string ColorTag { get { return "<color=#" + ColorUtility.ToHtmlStringRGB(brand != null ? brand.color : Ink) + ">"; } }

        /// <summary>依頼のブランドの見た目にする。</summary>
        public void Begin(BrandData b)
        {
            brand = b;
            shownRank = -1;
            foreach (UnityEngine.UI.Graphic g in tinted) g.color = b.color;
            paper.color = b.paper;
            nameText.text = b.displayName;
            sloganText.text = b.slogan;
            logo.SetBrand(b);
            logo.Paint(Color.white, Color.white, b.color);
            foreach (BrandIcon i in rankIcons) i.SetBrand(b);
        }

        /// <summary>届いた段階の印に色が付き、付いたときに少し弾む。</summary>
        public void Show(int goal, int rank)
        {
            if (brand == null) return;
            bool changed = rank != shownRank;
            if (changed && shownRank >= 0) rankAt = Time.time;
            shownRank = rank;
            float top = PromoRules.Goal(goal, PromoRules.MaxRank);
            for (int i = 0; i < rankIcons.Length; i++)
            {
                bool on = rank > i;
                float pop = rank == i + 1 ? Mathf.Clamp01(1f - (Time.time - rankAt) / 0.45f) : 0f;
                RectTransform rt = rankIcons[i].rectTransform;
                rt.localScale = Vector3.one * (1f + 0.5f * pop);
                if (!changed) continue;
                int need = PromoRules.Goal(goal, i + 1);
                rt.anchorMin = rt.anchorMax = new Vector2(need / top, 0.5f);
                rankIcons[i].Paint(on ? brand.color : Color.white, on ? brand.color : Off, on ? Color.white : Off);
                rankTexts[i].text = PromoRules.RankName(i + 1) + " " + need;
                rankTexts[i].color = on ? Ink : SubInk;
                RectTransform label = rankTexts[i].rectTransform;
                label.anchorMin = label.anchorMax = new Vector2(need / top, 0.5f);
            }
        }
    }
}
