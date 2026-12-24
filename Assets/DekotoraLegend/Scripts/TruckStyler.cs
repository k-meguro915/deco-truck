using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// ガレージで決めた見た目（TruckLook）をトラックに反映する。
    /// 材質の差し替え、電飾・ネオン・室内灯の色、行灯と荷台の文字（SignPainter）、
    /// ガレージで選ぶパーツ（ヤンキーホーン・バイザー・マーカーの段・スポットライト・泥除け。形は各パーツのアセットの設定から作る）。
    /// </summary>
    public class TruckStyler : MonoBehaviour
    {
        TruckController truck;
        SignPainter painter;
        TruckLook look = new TruckLook();

        Material bulbAmber, bulbRed, bulbBlue, neonMat;
        Transform partsRoot;
        Mesh sphereMesh;
        readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();
        Material invisible;

        public static TruckStyler Attach(TruckController truck, SignPainter painter)
        {
            TruckStyler s = truck.gameObject.AddComponent<TruckStyler>();
            s.truck = truck;
            s.painter = painter;
            return s;
        }

        public TruckLook Current { get { return look; } }

        /// <summary>行灯と荷台の絵を描く SignPainter（トラックを作り直すときに一緒に片付ける）。</summary>
        public SignPainter Painter { get { return painter; } }

        /// <summary>電飾の球の材質（アンバー・赤・青）。DecoLightShow が点灯パターンと故障を渡す。</summary>
        public Material[] BulbMaterials { get { EnsureBase(); return new[] { bulbAmber, bulbRed, bulbBlue }; } }

        // =====================================================================
        // 反映
        // =====================================================================
        public void Apply(TruckLook l)
        {
            TruckLook prev = look;
            look = l.Clone();
            EnsureBase();

            // 塗装：クリアを吹いたような強い艶と、ゆず肌・メタリックの粒のごく細かい凹凸
            // 車種ごとの色（4t の青）は、色を選んでいない（最初の赤のまま）ときだけ使う
            TruckTypePart type = truck.TruckType;
            bool ownCab = type != null && type.ownPaint && look.cabColor == 0, ownSide = type != null && type.ownPaint && look.sideColor == 0;
            Color cabCol = ownCab ? type.cabPaint : LookCatalog.PaintColors[look.cabColor], sideCol = ownSide ? type.cabPaint : LookCatalog.PaintColors[look.sideColor];
            Paint("DT_CabPaint", Cached((ownCab ? "cabOwn" : "cab") + look.cabColor, () => { Material m = Prim.MatPaint(cabCol, 0.35f, 0.62f, 0.97f); InteriorSurfaces.Apply(m, InteriorSurfaces.Kind.Paint, 0.1f); m.mainTextureScale = new Vector2(2f, 2f); return TruckTextures.Scratched(m); }));
            Paint("DT_SidePaint", Cached((ownSide ? "sideOwn" : "side") + look.sideColor, () => { Material m = Prim.MatPaint(sideCol * 1.1f, 0.6f, 0.7f, 0.97f); InteriorSurfaces.Apply(m, InteriorSurfaces.Kind.Paint, 0.12f); m.mainTextureScale = new Vector2(2f, 2f); return TruckTextures.Scratched(m); }));
            Material chrome = ChromeMat(look.chrome);
            PaintExcept("DT_Chrome", "SteeringWheel", chrome);

            // 電飾：3色の球の材質と、まわりを照らす光
            Paint("DT_BulbAmber", bulbAmber);
            Paint("DT_BulbRed", bulbRed);
            Paint("DT_BulbBlue", bulbBlue);
            SetBulbColors(0f);
            Paint("DT_Neon", neonMat);
            Color neon = LookCatalog.NeonColors[look.neon];
            bool neonOff = look.neon == LookCatalog.NeonNames.Length - 1;
            SetEmission(neonMat, neonOff ? new Color(0.05f, 0.05f, 0.06f) : neon, neonOff ? 0f : 6f);
            Light under = DecoLight(2);
            if (under != null) { under.color = neon; under.enabled = !neonOff; }

            // 行灯と荷台の絵（文字は SignPainter が描く）
            if (painter != null)
            {
                Paint("DT_Andon", Cached("andonRT", () => Prim.MatTex(painter.AndonRT, Color.white, 2.2f, 0f, 0.4f)));
                Paint("DT_MuralRear", Cached("rearRT", () => Prim.MatTex(painter.RearRT, Color.white, 0.8f, 0f, 0.5f)), true);
                Paint("DT_Mural", Cached("sideRT", () => Prim.MatTex(painter.SideRT, Color.white, 0.8f, 0f, 0.5f)), false, "DT_MuralRear");
                bool signChanged = prev == null || prev.andonText != look.andonText || prev.muralText != look.muralText || prev.rearText != look.rearText
                    || prev.andonStyle != look.andonStyle || prev.mural != look.mural || prev.muralTextColor != look.muralTextColor || !painted;
                if (signChanged) { painter.Paint(look); painted = true; }
            }

            // 内装
            Paint("DT_Botan", FabricMat(LookCatalog.WallFabs[look.wall]));
            Paint("DT_Kinkazan", FabricMat(LookCatalog.CeilingFabs[look.ceiling]));
            Paint("DT_Leopard", FabricMat(LookCatalog.DashTopFabs[look.dashTop]));
            Paint("DT_Suede", FabricMat(LookCatalog.SeatFabs[look.seat]));
            Paint("DT_Sakura", FabricMat(LookCatalog.PanelFabs[look.panel]));
            Paint("DT_FloorMat", FabricMat(LookCatalog.FloorFabs[look.floor]));
            Paint("DT_KnobCrystal", KnobMat(look.knob));
            PaintOnly("DT_Wood", "SteeringWheel", WheelMat(look.wheel, chrome));   // ハンドルの輪（リム）の素材
            Color dome = LookCatalog.DomeColors[look.domeLight];
            if (truck.DomeLight != null) truck.DomeLight.color = dome;
            Paint("DT_DomeLens", Cached("dome" + look.domeLight, () => Prim.Mat(dome, 2.2f, 0f, 0.6f)));
            if (truck.ChandelierPivot != null) truck.ChandelierPivot.gameObject.SetActive(look.chandelier);
            foreach (TruckController.MatSlot sl in truck.Slots)
                if (sl.name.StartsWith("DT_Petal") || sl.name.StartsWith("DT_Flower"))
                    SetSlot(sl, look.corsage ? sl.original : invisible);

            BuildParts(chrome);
        }

        bool painted;

        Transform spotGroup;
        float shownGlow = -1f;

        void Update()
        {
            // 虹色は毎フレーム、ライトのパーツを付け替えたら光る強さを合わせ直す
            if (look.bulbs == LookCatalog.BulbRainbow || !Mathf.Approximately(shownGlow, 7f * BulbGlow)) SetBulbColors(Time.time);
            if (spotGroup != null && truck != null)
            {
                bool on = truck.PartActive(2);
                if (spotGroup.gameObject.activeSelf != on) spotGroup.gameObject.SetActive(on);
            }
        }

        // =====================================================================
        // 材質の差し替え
        // =====================================================================
        void EnsureBase()
        {
            if (bulbAmber != null) return;
            // 電飾の球は点灯パターンと故障を表せる専用のシェーダー（DecoBulb）
            bulbAmber = DecoLightShow.NewBulbMaterial(LookCatalog.Amber, 7f);
            bulbRed = DecoLightShow.NewBulbMaterial(LookCatalog.Red, 7f);
            bulbBlue = DecoLightShow.NewBulbMaterial(LookCatalog.Blue, 7f);
            neonMat = new Material(Prim.Mat(LookCatalog.NeonColors[0], 6f));
            invisible = Prim.MatGlass(new Color(0f, 0f, 0f, 0f), 0f);
            GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphereMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(tmp);
        }

        static void SetSlot(TruckController.MatSlot sl, Material m)
        {
            if (sl.renderer == null || m == null) return;
            Material[] mats = sl.renderer.sharedMaterials;
            if (sl.index >= mats.Length || mats[sl.index] == m) return;
            mats[sl.index] = m;
            sl.renderer.sharedMaterials = mats;
        }

        void Paint(string prefix, Material m, bool exact = false, string exclude = null)
        {
            foreach (TruckController.MatSlot sl in truck.Slots)
            {
                if (!sl.name.StartsWith(prefix)) continue;
                if (exclude != null && sl.name.StartsWith(exclude)) continue;
                SetSlot(sl, m);
            }
        }

        void PaintExcept(string prefix, string rendererName, Material m)
        {
            foreach (TruckController.MatSlot sl in truck.Slots)
                if (sl.name.StartsWith(prefix) && sl.renderer != null && sl.renderer.name != rendererName) SetSlot(sl, m);
        }

        void PaintOnly(string prefix, string rendererName, Material m)
        {
            foreach (TruckController.MatSlot sl in truck.Slots)
                if (sl.name.StartsWith(prefix) && sl.renderer != null && sl.renderer.name == rendererName) SetSlot(sl, m);
        }

        Material Cached(string key, System.Func<Material> make)
        {
            Material m;
            if (cache.TryGetValue(key, out m) && m != null) return m;
            m = make();
            cache[key] = m;
            return m;
        }

        Material ChromeMat(int i)
        {
            // メッキは鏡に近い艶（ブラックメッキは少し落とす）
            return Cached("chrome" + i, () => TruckTextures.Chrome(Prim.Mat(LookCatalog.ChromeColors[i], 0f, 0.85f, i == 2 ? 0.82f : 0.9f)));
        }

        Material FabricMat(LookCatalog.Fab f)
        {
            return Cached("fab" + f, () =>
            {
                switch (f)
                {
                    case LookCatalog.Fab.Botan: return TruckController.Fabric(Resources.Load<Texture2D>("Botan"), new Color(0.3f, 0.08f, 0.4f), 0.5f, InteriorSurfaces.Kind.Brocade, 0.7f, 0.1f);
                    case LookCatalog.Fab.KinRed: return Kin("Kinkazan", new Color(0.6f, 0.05f, 0.1f));
                    case LookCatalog.Fab.KinBlack: return Kin("Custom/Kinkazan_Black", new Color(0.1f, 0.1f, 0.1f));
                    case LookCatalog.Fab.KinBlue: return Kin("Custom/Kinkazan_Blue", new Color(0.1f, 0.15f, 0.5f));
                    case LookCatalog.Fab.KinPurple: return Kin("Custom/Kinkazan_Purple", new Color(0.3f, 0.05f, 0.45f));
                    case LookCatalog.Fab.KinGreen: return Kin("Custom/Kinkazan_Green", new Color(0.05f, 0.35f, 0.15f));
                    case LookCatalog.Fab.Leopard: return TruckController.Fabric(Resources.Load<Texture2D>("Leopard"), new Color(0.8f, 0.55f, 0.25f), 0.22f, InteriorSurfaces.Kind.Velour, 0.6f, 0f);
                    case LookCatalog.Fab.Sakura: return TruckController.Fabric(Resources.Load<Texture2D>("Sakura"), new Color(0.95f, 0.65f, 0.75f), 0.3f, InteriorSurfaces.Kind.Crepe, 0.8f, 0f);
                    case LookCatalog.Fab.Suede: return TruckController.Fabric(Resources.Load<Texture2D>("Suede"), new Color(0.6f, 0.6f, 0.58f), 0.12f, InteriorSurfaces.Kind.Suede, 0.6f, 0f);
                    case LookCatalog.Fab.LeatherBlack: return TruckController.Bumped(Prim.Mat(new Color(0.03f, 0.03f, 0.035f), 0f, 0.05f, 0.55f), InteriorSurfaces.Kind.Leather, 0.6f);
                    case LookCatalog.Fab.LeatherRed: return TruckController.Bumped(Prim.Mat(new Color(0.35f, 0.02f, 0.03f), 0f, 0.05f, 0.55f), InteriorSurfaces.Kind.Leather, 0.6f);
                    case LookCatalog.Fab.LeatherWhite: return TruckController.Bumped(Prim.Mat(new Color(0.82f, 0.8f, 0.76f), 0f, 0.05f, 0.5f), InteriorSurfaces.Kind.Leather, 0.6f);
                    case LookCatalog.Fab.MatFlower: return TruckController.Fabric(Resources.Load<Texture2D>("FloorMat"), new Color(0.15f, 0.1f, 0.08f), 0.08f, InteriorSurfaces.Kind.Carpet, 1.0f, 0f);
                    case LookCatalog.Fab.CarpetBlack: return TruckController.Bumped(Prim.Mat(new Color(0.03f, 0.03f, 0.03f), 0f, 0f, 0.08f), InteriorSurfaces.Kind.Carpet, 1.0f);
                    default: return TruckController.Bumped(Prim.Mat(new Color(0.3f, 0.02f, 0.03f), 0f, 0f, 0.08f), InteriorSurfaces.Kind.Carpet, 1.0f);
                }
            });
        }

        static Material Kin(string path, Color fallback)
        {
            return TruckController.Fabric(Resources.Load<Texture2D>(path), fallback, 0.55f, InteriorSurfaces.Kind.Kinkazan, 1.0f, 0.25f);
        }

        Material KnobMat(int i)
        {
            return Cached("knob" + i, () =>
            {
                Color c = LookCatalog.KnobColors[i];
                if (c.a >= 0.99f) return Prim.Mat(c, 0f, 1f, 0.85f);
                return TruckController.GlowGlass(c, new Color(c.r * 0.16f, c.g * 0.18f, c.b * 0.25f));
            });
        }

        Material WheelMat(int i, Material chrome)
        {
            switch (i)
            {
                case 0: return chrome;
                case 1: return ChromeMat(1);
                case 2: return FabricMat(LookCatalog.Fab.LeatherBlack);
                case 3: return FabricMat(LookCatalog.Fab.LeatherRed);
                default:
                    return Cached("wood", () =>
                    {
                        Texture2D w = Resources.Load<Texture2D>("Wood");
                        return w != null ? Prim.MatTex(w, Color.white, 0.04f, 0f, 0.9f) : Prim.Mat(new Color(0.33f, 0.15f, 0.06f), 0f, 0f, 0.75f);
                    });
            }
        }

        static void SetEmission(Material m, Color c, float strength)
        {
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", c * strength);
            }
        }

        void SetBulbColors(float t)
        {
            Color a, r, b;
            if (look.bulbs == 0) { a = LookCatalog.Amber; r = LookCatalog.Red; b = LookCatalog.Blue; }
            else if (look.bulbs == LookCatalog.BulbRainbow)
            {
                a = Color.HSVToRGB(Mathf.Repeat(t * 0.25f, 1f), 0.9f, 1f);
                r = Color.HSVToRGB(Mathf.Repeat(t * 0.25f + 0.33f, 1f), 0.9f, 1f);
                b = Color.HSVToRGB(Mathf.Repeat(t * 0.25f + 0.66f, 1f), 0.9f, 1f);
            }
            else a = r = b = LookCatalog.BulbSolid[look.bulbs];
            float glow = 7f * BulbGlow;
            shownGlow = glow;
            SetEmission(bulbAmber, a, glow);
            SetEmission(bulbRed, r, glow);
            SetEmission(bulbBlue, b, glow);
            Light l0 = DecoLight(0), l1 = DecoLight(1), l3 = DecoLight(3);
            if (l0 != null) l0.color = a;
            if (l1 != null) l1.color = a;
            if (l3 != null) l3.color = r;
        }

        Light DecoLight(int i)
        {
            GameObject d = truck.DecoLights;
            if (d == null || i >= d.transform.childCount) return null;
            return d.transform.GetChild(i).GetComponent<Light>();
        }

        // =====================================================================
        // 見た目だけの追加パーツ
        // =====================================================================
        void BuildParts(Material chrome)
        {
            if (partsRoot != null) Destroy(partsRoot.gameObject);
            partsRoot = new GameObject("LookParts").transform;
            partsRoot.SetParent(truck.VisualRoot, false);
            spotGroup = null;
            bool m4 = truck.Is4t;
            bool ownCab = truck.TruckType != null && truck.TruckType.ownPaint && look.cabColor == 0;
            Material cab = Cached((ownCab ? "cabOwn" : "cab") + look.cabColor, () => Prim.Mat(ownCab ? truck.TruckType.cabPaint : LookCatalog.PaintColors[look.cabColor], 0f, 0.5f, 0.88f));

            // ---- ヤンキーホーン（屋根の上、行灯の後ろ）----
            HornPart horn = LookPart<HornPart>(PartCategory.Horn);
            int horns = horn != null ? Mathf.Max(1, horn.trumpetCount) : 0;
            if (horns > 0)
            {
                Prim.Box("HornBase", partsRoot, m4 ? new Vector3(0f, 2.55f, 2.62f) : new Vector3(0f, 3.1f, 4.2f), new Vector3((m4 ? 0.27f : 0.36f) * horns, 0.06f, 0.12f), chrome);
                for (int i = 0; i < horns; i++)
                {
                    float x = (i - (horns - 1) * 0.5f) * (m4 ? 0.27f : 0.36f);
                    float len = ((i % 2 == 0) ? 0.62f : 0.8f) * (m4 ? 0.75f : 1f);
                    GameObject h = MeshObject("Horn", Trumpet(len), chrome);
                    h.transform.localPosition = m4 ? new Vector3(x, 2.64f, 2.58f - len * 0.25f) : new Vector3(x, 3.2f, 4.15f - len * 0.25f);
                }
            }

            // ---- バイザー（フロントガラスの上）----
            VisorPart visor = LookPart<VisorPart>(PartCategory.Visor);
            if (visor != null)
            {
                Material vm = visor.finish == VisorPart.Finish.BodyColor ? cab : chrome;
                float depth = visor.depth * (m4 ? 0.85f : 1f), vw = m4 ? 0.9f : 1f;
                Quaternion tilt = Quaternion.Euler(9f, 0f, 0f);
                Vector3 c = m4 ? new Vector3(0f, 2.29f, 3.62f + depth * 0.5f) : new Vector3(0f, 3.0f, 4.95f + depth * 0.5f);
                Prim.Box("Visor", partsRoot, c, tilt, new Vector3(2.34f * vw, 0.04f, depth), vm);
                Prim.Box("VisorEdge", partsRoot, c + tilt * new Vector3(0f, 0f, depth * 0.5f), tilt, new Vector3(2.38f * vw, 0.07f, 0.04f), chrome);
                if (visor.bulbs)
                {
                    List<Matrix4x4> bulbs = new List<Matrix4x4>();
                    // 電球はバイザーの上側の先端に並べる（下に吊るすと運転席からフロントガラス越しに見えて前が見にくい）
                    for (float x = -1.1f; x <= 1.101f; x += 0.2f)
                        bulbs.Add(Matrix4x4.TRS(c + tilt * new Vector3(x * vw, 0.075f, depth * 0.5f - 0.05f), Quaternion.identity, Vector3.one * 0.1f));
                    Combined("VisorBulbs", bulbs, bulbAmber);
                }
            }

            // ---- マーカーランプの段を足す（荷台の下と上）----
            MarkerPart marker = LookPart<MarkerPart>(PartCategory.Marker);
            if (marker != null)
            {
                List<Matrix4x4> m = new List<Matrix4x4>();
                float[] ys = m4 ? (marker.rows <= 1 ? new[] { 1.255f } : new[] { 1.255f, 3.25f }) : marker.rows <= 1 ? new[] { 1.72f } : new[] { 1.72f, 3.72f };
                float zEnd = m4 ? 2.03f : 2.951f, mx = m4 ? 1.135f : 1.29f;
                float step = Mathf.Max(0.15f, marker.spacing);
                // 荷台の長さ違い（車種）に合わせて、後ろの端を動かす
                float zBack = m4 ? -3.9f : truck.MapZ(-4.85f);
                foreach (float y in ys)
                    for (float z = zBack; z <= zEnd; z += step)
                        for (int sx = -1; sx <= 1; sx += 2)
                            m.Add(Matrix4x4.TRS(new Vector3(sx * mx, y, z), Quaternion.identity, Vector3.one * 0.095f));
                Material bm = marker.color == MarkerPart.BulbColor.Red ? bulbRed : marker.color == MarkerPart.BulbColor.Blue ? bulbBlue : bulbAmber;
                Combined("ExtraMarkers", m, bm);
            }

            // ---- スポットライト（行灯の上のバー）----
            SpotlightPart spot = LookPart<SpotlightPart>(PartCategory.Spotlight);
            if (spot != null)
            {
                // 行灯の上に載る飾りなので、行灯（ライト・電飾の部品）が無いときは隠す（Update で切り替え）
                spotGroup = new GameObject("SpotGroup").transform;
                spotGroup.SetParent(partsRoot, false);
                if (m4) { spotGroup.localScale = Vector3.one * 0.72f; spotGroup.localPosition = new Vector3(0f, 0.18f, -0.57f); }   // 4t の行灯の上（y 2.96・z 3.1）へ
                Prim.Box("SpotBar", spotGroup, new Vector3(0f, 3.86f, 5.1f), new Vector3(2.0f, 0.04f, 0.04f), chrome);
                Material lens = Prim.Mat(spot.lensColor, spot.lensGlow);
                int n = Mathf.Max(1, spot.lampCount);
                for (int i = 0; i < n; i++)
                {
                    float x = n == 1 ? 0f : Mathf.Lerp(-0.82f, 0.82f, i / (float)(n - 1));
                    GameObject hsg = MeshObject("Spot", Can(0.11f, 0.14f), chrome);
                    hsg.transform.SetParent(spotGroup, false);
                    hsg.transform.localPosition = new Vector3(x, 3.98f, 5.06f);
                    GameObject ln = MeshObject("SpotLens", Disc(0.095f), lens);
                    ln.transform.SetParent(spotGroup, false);
                    ln.transform.localPosition = new Vector3(x, 3.98f, 5.134f);
                }
            }

            // ---- 泥除け（後輪の後ろ）----
            MudflapPart flap = LookPart<MudflapPart>(PartCategory.Mudflap);
            if (flap != null)
            {
                Material fm = flap.kinkazan ? FabricMat(LookCatalog.Fab.KinRed)
                            : Cached("flap" + ColorUtility.ToHtmlStringRGB(flap.color), () => Prim.Mat(flap.color, 0f, 0f, 0.5f));
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    Prim.Box("Mudflap", partsRoot, m4 ? new Vector3(sx * 0.85f, 0.42f, -2.275f) : new Vector3(sx * 1.03f, 0.6f, truck.MapZ(-4.452f)), m4 ? new Vector3(0.54f, 0.46f, 0.015f) : new Vector3(0.64f, 0.72f, 0.02f), fm);
                    Prim.Box("MudflapEdge", partsRoot, m4 ? new Vector3(sx * 0.85f, 0.205f, -2.28f) : new Vector3(sx * 1.03f, 0.25f, truck.MapZ(-4.46f)), m4 ? new Vector3(0.55f, 0.045f, 0.025f) : new Vector3(0.66f, 0.05f, 0.025f), chrome);
                }
            }
            // 4t のモデルには、グリル・扉の継ぎ目・ちょうつがいが初めから付いている
            if (!m4) BuildLargeDetails(chrome);

            foreach (Renderer r in partsRoot.GetComponentsInChildren<Renderer>(true)) r.gameObject.layer = truck.gameObject.layer;
        }

        void BuildLargeDetails(Material chrome)
        {
            // ---- 常時表示の細部：グリル格子・屋根リブ・リア扉の継ぎ目 ----
            // 実車両はFBXなので、仮モデルのグリルではなく見た目パーツ側へ重ねる。
            // 購入パーツ（グリルガード等）と被らない、地味な造形だけに絞る。
            Material detailDark = Prim.Mat(new Color(0.02f, 0.02f, 0.025f), 0f, 0.2f, 0.35f);
            Material detailAlu = Prim.Mat(new Color(0.55f, 0.57f, 0.6f), 0f, 0.85f, 0.55f);

            Prim.Box("GrilleBack", partsRoot, new Vector3(0f, 1.56f, 5.045f), new Vector3(1.79f, 0.74f, 0.02f), detailDark);
            for (int i = 0; i < 5; i++)
                Prim.Box("GrilleSlat", partsRoot, new Vector3(0f, 1.28f + i * 0.14f, 5.075f), new Vector3(1.72f, 0.045f, 0.03f), chrome);
            for (int sx = -1; sx <= 1; sx += 2)
                Prim.Box("GrilleFrame", partsRoot, new Vector3(sx * 0.92f, 1.56f, 5.07f), new Vector3(0.044f, 0.78f, 0.03f), chrome);
            Prim.Box("GrilleCenter", partsRoot, new Vector3(0f, 1.56f, 5.073f), new Vector3(0.06f, 0.74f, 0.03f), chrome);

            float roofZ0 = truck.MapZ(2.85f), roofZ1 = truck.MapZ(-4.85f);
            foreach (float x in new[] { -0.8f, 0f, 0.8f })
                Prim.Box("RoofRib", partsRoot, new Vector3(x, 3.665f, (roofZ0 + roofZ1) * 0.5f), new Vector3(0.06f, 0.025f, Mathf.Abs(roofZ1 - roofZ0)), detailAlu);
            for (float z = 2.6f; z >= -4.61f; z -= 0.9f)
                Prim.Box("RoofCrossRib", partsRoot, new Vector3(0f, 3.665f, truck.MapZ(z)), new Vector3(2.42f, 0.021f, 0.07f), detailAlu);

            // 後ろの絵と扉の金具から、はっきり手前に出す（同じ位置だと、離れて見たときにちらつく）
            float rearZ = truck.MapZ(-5.04f) - 0.012f;
            Prim.Box("RearSeamV", partsRoot, new Vector3(0f, 2.35f, rearZ), new Vector3(0.035f, 2.3f, 0.025f), detailDark);
            Prim.Box("RearSeamH", partsRoot, new Vector3(0f, 2.35f, rearZ), new Vector3(2.3f, 0.03f, 0.021f), detailDark);
            for (int sx = -1; sx <= 1; sx += 2)
                foreach (float y in new[] { 1.5f, 2.35f, 3.2f })
                    Prim.Box("RearHinge", partsRoot, new Vector3(sx * 1.18f, y, rearZ), new Vector3(0.09f, 0.16f, 0.04f), chrome);
        }

        /// <summary>見た目（TruckLook）で選んでいる、そのカテゴリのパーツ。</summary>
        T LookPart<T>(PartCategory c) where T : CustomPart { return PartCatalog.Get(look.PartIn(c)) as T; }

        /// <summary>電飾の球の光る強さ（付けている LightPart の設定）。</summary>
        float BulbGlow
        {
            get
            {
                LightPart lp = truck != null && truck.State != null ? truck.State.Equipped<LightPart>(PartCategory.DecoLights) : null;
                return lp != null ? lp.bulbGlow : 1f;
            }
        }

        Material y0Amber() { return bulbAmber; }

        GameObject MeshObject(string name, Mesh mesh, Material m)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(partsRoot, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
            return go;
        }

        void Combined(string name, List<Matrix4x4> mats, Material m)
        {
            CombineInstance[] ci = new CombineInstance[mats.Count];
            for (int i = 0; i < mats.Count; i++) { ci[i].mesh = sphereMesh; ci[i].transform = mats[i]; }
            Mesh mesh = new Mesh();
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.CombineMeshes(ci, true, true);
            if (m == bulbAmber || m == bulbRed || m == bulbBlue)
            {
                // 足した電球にも、点灯パターン用の値（2つ目のUV）を入れる。並び順の偶奇で交互点灯の組を分ける
                int n = sphereMesh.vertexCount;
                Vector2[] uv2 = new Vector2[mesh.vertexCount];
                for (int i = 0; i < mats.Count; i++)
                {
                    Vector2 d = DecoLightShow.BulbData(mats[i].GetColumn(3), i);
                    for (int k = 0; k < n && i * n + k < uv2.Length; k++) uv2[i * n + k] = d;
                }
                mesh.uv2 = uv2;
            }
            MeshObject(name, mesh, m);
        }

        /// <summary>前（+Z）を向いたラッパ形のホーン。根元が原点。</summary>
        static Mesh Trumpet(float len)
        {
            float[] zs = { 0f, len * 0.5f, len * 0.75f, len * 0.9f, len };
            float[] rs = { 0.028f, 0.034f, 0.05f, 0.08f, 0.11f };
            return Lathe(zs, rs, 20, true);
        }

        static Mesh Can(float r, float len)
        {
            return Lathe(new[] { -len * 0.5f, len * 0.5f }, new[] { r, r }, 24, false);
        }

        static Mesh Disc(float r)
        {
            List<Vector3> v = new List<Vector3> { Vector3.zero };
            List<int> t = new List<int>();
            const int n = 24;
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                v.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f));
                if (i > 0) t.AddRange(new[] { 0, i + 1, i });   // 前（+Z）向きの片面
            }
            List<Vector3> nrm = new List<Vector3>();
            for (int i = 0; i < v.Count; i++) nrm.Add(Vector3.forward);
            Mesh m = new Mesh();
            m.SetVertices(v);
            m.SetNormals(nrm);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Z 軸まわりの回転体。両面が見えるよう、内側の面も作る。</summary>
        static Mesh Lathe(float[] zs, float[] rs, int seg, bool open)
        {
            List<Vector3> v = new List<Vector3>();
            List<int> t = new List<int>();
            int rings = zs.Length;
            for (int side = 0; side < 2; side++)
            {
                int b0 = v.Count;
                for (int i = 0; i < rings; i++)
                    for (int k = 0; k <= seg; k++)
                    {
                        float a = k * Mathf.PI * 2f / seg;
                        v.Add(new Vector3(Mathf.Cos(a) * rs[i], Mathf.Sin(a) * rs[i], zs[i]));
                    }
                for (int i = 0; i < rings - 1; i++)
                    for (int k = 0; k < seg; k++)
                    {
                        int a0 = b0 + i * (seg + 1) + k, a1 = a0 + 1, c0 = a0 + seg + 1, c1 = c0 + 1;
                        if (side == 0) t.AddRange(new[] { a0, c0, a1, a1, c0, c1 });
                        else t.AddRange(new[] { a0, a1, c0, a1, c1, c0 });
                    }
            }
            if (!open)
            {
                // 両端のふた
                for (int e = 0; e < 2; e++)
                {
                    int center = v.Count;
                    float z = e == 0 ? zs[0] : zs[rings - 1];
                    float r = e == 0 ? rs[0] : rs[rings - 1];
                    v.Add(new Vector3(0f, 0f, z));
                    for (int k = 0; k <= seg; k++)
                    {
                        float a = k * Mathf.PI * 2f / seg;
                        v.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z));
                        if (k > 0)
                        {
                            if (e == 0) t.AddRange(new[] { center, center + k, center + k + 1 });
                            else t.AddRange(new[] { center, center + k + 1, center + k });
                        }
                    }
                }
            }
            Mesh m = new Mesh();
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
