using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// デコトラ外装の実写素材（Resources/TruckTex、ambientCG の CC0 素材から作成）。
    /// ・metal / metal_n：荷台・アルミのヘアライン（Metal009）
    /// ・rubber / rubber_n：タイヤ・ゴム（Rubber004）
    /// ・chrome_fp：メッキに所々付いた指紋（Fingerprints002）。アルファ = つや
    /// ・paint_coat：塗装のクリア層の洗車傷（Scratches001）。R = クリア層の量、G = クリア層のつや
    /// 外装の UV は TruckSurfaceUV の箱型の投影（1 = 1m）。素材が無いときは何もしない。
    /// </summary>
    public static class TruckTextures
    {
        static readonly Dictionary<string, Texture2D> texCache = new Dictionary<string, Texture2D>();
        static readonly Dictionary<Material, Material> chromeCache = new Dictionary<Material, Material>();

        static Texture2D Load(string name)
        {
            Texture2D t;
            if (texCache.TryGetValue(name, out t)) return t;
            t = Resources.Load<Texture2D>("TruckTex/" + name);
            if (t != null) t.anisoLevel = 8;
            texCache[name] = t;
            return t;
        }

        /// <summary>
        /// ヘアラインの金属・ゴムの実写素材を m に貼る（m は呼び出し側で複製したもの）。
        /// 色の画像は平均 0.8、つやの画像（アルファ）も平均 0.8 にそろえてあるので、その分を戻す。
        /// </summary>
        public static bool ApplyPhoto(Material m, InteriorSurfaces.Kind kind, float bump)
        {
            string n = kind == InteriorSurfaces.Kind.Brushed ? "metal" : kind == InteriorSurfaces.Kind.Rubber ? "rubber" : null;
            if (n == null || m == null || !m.HasProperty("_BaseMap")) return false;
            Texture2D a = Load(n), nm = Load(n + "_n");
            if (a == null || nm == null) return false;
            Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.color;
            c *= 1.25f; c.a = 1f;
            m.SetTexture("_BaseMap", a);
            m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", Mathf.Min(1f, m.GetFloat("_Smoothness") / 0.8f));
            if (m.HasProperty("_SmoothnessTextureChannel"))
            {
                m.SetFloat("_SmoothnessTextureChannel", 1f);
                m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            }
            if (m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", nm);
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", bump);
                m.EnableKeyword("_NORMALMAP");
            }
            // 金属は 1 枚 ≒ 67cm、ゴムは 1 枚 ≒ 25cm
            float tile = kind == InteriorSurfaces.Kind.Brushed ? 1.5f : 4f;
            m.mainTextureScale = new Vector2(tile, tile);
            return true;
        }

        /// <summary>メッキに指紋のくもりを足した複製を返す（元の材質は共有なので触らない）。</summary>
        public static Material Chrome(Material src)
        {
            if (src == null) return null;
            Material m;
            if (chromeCache.TryGetValue(src, out m) && m != null) return m;
            Texture2D t = Load("chrome_fp");
            if (t == null || !src.HasProperty("_BaseMap")) return src;
            m = new Material(src);
            m.name = src.name + "_Fp";
            m.SetTexture("_BaseMap", t);
            m.mainTextureScale = new Vector2(2.5f, 2.5f);
            if (m.HasProperty("_SmoothnessTextureChannel"))
            {
                m.SetFloat("_SmoothnessTextureChannel", 1f);
                m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            }
            chromeCache[src] = m;
            return m;
        }

        /// <summary>塗装（Complex Lit のクリア層）に洗車傷を足す。m を書き換えてそのまま返す。</summary>
        public static Material Scratched(Material m)
        {
            if (m == null || !m.HasProperty("_ClearCoatMap")) return m;
            Texture2D t = Load("paint_coat");
            if (t == null) return m;
            m.SetTexture("_ClearCoatMap", t);
            m.EnableKeyword("_CLEARCOATMAP");
            return m;
        }
    }
}
