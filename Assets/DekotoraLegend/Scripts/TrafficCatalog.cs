using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 車種カテゴリと運転手の性格の一覧。Resources/Traffic/Categories・Personalities のアセットを全部読む。
    /// アセットが無いときは、補正なし（倍率がすべて 1）のものを使う。
    /// </summary>
    public static class TrafficCatalog
    {
        public const string CategoryFolder = "Traffic/Categories";
        public const string PersonalityFolder = "Traffic/Personalities";
        public const string ProfileFolder = "Traffic/Profiles";
        public const string DefaultProfileId = "default";

        static VehicleCategory[] categories;
        static DriverPersonality[] personalities;
        static Dictionary<string, VehicleCategory> byModel;
        static VehicleCategory neutralCategory;
        static DriverPersonality neutralPersonality;
        static float totalWeight;

        /// <summary>補正なしの車種カテゴリ（アセットに無いモデルの車に使う）。</summary>
        public static VehicleCategory NeutralCategory
        {
            get
            {
                if (neutralCategory == null)
                {
                    neutralCategory = ScriptableObject.CreateInstance<VehicleCategory>();
                    neutralCategory.name = "Neutral";
                    neutralCategory.hideFlags = HideFlags.DontSave;
                }
                return neutralCategory;
            }
        }

        /// <summary>補正なしの性格。</summary>
        public static DriverPersonality NeutralPersonality
        {
            get
            {
                if (neutralPersonality == null)
                {
                    neutralPersonality = ScriptableObject.CreateInstance<DriverPersonality>();
                    neutralPersonality.name = "Neutral";
                    neutralPersonality.hideFlags = HideFlags.DontSave;
                }
                return neutralPersonality;
            }
        }

        public static IReadOnlyList<VehicleCategory> Categories { get { Ensure(); return categories; } }
        public static IReadOnlyList<DriverPersonality> Personalities { get { Ensure(); return personalities; } }

        static void Ensure()
        {
            if (categories != null) return;
            categories = Resources.LoadAll<VehicleCategory>(CategoryFolder);
            personalities = Resources.LoadAll<DriverPersonality>(PersonalityFolder);
            System.Array.Sort(personalities, (a, b) => string.CompareOrdinal(a.id, b.id));   // 並びを固定して、同じ車には同じ性格が付くように
            byModel = new Dictionary<string, VehicleCategory>();
            foreach (VehicleCategory c in categories)
                if (c.models != null)
                    foreach (string m in c.models)
                        if (!string.IsNullOrEmpty(m)) byModel[m] = c;
            totalWeight = 0f;
            foreach (DriverPersonality p in personalities) totalWeight += Mathf.Max(0f, p.weight);
        }

        static Dictionary<string, TrafficProfile> profiles;
        static TrafficProfile builtinProfile;

        /// <summary>
        /// エリアの交通の顔ぶれ。Resources/Traffic/Profiles の、ID がエリアの ID と同じもの。
        /// 無ければ default、それも無ければ全部の車種・性格が同じ割合のもの。
        /// </summary>
        public static TrafficProfile Profile(string areaId = null)
        {
            if (profiles == null)
            {
                profiles = new Dictionary<string, TrafficProfile>();
                foreach (TrafficProfile p in Resources.LoadAll<TrafficProfile>(ProfileFolder))
                    if (!string.IsNullOrEmpty(p.id)) profiles[p.id] = p;
            }
            TrafficProfile found;
            if (!string.IsNullOrEmpty(areaId) && profiles.TryGetValue(areaId, out found)) return found;
            if (profiles.TryGetValue(DefaultProfileId, out found)) return found;
            if (builtinProfile == null)
            {
                builtinProfile = ScriptableObject.CreateInstance<TrafficProfile>();
                builtinProfile.name = "Builtin";
                builtinProfile.hideFlags = HideFlags.DontSave;
            }
            return builtinProfile;
        }

        /// <summary>モデル名から車種カテゴリを引く（無ければ補正なし）。</summary>
        public static VehicleCategory CategoryFor(string model)
        {
            Ensure();
            VehicleCategory c;
            return model != null && byModel.TryGetValue(model, out c) ? c : NeutralCategory;
        }

        /// <summary>ID の性格（無ければ null）。</summary>
        public static DriverPersonality Personality(string id)
        {
            Ensure();
            foreach (DriverPersonality p in personalities) if (p.id == id) return p;
            return null;
        }

        /// <summary>重みに従って性格を選ぶ。seed が同じなら同じ性格になる。</summary>
        public static DriverPersonality PickPersonality(int seed)
        {
            Ensure();
            if (personalities.Length == 0 || totalWeight <= 0f) return NeutralPersonality;
            float r = (float)new System.Random(seed).NextDouble() * totalWeight;
            foreach (DriverPersonality p in personalities)
            {
                r -= Mathf.Max(0f, p.weight);
                if (r < 0f) return p;
            }
            return personalities[personalities.Length - 1];
        }

        /// <summary>文字列から、実行のたびに変わらない数を作る（車の名前から性格を決めるのに使う）。</summary>
        public static int StableHash(string s)
        {
            unchecked
            {
                int h = (int)2166136261;
                if (s != null) foreach (char ch in s) h = (h ^ ch) * 16777619;
                return h;
            }
        }
    }
}
