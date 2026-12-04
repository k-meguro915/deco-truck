using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 街灯の色（ナトリウム灯のオレンジ、LED の白など）。環境プリセットの streetLightColor・streetLightTint から決まり、
    /// EnvironmentApplier がかけるたびに Publish で今の値になる。街灯の光と、光る頭の材質に混ぜる（看板・窓は触らない）。
    /// 読む側：CityLights（走行の街）、ShopSpot（ショップの場所）、HighwayStreamer（高速道路の照明）。
    /// 街灯かどうかは名前で見分ける（自分か親の名前に「Lamp」が入っている：LampHead・TownLampLight・StreetLamp など）。
    /// </summary>
    public static class StreetLight
    {
        /// <summary>確かめ用に、プリセットの色の代わりに使う色（EnvironmentDebugKeys が切り替える）。</summary>
        public enum Override { None, AsBuilt, Sodium, Led }
        public static readonly string[] OverrideNames = { "プリセットどおり", "作ったときの色", "ナトリウム灯", "LED" };

        public static readonly Color Sodium = new Color(1f, 0.52f, 0.16f);
        public static readonly Color Led = new Color(0.88f, 0.94f, 1f);

        public static Override DebugOverride = Override.None;

        /// <summary>混ぜる色（明るさは 1 にそろえた色）。</summary>
        public static Color TintColor { get; private set; } = Color.white;
        /// <summary>混ぜる量（0：作ったときの色のまま、1：TintColor にする）。</summary>
        public static float Amount { get; private set; }

        public static void Publish(EnvironmentPreset p)
        {
            Color c = p != null ? p.streetLightColor : Color.white;
            float a = p != null ? p.streetLightTint : 0f;
            switch (DebugOverride)
            {
                case Override.AsBuilt: a = 0f; break;
                case Override.Sodium: c = Sodium; a = 1f; break;
                case Override.Led: c = Led; a = 1f; break;
            }
            float m = Mathf.Max(c.maxColorComponent, 1e-4f);
            TintColor = new Color(c.r / m, c.g / m, c.b / m, 1f);
            Amount = Mathf.Clamp01(a);
        }

        /// <summary>光の色（ライトの color）に街灯の色を混ぜる。</summary>
        public static Color TintLight(Color built)
        {
            return Color.Lerp(built, TintColor, Amount);
        }

        /// <summary>光る材質の色（HDR）に街灯の色を混ぜる（明るさは元のまま）。</summary>
        public static Color TintEmission(Color built)
        {
            Color t = TintColor * built.maxColorComponent;
            Color c = Color.Lerp(built, t, Amount);
            c.a = built.a;
            return c;
        }

        /// <summary>街灯の部品か（自分か、2つ上までの親の名前に「Lamp」が入っている）。</summary>
        public static bool IsLamp(Transform t)
        {
            for (int i = 0; i < 3 && t != null; i++, t = t.parent)
                if (t.name.IndexOf("Lamp", System.StringComparison.Ordinal) >= 0) return true;
            return false;
        }
    }
}
