using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 交通の顔ぶれ（データアセット）。どの車種・どの性格の車が、どのくらいの割合で出てくるか、交通量、車の色。
    /// エリアごとに作れる（Resources/Traffic/Profiles/＜エリアの ID＞）。無いエリアは default を使う。
    /// </summary>
    [CreateAssetMenu(menuName = "DekotoraLegend/Traffic/Traffic Profile", fileName = "TrafficProfile")]
    public class TrafficProfile : ScriptableObject
    {
        [System.Serializable]
        public class CategoryWeight
        {
            public VehicleCategory category;
            [Min(0f)] public float weight = 1f;
        }

        [System.Serializable]
        public class PersonalityWeight
        {
            public DriverPersonality personality;
            [Min(0f)] public float weight = 1f;
        }

        [Tooltip("ID（エリアの ID と同じにすると、そのエリアで使われる）")]
        public string id = "default";
        [Tooltip("表示名")]
        public string displayName = "標準";

        [Header("顔ぶれ")]
        [Tooltip("車種の出やすさ。空なら全部の車種が同じ割合")]
        public List<CategoryWeight> categories = new List<CategoryWeight>();
        [Tooltip("性格の出やすさ。空なら全部の性格が同じ割合")]
        public List<PersonalityWeight> personalities = new List<PersonalityWeight>();

        [Header("量と色")]
        [Tooltip("交通量（車の数への倍率）")]
        [Min(0f)] public float densityMul = 1f;
        [Tooltip("車の色。車種に決まった色（タクシー・バスなど）があれば、そちらを使う")]
        public Color[] paintColors = new Color[0];

        /// <summary>重みに従って車種を選ぶ（無ければ補正なし）。</summary>
        public VehicleCategory PickCategory(System.Random rng)
        {
            float total = 0f;
            foreach (CategoryWeight c in categories) if (c.category != null) total += c.weight;
            if (total > 0f)
            {
                float r = (float)rng.NextDouble() * total;
                foreach (CategoryWeight c in categories)
                {
                    if (c.category == null) continue;
                    r -= c.weight;
                    if (r < 0f) return c.category;
                }
            }
            IReadOnlyList<VehicleCategory> all = TrafficCatalog.Categories;
            return all.Count > 0 ? all[rng.Next(all.Count)] : TrafficCatalog.NeutralCategory;
        }

        /// <summary>重みに従って性格を選ぶ（無ければ補正なし）。</summary>
        public DriverPersonality PickPersonality(System.Random rng)
        {
            float total = 0f;
            foreach (PersonalityWeight p in personalities) if (p.personality != null) total += p.weight;
            if (total > 0f)
            {
                float r = (float)rng.NextDouble() * total;
                foreach (PersonalityWeight p in personalities)
                {
                    if (p.personality == null) continue;
                    r -= p.weight;
                    if (r < 0f) return p.personality;
                }
            }
            IReadOnlyList<DriverPersonality> all = TrafficCatalog.Personalities;
            return all.Count > 0 ? all[rng.Next(all.Count)] : TrafficCatalog.NeutralPersonality;
        }

        static readonly Color[] FallbackPaint =
        {
            new Color(0.85f, 0.85f, 0.88f), new Color(0.1f, 0.1f, 0.12f), new Color(0.55f, 0.08f, 0.08f),
            new Color(0.12f, 0.2f, 0.45f), new Color(0.6f, 0.6f, 0.62f), new Color(0.9f, 0.75f, 0.2f)
        };

        /// <summary>車の色を選ぶ。車種に決まった色があればその中から。</summary>
        public Color PickColor(VehicleCategory category, System.Random rng)
        {
            Color[] set = category != null && category.paintColors != null && category.paintColors.Length > 0 ? category.paintColors
                : paintColors != null && paintColors.Length > 0 ? paintColors : FallbackPaint;
            return set[rng.Next(set.Length)];
        }

        /// <summary>車種のモデル名を選ぶ（車種にモデルが無ければ Car_Sedan）。</summary>
        public static string PickModel(VehicleCategory category, System.Random rng)
        {
            if (category == null || category.models == null || category.models.Length == 0) return "Car_Sedan";
            return category.models[rng.Next(category.models.Length)];
        }
    }
}
