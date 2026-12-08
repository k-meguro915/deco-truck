using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 道路の絵（RoadTextureHQ で作る 1024×2048 の絵）を、エディタで前もって書き出した画像から読む。
    ///   ・画像は Resources/BakedTextures/road_名前.png（色。a = 艶）・_e（夜の白線の光）・_n（凹凸）
    ///   ・書き出しはメニュー「デコトラ・レジェンド → 絵 → 道路の絵を書き出す」。画像が無いときはエディタを開いたときにも書き出す
    ///   ・画像が無いとき（書き出し前）は、今まで通りその場で作る（1 枚 1.5 秒ほどかかる）
    /// 道路の絵の種類（幅・白線の位置・乱数の種）を変えたり足したりするときは、Roads を直して書き出し直す。
    /// </summary>
    public static class BakedTextures
    {
        /// <summary>Resources の中のフォルダ名。</summary>
        public const string Folder = "BakedTextures";

        /// <summary>道路の絵の作り方（幅・実線・破線の位置・乱数の種）。</summary>
        public class RoadSpec
        {
            public string name;
            public float width;
            public float[] solid, dashed;
            public int seed;
            public RoadSpec(string name, float width, float[] solid, float[] dashed, int seed)
            {
                this.name = name; this.width = width; this.solid = solid; this.dashed = dashed; this.seed = seed;
            }
            public string Path { get { return Folder + "/road_" + name; } }
        }

        /// <summary>使っている道路の絵の一覧。</summary>
        public static readonly RoadSpec[] Roads =
        {
            new RoadSpec("course_main", CourseBuilder.MainHalf * 2f, new[] { 2.0f, 12.8f }, new[] { 5.6f, 9.2f }, 1),   // 架空の高速の本線
            new RoadSpec("course_ramp", CourseBuilder.RampHalf * 2f, new[] { 0.5f, 6.0f }, new float[0], 2),             // 架空の高速のランプ
            new RoadSpec("shuto_road2", 8.4f, new[] { 0.6f, 7.8f }, new[] { 4.2f }, 5),                                  // 首都高（2 車線）
            new RoadSpec("shuto_street", 30f, new[] { 1.0f, 14.6f, 15.4f, 29f }, new[] { 5.5f, 10f, 20f, 24.5f }, 7),    // 首都高の下の一般道
            new RoadSpec("town_road", TownBuilder.RoadHalf * 2f, new[] { 1.45f, 4.92f, 5.08f, 8.55f }, new float[0], 11), // 下道（白線あり）
            new RoadSpec("town_plain", TownBuilder.RoadHalf * 2f, new float[0], new float[0], 12),                       // 下道（白線なし）
        };

        class Set { public Texture2D color, emission, normal; }
        static readonly Dictionary<string, Set> cache = new Dictionary<string, Set>();

        public static RoadSpec Find(string name)
        {
            foreach (RoadSpec s in Roads) if (s.name == name) return s;
            return null;
        }

        /// <summary>道路の絵を返す（書き出した画像があればそれを読み、無ければその場で作る）。一度読んだら使い回す。</summary>
        public static Texture2D Road(string name, out Texture2D emission, out Texture2D normal)
        {
            Set set;
            if (!cache.TryGetValue(name, out set) || set.color == null)
            {
                RoadSpec spec = Find(name);
                if (spec == null)
                {
                    Debug.LogError("[BakedTextures] 道路の絵「" + name + "」は一覧（BakedTextures.Roads）に無い");
                    emission = normal = null;
                    return null;
                }
                set = new Set
                {
                    color = Resources.Load<Texture2D>(spec.Path),
                    emission = Resources.Load<Texture2D>(spec.Path + "_e"),
                    normal = Resources.Load<Texture2D>(spec.Path + "_n"),
                };
                if (set.color == null || set.emission == null || set.normal == null)
                {
                    Debug.LogWarning("[BakedTextures] 道路の絵「" + name + "」の画像が無いので、その場で作る（重い）。" +
                        "メニュー「デコトラ・レジェンド → 絵 → 道路の絵を書き出す」で書き出すと速くなる");
                    set.color = Generate(spec, out set.emission, out set.normal);
                }
                cache[name] = set;
            }
            emission = set.emission;
            normal = set.normal;
            return set.color;
        }

        /// <summary>道路の絵をその場で作る（書き出しにも使う）。</summary>
        public static Texture2D Generate(RoadSpec spec, out Texture2D emission, out Texture2D normal)
        {
            Texture2D tex = MeshGen.RoadTextureHQ(spec.width, spec.solid, spec.dashed, spec.seed, out emission);
            normal = MeshGen.LastRoadNormal;
            return tex;
        }
    }
}
