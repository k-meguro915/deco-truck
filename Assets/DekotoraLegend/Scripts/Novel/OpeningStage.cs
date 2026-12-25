using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// オープニングの 3D の舞台。深夜の高速道路を、主人公の白い仕事のトラックの運転席から見る（1人称）。
    /// 追い越し車線から、デコトラ（銀河丸のモデル）が近づいて抜き去っていく。
    ///
    /// ・道（Scenery）はエディタでシーンに置く（「シーンツール → オープニング → シーンを整える」）。
    ///   空・月明かり・まわりの明るさ・霧は、本編と同じ環境プリセット（シーンの Environment）で決まる。
    ///   道が置かれていなければ、再生時にここで作る。
    /// ・道は動かさず、景色の区切り（Strip_*）と対向車（Oncoming_*）を後ろへ流して走っているように見せる。
    ///   文を読むのにどれだけ時間をかけても、道が尽きない。
    /// ・主人公のトラック（運転席・ミラー）とデコトラは再生時に作る。
    /// ・台本の各行の「演出」（NovelLine.cue）で、運転手の目線とデコトラの動きを切り替える。
    ///   運転中なので目線はいつも前。計器とミラーは一瞬だけ見て前へ戻る（わき見はしない）。
    ///   forward … 前を見る（はじめはこれ）
    ///   dash    … 計器をちらっと見て、前へ戻る
    ///   mirror  … 顔を控えめに右のミラーへ向け、決まった数だけ文を送ると前へ戻る。デコトラが後ろから近づいてくる（ミラーに光が映る）
    ///   pass    … 前を見たまま。デコトラが右の端から視界に入り、横を抜けていく
    ///   away    … 前を見たまま。デコトラが前の車線に入って遠ざかる
    ///   black   … 画面を暗くする（文だけを読ませる）
    /// </summary>
    public class OpeningStage : MonoBehaviour
    {
        // ---- 道の寸法（左側通行。走行車線 x=0、追い越し車線 x=+3.6） ----
        public const float Lane = 3.6f;
        public const float StripLength = 40f;      // 景色を1区切りずつ並べて流す
        public const int StripCount = 30;
        public const float StripBehind = 200f;     // この距離より後ろへ流れた区切りは前へ回す
        public const string SceneryName = "Scenery";

        [Tooltip("主人公のトラックの速さ（m/秒）。24 で約 86km/h")]
        [SerializeField] float speed = 24f;
        [Tooltip("運転席から見るときの画角")]
        [SerializeField] float fieldOfView = 66f;

        [Header("明るさ（再生時に、道の照明とヘッドライトへかける）")]
        [Tooltip("道の照明（LampLight）の強さ。本編の高速道路の照明は 75")]
        [SerializeField] float lampIntensity = 80f;
        [Tooltip("道の照明が届く距離（m）")]
        [SerializeField] float lampRange = 30f;
        [Tooltip("道の照明の広がり（度）")]
        [SerializeField] float lampSpotAngle = 140f;
        [Tooltip("主人公のトラックのヘッドライトの強さ。本編のトラックは 60〜90")]
        [SerializeField] float headlightIntensity = 90f;
        [Tooltip("ヘッドライトが届く距離（m）")]
        [SerializeField] float headlightRange = 80f;
        [Tooltip("運転席を照らす計器のほのかな明かりの強さ")]
        [SerializeField] float dashGlowIntensity = 1.5f;

        [Header("銀河丸の速さ（主人公のトラックとの速さの差。m/秒。1 m/秒 = 3.6 km/h）")]
        [Tooltip("後ろから近づくとき（演出 mirror）")]
        [SerializeField] float decoApproachSpeed = 30f;
        [Tooltip("横を抜けていくとき（演出 pass）")]
        [SerializeField] float decoPassSpeed = 14f;
        [Tooltip("前へ遠ざかるとき（演出 away）")]
        [SerializeField] float decoAwaySpeed = 50f;
        [Tooltip("速さの変わり方（m/秒²）。大きいほど、すぐ目標の速さになる")]
        [SerializeField] float decoAcceleration = 16f;

        [Header("ミラーの確認（演出 mirror）")]
        [Tooltip("ミラーの方へ顔を向ける量（1 でミラーを正面に見る。小さいほど控えめで、ミラーは視界の端に入る）")]
        [SerializeField, Range(0f, 1f)] float mirrorLookAmount = 0.5f;
        [Tooltip("ミラーを見ている文の数。mirror の行を含めてこの数だけ文を送ると、前へ戻る")]
        [SerializeField, Min(1)] int mirrorHoldLines = 2;

        // ---- デコトラの動き（主人公から見た前後の位置） ----
        const float DecoHidden = -600f;
        const float DecoAppear = -260f;

        // 運転手の目の位置（本編の運転席視点と同じ）
        static readonly Vector3 Eye = TruckController.CabEye + new Vector3(0f, 0.07f, 0.32f);
        const float ForwardPitch = 4.5f;

        Camera cam;
        Transform player, deco;
        SideMirrors mirrors;
        readonly List<Transform> strips = new List<Transform>();
        readonly List<Transform> oncoming = new List<Transform>();
        float span;

        float decoZ = DecoHidden, decoX = Lane, decoVel, decoTarget = DecoHidden, decoMaxVel = 15f;
        bool decoMerge;

        // 銀河丸の電飾：色ごとの球の材質（DecoBulb）・ネオン・周りを染める光
        Material[] decoBulbs;
        Material decoNeon;
        readonly List<Light> decoGlows = new List<Light>();
        readonly List<Color> decoGlowColors = new List<Color>();

        string look = "forward";
        float lookTime;      // 今の演出になってからの秒数（ちら見の間合いに使う）

        // ちら見の間合い（秒）。前から目を離すのはこの短い間だけ
        const float GlanceSeconds = 0.9f;
        // ミラーの確認：演出が始まってから少し置いて、一度だけ確かめて前へ戻る
        const float MirrorGlanceDelay = 0.5f;
        int lineCount;        // ここまでに出した文の数
        int mirrorFromLine;   // mirror の演出が始まった文の番号
        static readonly Vector3 RightMirror = new Vector3(1.62f, 2.55f, 4.80f);   // SideMirrors の右のミラーの位置
        float yaw, pitch = ForwardPitch, yawVel, pitchVel;
        Image fade;
        float fadeTarget, fadeSpeed = 1f;
        bool begun;

        /// <summary>再生を始める（OpeningScene が呼ぶ）。道が無ければ作り、トラックを置く。</summary>
        public void Begin(Camera camera)
        {
            if (begun) return;
            begun = true;
            cam = camera;

            Transform scenery = transform.Find(SceneryName);
            if (scenery == null) scenery = BuildScenery(transform);
            foreach (Transform t in scenery)
            {
                if (t.name.StartsWith("Strip_")) strips.Add(t);
                else if (t.name.StartsWith("Oncoming_")) oncoming.Add(t);
            }
            span = StripLength * strips.Count;
            // 道の照明の明るさ（シーンに置いたままの値より、ここでの値を使う。インスペクターで調整できる）
            foreach (Light l in scenery.GetComponentsInChildren<Light>(true))
            {
                if (l.name != "LampLight") continue;
                l.intensity = lampIntensity;
                l.range = lampRange;
                l.spotAngle = lampSpotAngle;
            }

            if (cam != null)
            {
                cam.fieldOfView = fieldOfView;
                cam.nearClipPlane = 0.05f;
            }
            BuildPlayer();
            BuildDeco();
            BuildFade();
            FadeTo(0f, 2f);
            UpdateCamera(0f);
        }

        // =====================================================================
        // 演出の切り替え
        // =====================================================================
        /// <summary>文を1行出したとき（OpeningScene が呼ぶ）。文の数を数え、その行の演出を始める。</summary>
        public void OnLine(NovelLine line)
        {
            lineCount++;
            if (line != null) Cue(line.cue);
        }

        public void Cue(string name)
        {
            if (string.IsNullOrEmpty(name)) return;
            name = name.Trim().ToLowerInvariant();
            switch (name)
            {
                case "forward":
                case "dash":
                    break;
                // 銀河丸の位置は飛ばさない（文を速く送っても、今いる所から速さを変えてつながって動く）。
                // まだ出ていないときだけ、見えない遠く後ろ（DecoAppear）に出す
                case "mirror":
                    AppearDeco();
                    SetDeco(-32f, decoApproachSpeed);
                    break;
                case "pass":
                    AppearDeco();
                    SetDeco(45f, decoPassSpeed);
                    break;
                case "away":
                    AppearDeco();
                    SetDeco(900f, decoAwaySpeed);
                    decoMerge = true;
                    break;
                case "black":
                    if (decoTarget <= DecoHidden)
                        Debug.LogWarning("[OpeningStage] デコトラが一度も出ないまま暗くなりました。台本（Data/Novel/op.csv）の演出の列に mirror・pass・away があるか確かめてください。");
                    FadeTo(1f, 0.6f);
                    return;
                default:
                    Debug.LogWarning("[OpeningStage] 知らない演出「" + name + "」です。");
                    return;
            }
            look = name;
            lookTime = 0f;
            if (name == "mirror") mirrorFromLine = lineCount;
            FadeTo(0f, 1.2f);
        }

        public void FadeTo(float alpha, float seconds)
        {
            fadeTarget = alpha;
            fadeSpeed = seconds > 0f ? 1f / seconds : 1000f;
        }

        void AppearDeco()
        {
            if (decoZ >= DecoAppear) return;
            decoZ = DecoAppear;
            decoVel = decoApproachSpeed;
        }

        void SetDeco(float target, float maxVel)
        {
            decoTarget = target;
            decoMaxVel = maxVel;
        }

        // =====================================================================
        // 毎フレーム
        // =====================================================================
        void Update()
        {
            if (!begun) return;
            float dt = Time.deltaTime;

            // 景色を流す
            foreach (Transform t in strips)
            {
                Vector3 p = t.localPosition;
                p.z -= speed * dt;
                if (p.z < -StripBehind) p.z += span;
                t.localPosition = p;
            }
            // 対向車（向こうから来るので、こちらの速さと足して流れる）
            foreach (Transform t in oncoming)
            {
                Vector3 p = t.localPosition;
                p.z -= speed * 2.1f * dt;
                if (p.z < -StripBehind) p.z += span + Random.Range(0f, 300f);
                t.localPosition = p;
            }

            // 主人公のトラックの小さな揺れ
            float bob = Mathf.Sin(Time.time * 7.3f) * 0.008f + Mathf.Sin(Time.time * 2.1f) * 0.008f;
            player.localPosition = new Vector3(0f, bob, 0f);
            player.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 1.7f) * 0.12f, 0f, Mathf.Sin(Time.time * 1.3f) * 0.18f);

            // デコトラ：目標の位置へ、速さの上限つきでなめらかに寄せる
            // まだ後ろの遠くにいるうちに次の演出へ進んだときは、近づくときの速さで追いつく
            float cap = decoMaxVel;
            if (decoTarget > decoZ && decoZ < -40f) cap = Mathf.Max(cap, decoApproachSpeed);
            float want = Mathf.Clamp((decoTarget - decoZ) * 0.5f, -cap, cap);
            decoVel = Mathf.MoveTowards(decoVel, want, decoAcceleration * dt);
            decoZ += decoVel * dt;
            if (decoMerge && decoZ > 30f) decoX = Mathf.MoveTowards(decoX, 0f, 0.9f * dt);
            deco.gameObject.SetActive(decoZ > DecoHidden + 1f);
            deco.localPosition = new Vector3(decoX, Mathf.Sin(Time.time * 6.1f) * 0.01f, decoZ);
            deco.localRotation = Quaternion.Euler(0f, decoMerge && decoX > 0.05f && decoZ > 30f ? -1.6f : 0f, 0f);

            UpdateDecoLights();
            UpdateCamera(dt);

            if (fade != null)
            {
                Color c = fade.color;
                c.a = Mathf.MoveTowards(c.a, fadeTarget, fadeSpeed * dt);
                fade.color = c;
            }
        }

        /// <summary>運転手の目線。演出ごとの向きへ、首を振るようになめらかに向ける。</summary>
        void UpdateCamera(float dt)
        {
            if (cam == null) return;
            // 運転中なので、目線はいつも前の道。計器とミラーは一瞬だけ見て、すぐ前へ戻す（わき見をしない）
            lookTime += dt;
            float wantYaw = 0f, wantPitch = ForwardPitch;
            Vector3 decoPoint = new Vector3(decoX, 2.2f, decoZ + 3.5f);   // デコトラのキャブのあたり
            switch (look)
            {
                case "dash":
                    if (lookTime < GlanceSeconds) { wantYaw = -3f; wantPitch = 14f; }
                    break;
                case "mirror":
                    // 少し置いてから、顔を控えめにミラーの方へ向ける。決まった数だけ文を送ったら前へ戻る
                    if (lookTime > MirrorGlanceDelay && lineCount - mirrorFromLine < mirrorHoldLines)
                    {
                        float my, mp;
                        Angles(RightMirror, out my, out mp);
                        wantYaw = Mathf.Lerp(0f, my, mirrorLookAmount);
                        wantPitch = Mathf.Lerp(ForwardPitch, mp, mirrorLookAmount);
                    }
                    break;
                case "pass":
                case "away":
                    // 顔は前のまま。抜いていくデコトラは視界の右の端から入ってくる。目の端でわずかに追うだけ
                    float y, pch;
                    Angles(decoPoint, out y, out pch);
                    if (decoZ > 0f) wantYaw = Mathf.Clamp(y * 0.15f, 0f, 5f);
                    break;
            }
            // 前を見ているときも、ときどき少し視線が動く
            wantYaw += Mathf.Sin(Time.time * 0.31f) * 1.2f;
            wantPitch += Mathf.Sin(Time.time * 0.23f) * 0.5f;
            if (dt <= 0f) { yaw = wantYaw; pitch = wantPitch; }
            else
            {
                yaw = Mathf.SmoothDampAngle(yaw, wantYaw, ref yawVel, 0.45f);
                pitch = Mathf.SmoothDampAngle(pitch, wantPitch, ref pitchVel, 0.45f);
            }
            float lean = Mathf.Abs(Mathf.Sin(yaw * Mathf.Deg2Rad));
            Vector3 eye = Eye + new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad) * 0.14f, -0.02f * lean, 0.1f * lean);
            cam.transform.position = player.TransformPoint(eye);
            cam.transform.rotation = player.rotation * Quaternion.Euler(pitch, yaw, 0f);
        }

        /// <summary>目からトラック基準の点を見る向き（左右・上下の角度）。</summary>
        static void Angles(Vector3 target, out float yawDeg, out float pitchDeg)
        {
            Vector3 d = target - Eye;
            yawDeg = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            pitchDeg = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
        }

        // =====================================================================
        // 道（エディタでシーンに置く。無ければ再生時に作る）
        // =====================================================================
        /// <summary>stage の下に景色（Scenery：道の区切りと対向車）を作る。</summary>
        public static Transform BuildScenery(Transform stage)
        {
            Transform scenery = new GameObject(SceneryName).transform;
            scenery.SetParent(stage, false);

            Material asphalt = Prim.Mat(new Color(0.09f, 0.09f, 0.1f), 0f, 0f, 0.55f);
            Material shoulder = Prim.Mat(new Color(0.12f, 0.12f, 0.12f), 0f, 0f, 0.3f);
            Material white = Prim.Mat(new Color(0.85f, 0.85f, 0.82f), 0.15f);
            Material rail = Prim.Mat(new Color(0.75f, 0.77f, 0.8f), 0f, 0.8f, 0.6f);
            Material post = Prim.Mat(new Color(0.4f, 0.42f, 0.45f), 0f, 0.5f, 0.4f);
            Material concrete = Prim.Mat(new Color(0.42f, 0.42f, 0.4f), 0f, 0f, 0.2f);
            Material pole = Prim.Mat(new Color(0.3f, 0.31f, 0.33f), 0f, 0.6f, 0.5f);
            Material lamp = Prim.Mat(new Color(1f, 0.62f, 0.25f), 6f);
            Material grass = Prim.Mat(new Color(0.03f, 0.045f, 0.03f), 0f, 0f, 0.1f);
            Material reflector = Prim.Mat(new Color(1f, 0.6f, 0.1f), 2.5f);

            float half = StripLength * 0.5f;
            for (int i = 0; i < StripCount; i++)
            {
                Transform s = new GameObject("Strip_" + i).transform;
                s.SetParent(scenery, false);
                s.localPosition = new Vector3(0f, 0f, -StripBehind + i * StripLength);

                // 上り（こちら側）の路面と路肩
                Prim.Box("Road", s, new Vector3(Lane * 0.5f, -0.1f, half), new Vector3(Lane * 2f + 0.2f, 0.2f, StripLength + 0.05f), asphalt);
                Prim.Box("ShoulderL", s, new Vector3(-2.9f, -0.11f, half), new Vector3(2.2f, 0.2f, StripLength + 0.05f), shoulder);
                Prim.Box("ShoulderR", s, new Vector3(Lane + 2.3f, -0.11f, half), new Vector3(1.0f, 0.2f, StripLength + 0.05f), shoulder);
                // 白線：外側の実線と、車線の間の破線（8m 引いて 12m あける）
                Prim.Box("EdgeL", s, new Vector3(-Lane * 0.5f, 0.005f, half), new Vector3(0.15f, 0.02f, StripLength + 0.05f), white);
                Prim.Box("EdgeR", s, new Vector3(Lane * 1.5f, 0.005f, half), new Vector3(0.15f, 0.02f, StripLength + 0.05f), white);
                for (int d = 0; d < 2; d++)
                    Prim.Box("Dash", s, new Vector3(Lane * 0.5f, 0.005f, 4f + d * 20f), new Vector3(0.15f, 0.02f, 8f), white);

                // 左のガードレール（支柱は 4m ごと）と反射板
                Prim.Box("Rail", s, new Vector3(-4.0f, 0.65f, half), new Vector3(0.08f, 0.32f, StripLength + 0.05f), rail);
                for (int k = 0; k < 10; k++)
                    Prim.Box("Post", s, new Vector3(-4.06f, 0.4f, k * 4f), new Vector3(0.12f, 0.8f, 0.12f), post);
                Prim.Box("Reflector", s, new Vector3(-3.94f, 0.65f, 2f), new Vector3(0.03f, 0.1f, 0.1f), reflector);
                Prim.Box("Grass", s, new Vector3(-14f, -0.3f, half), new Vector3(20f, 0.2f, StripLength + 0.05f), grass);

                // 中央分離帯（コンクリートの壁）
                Prim.Box("Median", s, new Vector3(Lane * 1.5f + 1.6f, 0.45f, half), new Vector3(0.5f, 0.9f, StripLength + 0.05f), concrete);
                Prim.Box("MedianRef", s, new Vector3(Lane * 1.5f + 1.34f, 0.7f, 10f), new Vector3(0.03f, 0.1f, 0.1f), reflector);

                // 下り（向こう側）の路面
                Prim.Box("RoadOpp", s, new Vector3(Lane * 1.5f + 1.85f + 5f, -0.1f, half), new Vector3(10f, 0.2f, StripLength + 0.05f), asphalt);
                Prim.Box("DashOpp", s, new Vector3(Lane * 1.5f + 1.85f + 5f, 0.005f, 14f), new Vector3(0.15f, 0.02f, 8f), white);

                // 照明（オレンジのナトリウム灯）。2区切りに1本
                if (i % 2 == 0)
                {
                    float px = Lane * 1.5f + 1.6f;   // 分離帯に立てて、両側へ腕を伸ばす
                    Prim.Box("Pole", s, new Vector3(px, 5f, half), new Vector3(0.22f, 10f, 0.22f), pole);
                    Prim.Box("ArmL", s, new Vector3(px - 2.2f, 9.9f, half), new Vector3(4.4f, 0.14f, 0.14f), pole);
                    Prim.Box("LampL", s, new Vector3(px - 4.3f, 9.8f, half), new Vector3(0.9f, 0.16f, 0.4f), lamp);
                    Prim.Box("ArmR", s, new Vector3(px + 2.2f, 9.9f, half), new Vector3(4.4f, 0.14f, 0.14f), pole);
                    Prim.Box("LampR", s, new Vector3(px + 4.3f, 9.8f, half), new Vector3(0.9f, 0.16f, 0.4f), lamp);
                    Light l = new GameObject("LampLight").AddComponent<Light>();
                    l.transform.SetParent(s, false);
                    l.transform.localPosition = new Vector3(px - 4.3f, 9.5f, half);
                    l.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    l.type = LightType.Spot;
                    l.spotAngle = 140f;
                    l.range = 30f;
                    l.intensity = 80f;
                    l.color = new Color(1f, 0.66f, 0.32f);
                    l.shadows = LightShadows.None;
                }
            }

            // 対向車（ライトの光る黒い車）
            Material head = Prim.Mat(new Color(1f, 0.95f, 0.85f), 8f);
            Material body = Prim.Mat(new Color(0.05f, 0.05f, 0.06f), 0f, 0.4f, 0.7f);
            float total = StripLength * StripCount;
            for (int i = 0; i < 5; i++)
            {
                Transform c = new GameObject("Oncoming_" + i).transform;
                c.SetParent(scenery, false);
                float x = Lane * 1.5f + 1.85f + (i % 2 == 0 ? 2.5f : 7f);
                c.localPosition = new Vector3(x, 0f, -StripBehind + total * (i + 0.5f) / 5f);
                c.localRotation = Quaternion.Euler(0f, 180f, 0f);
                Prim.Box("Body", c, new Vector3(0f, 0.7f, 0f), new Vector3(1.75f, 0.9f, 4.4f), body);
                Prim.Box("HeadL", c, new Vector3(-0.6f, 0.7f, 2.22f), new Vector3(0.3f, 0.14f, 0.05f), head);
                Prim.Box("HeadR", c, new Vector3(0.6f, 0.7f, 2.22f), new Vector3(0.3f, 0.14f, 0.05f), head);
            }
            return scenery;
        }

        // =====================================================================
        // トラック（再生時に作る）
        // =====================================================================
        void BuildPlayer()
        {
            player = new GameObject("PlayerTruck").transform;
            player.SetParent(transform, false);
            GameObject model = TruckController.CreatePlainCabModel(player);
            if (model == null)
                Prim.Box("Body", player, new Vector3(0f, 1.9f, -1f), new Vector3(2.5f, 3.4f, 9.6f), Prim.Mat(new Color(0.85f, 0.86f, 0.88f)));

            // 左右のミラー（本編と同じ。後ろの景色が映る）
            mirrors = SideMirrors.Create(player);
            mirrors.Visible = true;

            // 計器のほのかな明かりで、暗い運転席がうっすら見える
            Light dash = new GameObject("DashGlow").AddComponent<Light>();
            dash.transform.SetParent(player, false);
            dash.transform.localPosition = Eye + new Vector3(-0.1f, -0.5f, 0.6f);
            dash.type = LightType.Point;
            dash.color = new Color(0.55f, 0.75f, 1f);
            dash.range = 1.8f;
            dash.intensity = dashGlowIntensity;
            dash.shadows = LightShadows.None;

            // ヘッドライトで前の道を照らす
            for (int side = -1; side <= 1; side += 2)
            {
                Light l = new GameObject("HeadLight").AddComponent<Light>();
                l.transform.SetParent(player, false);
                l.transform.localPosition = new Vector3(side * 0.8f, 1.0f, 5.4f);
                l.transform.localRotation = Quaternion.Euler(5f, 0f, 0f);
                l.type = LightType.Spot;
                l.spotAngle = 60f;
                l.range = headlightRange;
                l.intensity = headlightIntensity;
                l.color = new Color(1f, 0.95f, 0.85f);
                l.shadows = LightShadows.None;
            }
        }

        void BuildDeco()
        {
            deco = new GameObject("Dekotora").transform;
            deco.SetParent(transform, false);
            List<TruckController.MatSlot> slots = new List<TruckController.MatSlot>();
            GameObject model = TruckController.CreateRivalModel(deco, slots);
            SetupDecoBulbs(slots);
            if (model == null)
                Prim.Box("Body", deco, new Vector3(0f, 1.9f, 0f), new Vector3(2.5f, 3.4f, 9.6f), Prim.Mat(new Color(0.1f, 0.2f, 0.6f), 0.5f));
            // 電飾の光で周りを染める（青・金・赤）
            AddGlow(new Vector3(0f, 1.2f, 0f), new Color(0.35f, 0.55f, 1f), 12f, 14f);
            AddGlow(new Vector3(0f, 3.8f, 3.5f), new Color(1f, 0.75f, 0.3f), 10f, 10f);
            AddGlow(new Vector3(0f, 1.5f, -5.2f), new Color(1f, 0.2f, 0.25f), 9f, 10f);
            for (int side = -1; side <= 1; side += 2)
            {
                Light l = new GameObject("HeadLight").AddComponent<Light>();
                l.transform.SetParent(deco, false);
                l.transform.localPosition = new Vector3(side * 0.8f, 1.0f, 5f);
                l.transform.localRotation = Quaternion.Euler(6f, 0f, 0f);
                l.type = LightType.Spot;
                l.spotAngle = 55f;
                l.range = 70f;
                l.intensity = 45f;
                l.color = new Color(1f, 0.95f, 0.85f);
                l.shadows = LightShadows.None;
            }
            deco.localPosition = new Vector3(Lane, 0f, DecoHidden);
            deco.gameObject.SetActive(false);
        }

        void AddGlow(Vector3 pos, Color color, float range, float intensity)
        {
            Light l = new GameObject("Glow").AddComponent<Light>();
            l.transform.SetParent(deco, false);
            l.transform.localPosition = pos;
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            decoGlows.Add(l);
            decoGlowColors.Add(color);
        }

        // =====================================================================
        // 銀河丸の電飾（点滅・流れる・交互・きらめきを切り替えて、夜の中で目立たせる）
        // =====================================================================
        // パターンの番号は DecoLightShow.PatternNames（0 常時点灯・1 流れる・2 点滅・3 交互・4 ゆらめき・5 きらめき）
        // 1区切りの間、色ごとに別のパターンで光らせる。区切りの最後は全部そろって点滅する
        static readonly int[][] DecoProgram =
        {
            new[] { 1, 1, 1 },   // 全部が流れる
            new[] { 3, 1, 5 },   // 交互・流れる・きらめき
            new[] { 1, 3, 3 },
            new[] { 5, 5, 1 },
            new[] { 2, 2, 2 },   // そろって点滅
        };
        const float DecoStepSeconds = 2.4f;

        void SetupDecoBulbs(List<TruckController.MatSlot> slots)
        {
            decoBulbs = new[]
            {
                DecoLightShow.NewBulbMaterial(new Color(1f, 0.55f, 0.08f), 10f),
                DecoLightShow.NewBulbMaterial(new Color(1f, 0.08f, 0.06f), 10f),
                DecoLightShow.NewBulbMaterial(new Color(0.2f, 0.45f, 1f), 10f),
            };
            decoNeon = new Material(Prim.Mat(new Color(0.45f, 0.25f, 1f), 6f));
            string[] names = { "DT_BulbAmber", "DT_BulbRed", "DT_BulbBlue" };
            foreach (TruckController.MatSlot sl in slots)
            {
                if (sl.renderer == null || sl.name == null) continue;
                Material m = null;
                for (int i = 0; i < names.Length; i++)
                    if (sl.name.StartsWith(names[i])) m = decoBulbs[i];
                if (m == null && sl.name.StartsWith("DT_Neon")) m = decoNeon;
                if (m == null) continue;
                Material[] mats = sl.renderer.sharedMaterials;
                if (sl.index >= mats.Length) continue;
                mats[sl.index] = m;
                sl.renderer.sharedMaterials = mats;
            }
        }

        void UpdateDecoLights()
        {
            if (decoBulbs == null || !deco.gameObject.activeSelf) return;
            float t = Time.time;
            Shader.SetGlobalFloat("_DekoTime", t);
            int step = Mathf.FloorToInt(t / DecoStepSeconds) % DecoProgram.Length;
            int[] program = DecoProgram[step];
            for (int i = 0; i < decoBulbs.Length; i++)
                if (decoBulbs[i] != null) decoBulbs[i].SetFloat("_DekoPattern", program[i]);

            // ネオン：色がゆっくり移り変わりながら脈打つ
            Color neon = Color.HSVToRGB(Mathf.Repeat(0.62f + 0.12f * Mathf.Sin(t * 0.7f), 1f), 0.8f, 1f);
            float pulse = 0.55f + 0.45f * Mathf.Sin(t * 5.2f);
            if (decoNeon != null) decoNeon.SetColor("_EmissionColor", neon * (3f + 5f * pulse));

            // 周りを染める光：点滅のときは一緒に明滅し、ほかのときは波打つ
            bool blink = program[0] == 2;
            float level = blink ? (Mathf.Repeat(t * 1.25f, 1f) < 0.55f ? 1.2f : 0.15f) : 0.7f + 0.3f * Mathf.Sin(t * 6.3f);
            for (int i = 0; i < decoGlows.Count; i++)
            {
                if (decoGlows[i] == null) continue;
                float wave = blink ? 1f : 0.75f + 0.25f * Mathf.Sin(t * 4.1f + i * 2.1f);
                decoGlows[i].intensity = DecoGlowBase(i) * level * wave;
                decoGlows[i].color = i == 0 ? Color.Lerp(decoGlowColors[i], neon, 0.5f) : decoGlowColors[i];
            }
        }

        static float DecoGlowBase(int i) { return i == 0 ? 18f : 13f; }

        void BuildFade()
        {
            Canvas canvas = new GameObject("OpeningFade").AddComponent<Canvas>();
            canvas.transform.SetParent(transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 800;   // ノベルの画面（900）より下。文は暗い中でも読める
            fade = new GameObject("Black").AddComponent<Image>();
            fade.transform.SetParent(canvas.transform, false);
            fade.gameObject.AddComponent<UiKeep>();   // UiTheme にパネルとして塗り直されると、暗転が終わらず繰り返す
            fade.raycastTarget = false;
            fade.color = Color.black;
            RectTransform rt = fade.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
