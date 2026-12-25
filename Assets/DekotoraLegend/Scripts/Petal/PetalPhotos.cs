using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DekotoraLegend
{
    /// <summary>雑誌の写真 1 枚ぶん。まだ撮っていなければ texture は null。</summary>
    public class PetalShot
    {
        public string place;            // 場所の名前
        public RenderTexture texture;
        public float kmh;               // 撮ったときの速さ
        public int petals;              // 撮ったときまでに舞わせた枚数
        public bool Taken { get { return texture != null; } }
    }

    /// <summary>
    /// 雑誌の撮影班。コースの脇にカメラを置き、トラックが通ると自動で 1 枚ずつ撮る（走りは止めない）。
    /// 最後の 1 か所は、かならず大鳥居（ゴール）。撮った写真は結果の画面（PetalPage）に並べる。
    /// 場所を増やす・動かすときは Spots を直す。
    /// 明るさ：撮る少し手前で小さく試し撮りをして測り（Meter）、まぶしすぎないように 1 枚ごとの露出を決める。
    /// 光のにじみ・光の筋・レンズの汚れは、走行中の画面より弱くする（寄って撮るので、同じ強さだと白く飛ぶ）。
    /// </summary>
    public class PetalPhotos : MonoBehaviour
    {
        class Spot
        {
            public string place;
            public float s;             // カメラの位置（コースの距離 m）
            public float side;          // 道の左 -1・右 +1
            public float height;        // カメラの高さ
            public float before;        // トラックが何 m 手前に来たら撮るか（マイナスは、通り過ぎてからの後ろ姿）
            public bool goal;           // 大鳥居も入れて撮る
            public bool metered;
            public float exposure = DefaultExposure;
        }

        // ---- 調整 ----
        const int Width = 1600, Height = 900;
        const float EyeSide = 6.7f;             // 道の中心からカメラまで
        const float Margin = 1.35f, GoalMargin = 1.12f;   // 車（ゴールは鳥居も）のまわりの余白
        const float FlashPower = 1f;            // 写真のフラッシュの明るさ（車に当たる強さ）
        const float PhotoBloom = 0.2f;          // 写真の光のにじみ（走行中は 0.8〜1）
        const float MeanTarget = 0.13f;         // 写真全体の平均の明るさの目安。下げると、写真が暗くなる
        const float BrightTarget = 0.9f;        // 明るい所（上から 5%）の上限の目安。下げると、白飛びが減る
        const float MinExposure = -3f, MaxExposure = 0.3f;   // 露出を直す幅（1 で 2 倍の明るさ）
        const float DefaultExposure = -0.5f;    // 測るのが間に合わなかったとき
        const float MeterAhead = 4f;            // 撮る何 m 手前で測るか
        const float FlashSeconds = 0.18f;       // 走っている画面で光る長さ

        static Spot[] Spots(PetalCourse c)
        {
            return new[]
            {
                new Spot { place = "祭り会場", s = 139.5f, side = 1f, height = 1.5f, before = 15f },
                new Spot { place = "川沿いのカーブ", s = 445.5f, side = -1f, height = 2.4f, before = 16f },
                new Spot { place = "赤い橋", s = 784f, side = 1f, height = 1.3f, before = 14f },
                new Spot { place = "桜のトンネル", s = 1453.5f, side = 1f, height = 1.8f, before = -15f },
                new Spot { place = "大鳥居", s = c.GoalS + 40f, side = -1f, height = 1.3f, before = 31f, goal = true },
            };
        }

        PetalCourse course;
        TruckController truck;
        ChaseCamera chase;
        Camera main;
        Light flash;
        Volume look;                // 写真を撮るあいだだけ効く、画面の仕上げ
        ColorAdjustments exposure;
        float flashPeak, flashLeft;
        Spot[] spots;
        readonly List<PetalShot> shots = new List<PetalShot>();

        public IReadOnlyList<PetalShot> Shots { get { return shots; } }

        public static PetalPhotos Create(Transform parent, PetalCourse course, TruckController truck, ChaseCamera chase, Camera main)
        {
            GameObject go = new GameObject("PetalPhotos");
            go.transform.SetParent(parent, false);
            PetalPhotos p = go.AddComponent<PetalPhotos>();
            p.course = course;
            p.truck = truck;
            p.chase = chase;
            p.main = main;
            p.spots = Spots(course);
            foreach (Spot s in p.spots)
            {
                p.shots.Add(new PetalShot { place = s.place });
                p.Tripod(s);
            }
            GameObject f = new GameObject("Flash");
            f.transform.SetParent(go.transform, false);
            p.flash = f.AddComponent<Light>();
            p.flash.type = LightType.Spot;
            p.flash.spotAngle = 80f;
            p.flash.innerSpotAngle = 45f;
            p.flash.color = new Color(1f, 0.95f, 0.9f);
            p.flash.shadows = LightShadows.None;
            p.flash.enabled = false;
            p.MakeLook();
            return p;
        }

        void MakeLook()
        {
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            Bloom bloom = profile.Add<Bloom>();
            bloom.intensity.Override(PhotoBloom);
            bloom.threshold.Override(1.5f);
            bloom.dirtIntensity.Override(0f);
            ScreenSpaceLensFlare flare = profile.Add<ScreenSpaceLensFlare>();
            flare.intensity.Override(0f);
            MotionBlur blur = profile.Add<MotionBlur>();
            blur.intensity.Override(0f);
            exposure = profile.Add<ColorAdjustments>();
            exposure.postExposure.Override(DefaultExposure);

            GameObject go = new GameObject("PhotoLook");
            go.transform.SetParent(transform, false);
            look = go.AddComponent<Volume>();
            look.enabled = false;
            look.isGlobal = true;
            look.priority = 200f;       // 環境プリセットと走行中の仕上げ（90）より後にかける
            look.sharedProfile = profile;
        }

        /// <summary>道ばたの三脚とカメラ、目印の白い照明。ぶつからない。</summary>
        void Tripod(Spot s)
        {
            Transform t = new GameObject("PressCamera").transform;
            t.SetParent(transform, false);
            t.localPosition = course.Path.Point(s.s, s.side * (EyeSide + 0.25f));
            t.localRotation = course.Path.Rotation(s.s) * Quaternion.Euler(0f, s.before >= 0f ? 180f : 0f, 0f);
            Material dark = Prim.Mat(new Color(0.05f, 0.05f, 0.06f));
            for (int i = 0; i < 3; i++)
                Prim.Box("Leg", t, Quaternion.Euler(0f, i * 120f, 0f) * new Vector3(0f, 0f, 0.18f) + Vector3.up * (s.height * 0.5f), Quaternion.Euler(0f, i * 120f, 0f) * Quaternion.Euler(-14f, 0f, 0f), new Vector3(0.05f, s.height, 0.05f), dark);
            Prim.Box("Body", t, new Vector3(0f, s.height, 0f), new Vector3(0.34f, 0.26f, 0.2f), dark);
            Prim.Sphere("Rec", t, new Vector3(0.12f, s.height + 0.17f, 0f), 0.08f, Prim.Mat(new Color(1f, 0.1f, 0.08f), 2f));
            Prim.Box("LightPole", t, new Vector3(0.35f, 1.4f, -0.1f), new Vector3(0.05f, 2.8f, 0.05f), dark);
            Prim.Box("SoftBox", t, new Vector3(0.35f, 2.9f, 0f), new Vector3(0.7f, 0.5f, 0.12f), Prim.Mat(new Color(1f, 0.97f, 0.9f), 1.2f));
        }

        /// <summary>走行中に毎フレーム呼ぶ。撮る場所に来たら 1 枚撮る。</summary>
        public void Step(int petals)
        {
            float at = course.Path.SAtZ(truck.transform.position.z);
            for (int i = 0; i < spots.Length; i++)
            {
                if (shots[i].Taken || at < spots[i].s - spots[i].before - MeterAhead) continue;
                if (at >= spots[i].s - spots[i].before) Shoot(i, petals);
                else if (!spots[i].metered) Meter(spots[i]);
                return;
            }
        }

        /// <summary>ゴールのすぐ先で止まったとき用：大鳥居の 1 枚がまだなら、その場で撮る。</summary>
        public void EnsureGoal(int petals)
        {
            int last = spots.Length - 1;
            if (!shots[last].Taken) Shoot(last, petals);
        }

        void Shoot(int index, int petals)
        {
            Spot spot = spots[index];
            PetalShot shot = shots[index];
            shot.kmh = truck.SpeedKmh;
            shot.petals = petals;
            shot.texture = new RenderTexture(Width, Height, 24, RenderTextureFormat.RGB111110Float) { name = "Petal_" + spot.place };   // 透明度を持たない形式（画面にそのまま貼れる）
            shot.texture.Create();

            exposure.postExposure.Override(spot.exposure);
            look.enabled = true;
            Render(spot, shot.texture, true);
            look.enabled = false;
            flashLeft = FlashSeconds;   // 走っている画面でも、一瞬光る
            Debug.Log("[PetalPhotos] " + spot.place + "　露出 " + spot.exposure.ToString("F2"));
        }

        /// <summary>小さく試し撮りをして、露出を決める。結果は数フレーム後に届くので、走りは引っかからない。</summary>
        void Meter(Spot spot)
        {
            spot.metered = true;
            if (!SystemInfo.supportsAsyncGPUReadback) return;
            RenderTexture rt = RenderTexture.GetTemporary(160, 90, 24, RenderTextureFormat.ARGBFloat);
            Render(spot, rt, false);
            flash.enabled = false;
            AsyncGPUReadback.Request(rt, 0, TextureFormat.RGBAFloat, r =>
            {
                RenderTexture.ReleaseTemporary(rt);
                if (!r.hasError) spot.exposure = ExposureFor(r.GetData<Color>().ToArray());
            });
        }

        /// <summary>仕上げ前の明るさから、露出を決める。平均と、明るい所の両方が目安を超えないようにする。</summary>
        static float ExposureFor(Color[] px)
        {
            float[] light = new float[px.Length];
            float sum = 0f;
            for (int i = 0; i < px.Length; i++)
            {
                float v = 0.2126f * px[i].r + 0.7152f * px[i].g + 0.0722f * px[i].b;
                light[i] = float.IsNaN(v) ? 0f : Mathf.Clamp(v, 0f, 100f);
                sum += Mathf.Min(light[i], 4f);     // ライトの芯だけで、全体が暗くなりすぎないように
            }
            System.Array.Sort(light);
            float mean = Mathf.Max(0.001f, sum / px.Length), bright = Mathf.Max(0.001f, light[(int)(px.Length * 0.95f)]);
            return Mathf.Clamp(Mathf.Min(Mathf.Log(MeanTarget / mean, 2f), Mathf.Log(BrightTarget / bright, 2f)), MinExposure, MaxExposure);
        }

        /// <summary>1 枚描く。フラッシュは点けたままにする。finish なら画面の仕上げもかける。</summary>
        void Render(Spot spot, RenderTexture target, bool finish)
        {
            // 1 枚ごとに新しいカメラで撮る（前の写真の位置からの動きが、ぶれとして写らないように）
            GameObject go = new GameObject("PetalShotCamera");
            go.transform.SetParent(transform, false);
            Camera c = go.AddComponent<Camera>();
            c.enabled = false;
            c.targetTexture = target;
            c.aspect = (float)Width / Height;
            c.cullingMask = ~((1 << NightVisuals.WetLayer) | (1 << NaviMap.NaviLayer));
            c.nearClipPlane = 1f;       // 手前の三脚や、レンズの前の花びらは写さない
            c.farClipPlane = main.farClipPlane;
            c.allowHDR = true;
            UniversalAdditionalCameraData data = c.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = finish;
            data.antialiasing = finish ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : AntialiasingMode.None;
            c.SetVolumeFrameworkUpdateMode(VolumeFrameworkUpdateMode.EveryFrame);
            SceneEnvironment env = FindAnyObjectByType<SceneEnvironment>();
            if (env != null && env.Current != null) EnvironmentApplier.ApplyBackground(env.Current, c);

            Vector3 eye = course.Path.Point(spot.s, spot.side * EyeSide, spot.height);
            Frame(c, eye, Subject(spot), spot.goal ? GoalMargin : Margin);

            // フラッシュは、車のカメラ側の斜め上から当てる（カメラの横に置くと、手前の道だけが白く飛ぶ）
            Vector3 aim = truck.transform.position + Vector3.up * 1.8f, toEye = eye - aim;
            toEye.y = 0f;
            Vector3 lamp = aim + toEye.normalized * 9f + Vector3.up * 5f;
            float d = Vector3.Distance(lamp, aim);
            flash.transform.SetPositionAndRotation(lamp, Quaternion.LookRotation(aim - lamp));
            flash.range = d + 12f;
            flashPeak = FlashPower * d * d;
            flash.intensity = flashPeak;
            flash.enabled = true;

            chase.ShowExterior();       // 運転席視点で隠している屋根の飾りやガラスも写す
            c.Render();
            c.targetTexture = null;
            Destroy(go);
        }

        /// <summary>写真に収める点：トラックの箱の角。ゴールは大鳥居の上の両端も。</summary>
        List<Vector3> Subject(Spot spot)
        {
            List<Vector3> p = new List<Vector3>();
            foreach (float x in new[] { -1.4f, 1.4f })
                foreach (float y in new[] { 0f, 4f })
                    foreach (float z in new[] { -5f - truck.ExtendM, 5.2f })
                        p.Add(truck.transform.TransformPoint(new Vector3(x, y, z)));
            if (spot.goal)
                foreach (float x in new[] { -10.2f, 10.2f }) p.Add(course.Path.Point(course.GoalS, x, 11f));
            return p;
        }

        /// <summary>点がすべて入るように、向きと画角を決める。</summary>
        static void Frame(Camera c, Vector3 eye, List<Vector3> points, float margin)
        {
            Vector3 center = Vector3.zero;
            foreach (Vector3 p in points) center += p / points.Count;
            Quaternion rot = Quaternion.LookRotation(center - eye);
            float half = 0.4f;
            for (int k = 0; k < 4; k++)
            {
                Vector2 min = Vector2.one * 99f, max = Vector2.one * -99f;
                Quaternion inv = Quaternion.Inverse(rot);
                foreach (Vector3 p in points)
                {
                    Vector3 v = inv * (p - eye);
                    Vector2 q = new Vector2(v.x, v.y) / Mathf.Max(0.5f, v.z);
                    min = Vector2.Min(min, q);
                    max = Vector2.Max(max, q);
                }
                half = Mathf.Max((max.y - min.y) * 0.5f, (max.x - min.x) * 0.5f / c.aspect);
                Vector2 mid = (min + max) * 0.5f;
                rot = Quaternion.LookRotation(rot * new Vector3(mid.x, mid.y, 1f));   // 傾かないように、上は常に真上
            }
            c.transform.SetPositionAndRotation(eye, rot);
            c.fieldOfView = Mathf.Clamp(Mathf.Atan(half * margin) * 2f * Mathf.Rad2Deg, 14f, 75f);
        }

        void Update()
        {
            if (flashLeft <= 0f) return;
            flashLeft -= Time.deltaTime;
            flash.intensity = flashPeak * Mathf.Clamp01(flashLeft / FlashSeconds);
            if (flashLeft <= 0f) flash.enabled = false;
        }

        void OnDestroy()
        {
            if (look != null) Destroy(look.sharedProfile);
            foreach (PetalShot s in shots)
                if (s.texture != null) { s.texture.Release(); Destroy(s.texture); }
        }
    }
}
