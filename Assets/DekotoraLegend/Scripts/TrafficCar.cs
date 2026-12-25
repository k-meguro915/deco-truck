using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 一般車（NPC）。道（TrafficRoute）を走り、前の車に合わせて速さを変え、車線を変え、プレイヤーに道を譲る。
    ///
    /// ・車のステータス（速さ・加減速・重さ・車間・視野など）は「基本ステータス」を持ち、
    ///   車種カテゴリ（VehicleCategory）と運転手の性格（DriverPersonality）の倍率をかけて使う。
    /// ・車の操作（加減速・車線変更・譲る・速さを上げる）は全部の車で共通。
    ///   操作のたびに性格の補正をかけるので、譲りやすい車・我の強い車といった違いが出る。
    /// ・速さは前の車との車間から決める（IDM：止まるときの車間 + 速さ×車間時間 を保とうとする）。
    /// 車の組み立て（見た目・当たり判定）は TrafficCarFactory が受け持つ。
    /// </summary>
    public class TrafficCar : MonoBehaviour
    {
        // =====================================================================
        // 基本ステータス（補正をかける前）
        // =====================================================================
        [Header("基本ステータス（補正前）")]
        [Tooltip("巡航の速さ（m/s）。道ごとに生成側が決める")]
        public float cruiseSpeed = 20f;
        [Tooltip("加速（m/s²）")]
        public float baseAcceleration = 2.5f;
        [Tooltip("ふだんのブレーキ（m/s²）")]
        public float baseComfortDecel = 3.5f;
        [Tooltip("いちばん強いブレーキ（m/s²）")]
        public float baseMaxDecel = 9f;
        [Tooltip("重さ（kg）")]
        public float baseMass = 1200f;
        [Tooltip("止まったときに前の車と空ける車間（m）")]
        public float baseStopDistance = 4f;
        [Tooltip("走っているときの車間（秒）")]
        public float baseHeadway = 1.3f;
        [Tooltip("視野：前の車に気づく距離（m）")]
        public float baseViewDistance = 40f;
        [Tooltip("車線変更にかける時間（秒）")]
        public float baseLaneChangeTime = 3f;
        [Tooltip("譲るときに、プレイヤーより落とす速さ（m/s）")]
        public float baseYieldMargin = 3f;
        [Tooltip("車線変更を考える間隔（秒）")]
        public float baseThinkInterval = 1f;
        [Tooltip("車線変更を終えてから、次の車線変更をするまでの間（秒）。続けて何車線も動かないように")]
        public float baseLaneChangeCooldown = 5f;
        [Tooltip("ウインカーの点滅の周期（秒）。0.75 で 1 分に 80 回")]
        public float blinkPeriod = 0.75f;

        [Header("補正")]
        public VehicleCategory category;
        public DriverPersonality personality;

        [Header("走る道")]
        public bool loop = true;
        public bool running;
        [Tooltip("前方センサーで、同じ道の車以外（プレイヤー・ライバル・別の道の車）も見るか。同じ道の車はいつも見る")]
        public bool sensor = true;
        [Tooltip("走り出す位置（道の起点からの距離）")]
        public float startDistance;
        [Tooltip("走り出すときの車線（0 がいちばん左）")]
        public int homeLane;

        /// <summary>場所ごとの速さの上限（m/s）。高速の事故・渋滞の区間で使う。null なら制限なし。</summary>
        public static System.Func<Vector3, float> SpeedCap;
        /// <summary>プレイヤーのトラック（後ろから迫られたら道を譲る）。走る場面が作るときに入れる。</summary>
        public static Rigidbody Player;

        // =====================================================================
        // 補正をかけたステータス
        // =====================================================================
        VehicleCategory C { get { return category != null ? category : TrafficCatalog.NeutralCategory; } }
        DriverPersonality P { get { return personality != null ? personality : TrafficCatalog.NeutralPersonality; } }

        public float CruiseSpeed { get { return cruiseSpeed * C.speedMul * P.speedMul; } }
        public float Acceleration { get { return baseAcceleration * C.accelMul * P.accelMul; } }
        public float ComfortDecel { get { return baseComfortDecel * C.decelMul * P.decelMul; } }
        public float MaxDecel { get { return baseMaxDecel * C.decelMul * Mathf.Sqrt(P.decelMul); } }
        public float Mass { get { return baseMass * C.massMul; } }
        public float StopDistance { get { return baseStopDistance * C.stopDistanceMul * P.stopDistanceMul; } }
        public float Headway { get { return baseHeadway * P.headwayMul; } }
        public float ViewDistance { get { return baseViewDistance * P.viewMul; } }
        public float LaneChangeTime { get { return baseLaneChangeTime * C.laneChangeTimeMul * P.laneChangeTimeMul; } }
        public float YieldMargin { get { return baseYieldMargin * P.yieldMarginMul; } }
        public float ThinkInterval { get { return baseThinkInterval / Mathf.Max(0.05f, P.laneChangeMul); } }
        public float LaneChangeCooldown { get { return baseLaneChangeCooldown * C.laneChangeTimeMul * P.laneChangeCooldownMul; } }

        // =====================================================================
        // 状態
        // =====================================================================
        /// <summary>走る道。</summary>
        public TrafficRoute Route { get { return route; } }
        /// <summary>この車を出し入れする生成役（無ければ、走り出す場面が ResetCar で走らせる）。</summary>
        public TrafficSpawner Spawner { get; set; }
        /// <summary>道の終わりに着いたときに呼ばれる。設定されていれば、車はそこで止まって待つ（生成役が片付ける）。</summary>
        public System.Action<TrafficCar> EndReached;
        /// <summary>道の終わりに着いて止まっているか。</summary>
        public bool AtEnd { get { return atEnd; } }
        /// <summary>道筋の始まりから走った距離。</summary>
        public float Traveled { get { return d; } }
        /// <summary>いまの速さ（m/s）。</summary>
        public float Speed { get { return speed; } }
        /// <summary>いまの横位置（道の中心から右がプラス）。</summary>
        public float Lateral { get { return lat; } }
        /// <summary>いまの車線（車線変更中は元の車線）。</summary>
        public int Lane { get { return lane; } }
        public bool ChangingLane { get { return changing; } }
        /// <summary>止まったままの時間（秒）。</summary>
        public float StoppedFor { get { return stoppedFor; } }
        /// <summary>すぐ前にいるのがプレイヤーのトラックか。</summary>
        public bool LeadIsPlayer { get { return leadIsPlayer; } }
        /// <summary>ブレーキランプが点いているか（リプレイの記録に使う）。</summary>
        public bool Braking { get { return braking; } }
        /// <summary>出している合図（ウインカー）。</summary>
        public Blinker Signal { get { return signal; } }
        /// <summary>合図を出して、動き出すのを待っているか。</summary>
        public bool SignalingToChange { get { return pendingLane >= 0; } }

        const float LaneHalf = 1.9f;   // 横位置がこれより近い車は同じ車線にいる

        TrafficRoute route;
        Rigidbody body;
        float halfLength = 2.1f;
        Material tailMat;
        bool braking;

        // 合図（ウインカー）
        Material blinkLeftMat, blinkRightMat;
        Blinker signal = Blinker.Off;
        float signalSince;
        float signalOffAt = float.MaxValue;
        bool litLeft, litRight;
        // 合図を出してから移る車線
        int pendingLane = -1;
        float pendingGapMul, pendingStartAt, pendingGiveUpAt;
        bool pendingUrgent;
        // いまの車線が終わる所（道の起点からの距離。終わらなければ MaxValue）と、その手前で合流を待っている時間
        float laneEndAt = float.MaxValue;
        float mergeWait;

        float d;              // 道の起点から走った距離
        bool atEnd;
        float stoppedFor;
        float speed;
        float lat;
        int lane, laneTo;
        bool changing;
        float blend;          // 車線変更の進み（0〜1）
        float lastChangeAt = -100f;
        float nextThink;
        float stuckTime;      // 遅い車の後ろにいる時間

        // 前の車（ComputeAcceleration で見つけたもの）
        float leadGap = float.MaxValue, leadSpeed;
        bool leadIsCar, leadIsPlayer;

        // 思考吹き出し（どのきっかけもプレイヤーのトラックが関わるときだけ）
        readonly float[] thoughtReadyAt = new float[8];
        bool sawTruck;
        float nextLook, tailgateTime;
        float topOffset = 1.6f;

        // 譲る・速さを上げる
        float yieldUntil = -1f, yieldSpeed;
        float boostUntil = -1f, boostMul = 1f;
        float yieldLaneTriedAt = -100f;

        // 注目度の反応（AttentionReactions）：並んで眺める・パッシング
        /// <summary>「トラックを見た」の吹き出しの出やすさ（注目度で変わる）。</summary>
        public static float SawTruckMul = 1f;
        /// <summary>これより遅いトラックには並ばない（m/s）。</summary>
        public const float AdmireMinSpeed = 11f;
        const float AdmireAhead = 2.5f;       // トラックの真ん中より、これだけ前に並ぶ（m）
        const float FlashOn = 0.16f, FlashPeriod = 0.36f;   // 1 秒に 3 回より速く点滅させない
        float admireUntil = -1f;
        float flashStart = -100f;
        int flashCount;
        Renderer flashGlow;
        bool flashTried;

        // 信号の停止線（経路の起点からの距離）。下道の車だけが持つ
        float[] stopDist;
        TrafficSignal[] stopSignal;
        int[] stopAxis;

        static readonly RaycastHit[] hits = new RaycastHit[8];
        static readonly Collider[] overlaps = new Collider[16];

        // =====================================================================
        // 作る・置き直す
        // =====================================================================
        /// <summary>TrafficCarFactory が車を組み立てた後に呼ぶ。</summary>
        public void Setup(Rigidbody rb, TrafficRoute route, int lane, float cruiseSpeed, bool loop, TrafficCarFactory.Body built,
            VehicleCategory category, DriverPersonality personality)
        {
            body = rb;
            this.cruiseSpeed = cruiseSpeed;
            this.loop = loop;
            halfLength = built.halfLength;
            tailMat = built.tailLamp;
            blinkLeftMat = built.blinkLeft;
            blinkRightMat = built.blinkRight;
            this.category = category;
            this.personality = personality;
            homeLane = lane;
            SetRoute(route);
            if (body != null) body.mass = Mass;
            Collider col = GetComponent<Collider>();
            if (col != null) topOffset = col.bounds.max.y - transform.position.y;
        }

        /// <summary>思考吹き出しを出す位置（車の屋根の少し上）。</summary>
        public Vector3 BubbleAnchor { get { return transform.position + Vector3.up * (topOffset + 0.5f); } }

        void SetRoute(TrafficRoute r)
        {
            if (route != null) route.cars.Remove(this);
            route = r;
            if (route != null && !route.cars.Contains(this)) route.cars.Add(this);
        }

        void OnDestroy()
        {
            if (route != null) route.cars.Remove(this);
        }

        public void SetStops(float[] dist, TrafficSignal[] signals, int[] axes)
        {
            stopDist = dist;
            stopSignal = signals;
            stopAxis = axes;
        }

        /// <summary>
        /// 生成役から：道 r の車線 lane・距離 at に置いて走らせる。性格・巡航の速さ・信号の停止線もここで入れ替える。
        /// initialSpeed が負なら、巡航の速さで走り出す。
        /// </summary>
        public void Spawn(TrafficRoute r, int lane, float at, float cruise, DriverPersonality pers, bool useSensor, float initialSpeed,
            float[] stops = null, TrafficSignal[] signals = null, int[] axes = null)
        {
            SetRoute(r);
            homeLane = lane;
            cruiseSpeed = cruise;
            personality = pers;
            sensor = useSensor;
            loop = false;
            SetStops(stops, signals, axes);
            startDistance = at;
            PlaceAt(at);
            speed = initialSpeed < 0f ? CruiseSpeed : initialSpeed;
            running = true;
            // 別の車として出直すので、吹き出しの間もリセット
            for (int i = 0; i < thoughtReadyAt.Length; i++) thoughtReadyAt[i] = 0f;
            sawTruck = false;
            tailgateTime = 0f;
        }

        /// <summary>生成役から：走るのをやめて片付ける（道からも外れる）。</summary>
        public void Despawn()
        {
            running = false;
            atEnd = false;
            SetSignal(Blinker.Off);
            SetRoute(null);
            gameObject.SetActive(false);
        }

        /// <summary>startDistance の位置から走り直す。</summary>
        public void ResetCar()
        {
            PlaceAt(startDistance);
        }

        void PlaceAt(float distance)
        {
            gameObject.SetActive(true);
            if (route == null) return;
            atEnd = false;
            speed = CruiseSpeed;
            d = Mathf.Clamp(distance, 0f, Mathf.Max(0f, route.Length - 0.01f));
            lane = laneTo = Mathf.Clamp(homeLane, 0, route.LaneCount - 1);
            if (route.HasLanes && !route.LaneOpen(lane, d)) lane = laneTo = NearestOpenLane(route.LaneLateral(lane, d));   // 閉じている車線には置かない
            changing = false;
            blend = 0f;
            stuckTime = 0f;
            stoppedFor = 0f;
            mergeWait = 0f;
            lastChangeAt = -100f;
            laneEndAt = route.HasLanes ? FindLaneEnd(lane) : float.MaxValue;
            yieldUntil = boostUntil = admireUntil = -1f;
            flashCount = 0;
            ShowFlash(false);
            pendingLane = -1;
            SetSignal(Blinker.Off);
            lat = CurrentLateral();
            Vector3 pos, fwd;
            route.Sample(d, lat, out pos, out fwd);
            Quaternion rot = Quaternion.LookRotation(fwd, Vector3.up);
            transform.SetPositionAndRotation(pos, rot);
            if (body != null)
            {
                body.position = pos;
                body.rotation = rot;
            }
        }

        // =====================================================================
        // リプレイの再生：走らせずに、記録の位置に置く
        // =====================================================================
        public void BeginReplay()
        {
            running = false;
            flashCount = 0;
            ShowFlash(false);
            if (body != null) body.interpolation = RigidbodyInterpolation.None;
        }

        public void EndReplay()
        {
            if (body != null) body.interpolation = RigidbodyInterpolation.Interpolate;
            running = false;   // 走り終えた後なので、走らせ直さない
        }

        public void ApplyReplay(Vector3 pos, Quaternion rot, bool active, bool brake, Blinker replaySignal = Blinker.Off)
        {
            if (gameObject.activeSelf != active) gameObject.SetActive(active);
            if (!active) return;
            transform.SetPositionAndRotation(pos, rot);
            if (body != null) { body.position = pos; body.rotation = rot; }
            SetBrakeLamp(brake);
            if (replaySignal != signal) SetSignal(replaySignal);
        }

        void SetBrakeLamp(bool on)
        {
            if (on == braking) return;
            braking = on;
            if (tailMat != null && tailMat.HasProperty("_EmissionColor"))
                tailMat.SetColor("_EmissionColor", new Color(1f, 0.05f, 0.03f) * (braking ? 9f : 2.5f));
        }

        // ---- 思考吹き出し ----
        /// <summary>
        /// きっかけ trigger の吹き出しを、性格のセリフと出し方に従って出す。
        /// どのきっかけもプレイヤーのトラックが関わるときだけ呼ぶ（NPC どうしでは出さない）。
        /// </summary>
        public void ThinkAbout(ThoughtTrigger trigger)
        {
            if (Player == null || personality == null || !running || !gameObject.activeInHierarchy) return;
            ThoughtLines tl = personality.Thought(trigger);
            if (tl == null || tl.lines == null || tl.lines.Length == 0) return;
            int i = (int)trigger;
            if (i < 0 || i >= thoughtReadyAt.Length || Time.time < thoughtReadyAt[i]) return;
            thoughtReadyAt[i] = Time.time + tl.cooldown;
            if (Random.value >= tl.chance * (trigger == ThoughtTrigger.SawTruck ? SawTruckMul : 1f)) return;
            ThoughtBubbles.Show(this, tl.lines[Random.Range(0, tl.lines.Length)], tl.delay, tl.duration, personality.bubbleTint);
        }

        /// <summary>トラックを見たか・後ろから詰められているかを見る（dt 秒ごとに呼ぶ）。</summary>
        void LookAtPlayer(float dt)
        {
            if (Player == null || !Player.gameObject.activeInHierarchy) return;
            Vector3 to = Player.position - body.position;
            float dist = to.magnitude;
            // 見た：視野の距離まで近づいたら 1 回。十分に離れたら、また見られるようにする
            if (!sawTruck && dist < ViewDistance * 0.8f && Mathf.Abs(to.y) < 6f)
            {
                sawTruck = true;
                ThinkAbout(ThoughtTrigger.SawTruck);
            }
            else if (sawTruck && dist > ViewDistance * 1.8f) sawTruck = false;

            // 後ろから詰められている：同じ車線の真後ろに、速さのわりに近い車間で 1.5 秒いた
            bool close = false;
            float pd, plat;
            if (speed > 8f && dist < 40f && route.Project(Player.position, d, out pd, out plat) && Mathf.Abs(plat - lat) < LaneHalf)
            {
                float gap = d - pd - halfLength - 5f;   // トラックの長さの半分をおよそ 5m とみる
                close = gap > -1f && gap < Mathf.Max(5f, speed * 0.45f);
            }
            tailgateTime = close ? tailgateTime + dt : Mathf.Max(0f, tailgateTime - dt);
            if (tailgateTime >= 1.5f)
            {
                tailgateTime = 0f;
                ThinkAbout(ThoughtTrigger.TruckTailgate);
            }
        }

        void OnCollisionEnter(Collision c)
        {
            if (Player != null && c.rigidbody == Player) ThinkAbout(ThoughtTrigger.TruckContact);
        }

        // ---- 合図（ウインカー） ----
        void SetSignal(Blinker b)
        {
            if (b != signal)
            {
                signal = b;
                signalSince = Time.time;
            }
            signalOffAt = float.MaxValue;
        }

        /// <summary>車線を移り終えたとき：性格に従って合図を消す（消すのが遅い・消し忘れる）。</summary>
        void FinishSignal()
        {
            if (signal == Blinker.Off) return;
            if (Random.value < P.signalForget)
                signalOffAt = Time.time + P.signalForgetTime * Random.Range(0.7f, 1.3f);
            else
                signalOffAt = Time.time + P.signalOffDelay;
        }

        void Update()
        {
            // ウインカーの点滅（見た目だけ。リプレイの再生中も動かす）
            bool phase = signal != Blinker.Off && Mathf.Repeat(Time.time - signalSince, blinkPeriod) < blinkPeriod * 0.5f;
            bool l = phase && (signal == Blinker.Left || signal == Blinker.Hazard);
            bool r = phase && (signal == Blinker.Right || signal == Blinker.Hazard);
            if (l != litLeft) { litLeft = l; SetLamp(blinkLeftMat, l); }
            if (r != litRight) { litRight = r; SetLamp(blinkRightMat, r); }
            if (flashCount > 0)
            {
                float ft = Time.time - flashStart;
                if (ft >= flashCount * FlashPeriod) flashCount = 0;
                ShowFlash(flashCount > 0 && Mathf.Repeat(ft, FlashPeriod) < FlashOn);
            }
        }

        static void SetLamp(Material m, bool on)
        {
            if (m != null && m.HasProperty("_EmissionColor"))
                m.SetColor("_EmissionColor", TrafficCarFactory.AmberColor * (on ? TrafficCarFactory.AmberOn : TrafficCarFactory.AmberOff));
        }

        // =====================================================================
        // NPC 共通の動作（外から頼むもの）
        // =====================================================================
        /// <summary>
        /// プレイヤーに道を譲るかを決める。baseChance は合図の早さ・車間などから決めた確率（LaneEtiquette）。
        /// 性格の「譲りやすさ」をかけて決める。
        /// </summary>
        public bool DecideYield(float baseChance)
        {
            bool yields = Random.value < Mathf.Clamp(baseChance * P.yieldMul, 0.03f, 0.97f);
            if (yields) ThinkAbout(ThoughtTrigger.YieldToTruck);
            return yields;
        }

        // ---- 注目度の反応 ----
        /// <summary>パッシング：前照灯を count 回光らせる。</summary>
        public void FlashLamps(int count)
        {
            flashStart = Time.time;
            flashCount = count;
        }

        void ShowFlash(bool on)
        {
            if (on && !flashTried)
            {
                // 初めて光るときに、前照灯の位置に光の玉を作る。街灯の色・昼夜の明るさには合わせない
                flashTried = true;
                LampGlow.Builder g = new LampGlow.Builder();
                Color c = new Color(1f, 0.97f, 0.88f);
                g.Add(new Vector3(-0.62f, 0.7f, halfLength), c, 1.1f);
                g.Add(new Vector3(0.62f, 0.7f, halfLength), c, 1.1f);
                GameObject go = g.Build(transform, "FlashGlow");
                if (go != null)
                {
                    flashGlow = go.GetComponent<Renderer>();
                    MaterialPropertyBlock mpb = new MaterialPropertyBlock();
                    mpb.SetFloat("_LampGlowLevel", 1f);
                    mpb.SetFloat("_LampGlowTintAmount", 0f);
                    mpb.SetFloat("_Intensity", 9f);
                    mpb.SetFloat("_NearFade", 5f);
                    flashGlow.SetPropertyBlock(mpb);
                }
            }
            if (flashGlow != null && flashGlow.enabled != on) flashGlow.enabled = on;
        }

        /// <summary>ハザードを 2 回点ける。ほかの合図を出している・車線を移っている間はしない（false）。</summary>
        public bool Greet()
        {
            if (signal != Blinker.Off || changing || pendingLane >= 0) return false;
            SetSignal(Blinker.Hazard);
            signalOffAt = Time.time + blinkPeriod * 2f;
            return true;
        }

        /// <summary>トラックと並んで眺めているか。</summary>
        public bool Admiring { get { return running && Time.time < admireUntil; } }

        /// <summary>
        /// しばらくトラックに速さを合わせて、隣の車線に並ぶ。もうすぐ車線が終わる・譲っている・速さが違いすぎるときはしない（false）。
        /// </summary>
        public bool Admire(float seconds)
        {
            if (Player == null || route == null || !route.HasLanes || !running || atEnd || changing || pendingLane >= 0) return false;
            if (Time.time < yieldUntil || laneEndAt - d < speed * seconds + 150f) return false;
            float ps = Vector3.Dot(Player.linearVelocity, transform.forward);
            if (ps < AdmireMinSpeed || ps > CruiseSpeed * 1.15f || Mathf.Abs(ps - speed) > 8f) return false;
            admireUntil = Time.time + seconds;
            boostUntil = -1f;
            return true;
        }

        /// <summary>並ぶのをやめて、少し速さを上げて先へ行く。</summary>
        public void StopAdmiring()
        {
            admireUntil = -1f;
            SpeedUp(1.12f, 5f);
        }

        /// <summary>並んでいる間の出したい速さ。離れすぎた・トラックが遅くなったら並ぶのをやめる。</summary>
        float AdmireSpeed()
        {
            if (admireUntil < 0f) return -1f;
            Vector3 fwd = transform.forward;
            float ps = Player != null ? Vector3.Dot(Player.linearVelocity, fwd) : 0f;
            float along = Player != null ? Vector3.Dot(body.position - Player.position, fwd) : 100f;
            if (Time.time >= admireUntil || ps < AdmireMinSpeed || Mathf.Abs(along) > 20f)
            {
                StopAdmiring();
                return -1f;
            }
            return Mathf.Min(CruiseSpeed * 1.2f, ps + Mathf.Clamp((AdmireAhead - along) * 0.4f, -3f, 3f));
        }

        /// <summary>
        /// 道を譲る：しばらく速さを落として車間を空ける。awayDir（-1 左・+1 右）へ車線を空けられれば、そちらへ移ることもある。
        /// 譲っている間は毎フレーム呼んでよい。
        /// </summary>
        public void YieldTo(float playerSpeed, int awayDir = 0)
        {
            yieldSpeed = Mathf.Max(2f, playerSpeed - YieldMargin);
            yieldUntil = Time.time + 0.6f;
            boostUntil = admireUntil = -1f;
            // 隣の車線へよけて、まるごと空ける（譲りやすい性格ほどよくやる）。1 回の譲りで 1 度だけ試す
            if (awayDir != 0 && route != null && route.HasLanes && !changing && pendingLane < 0 && Time.time - yieldLaneTriedAt > 8f)
            {
                yieldLaneTriedAt = Time.time;
                if (Random.value < 0.3f * P.yieldMul && TryChangeLane(lane + awayDir, 1f)) ThinkAbout(ThoughtTrigger.YieldToTruck);
            }
        }

        /// <summary>
        /// 譲らないと決めたとき：我の強い性格ほど、速さを上げて車間を詰める。詰めたら true。
        /// </summary>
        public bool Assert()
        {
            if (Random.value >= P.assertiveness) return false;
            SpeedUp(1.08f + 0.08f * P.assertiveness, 3f);
            return true;
        }

        /// <summary>速さを上げる：しばらく、出したい速さを mul 倍にする（前の車との車間は守る）。</summary>
        public void SpeedUp(float mul, float seconds)
        {
            boostMul = Mathf.Max(1f, mul);
            boostUntil = Time.time + seconds;
        }

        /// <summary>
        /// 隣の車線（target）へ移る。隙間が足りない・車線が閉じているときは移らずに false。gapMul が小さいほど狭い隙間へも入る。
        /// 性格に従って合図を出し、出してから少し待って動き出す（動き出す前にもう一度隙間を見る）。
        /// 合図を出さない・出してすぐ動く性格もある。urgent なら待つ時間を半分にする。
        /// </summary>
        public bool TryChangeLane(int target, float gapMul, bool urgent = false)
        {
            if (route == null || !route.HasLanes || changing || pendingLane >= 0) return false;
            if (Mathf.Abs(target - lane) != 1) return false;   // 1 回で移るのは隣の車線だけ
            // 移り終えてすぐには次へ移らない（車線がなくなるときは短めに）
            if (Time.time - lastChangeAt < LaneChangeCooldown * (urgent ? 0.4f : 1f)) return false;
            if (!CanChangeTo(target, gapMul, urgent)) return false;
            bool willSignal = Random.value < P.signalChance;
            float lead = 0f;
            if (willSignal)
            {
                SetSignal(target < lane ? Blinker.Left : Blinker.Right);
                lead = P.signalLead * (urgent ? 0.5f : 1f) * Random.Range(0.8f, 1.2f);
            }
            if (lead < 0.1f)
            {
                StartChange(target);
                return true;
            }
            pendingLane = target;
            pendingGapMul = gapMul;
            pendingUrgent = urgent;
            pendingStartAt = Time.time + lead;
            pendingGiveUpAt = pendingStartAt + 4f;   // 隙間が空かないまま 4 秒たったらあきらめる
            return true;
        }

        /// <summary>
        /// 車線 target へいま移れるか。urgent（いまの車線が終わる）なら、移っている間だけ開いていればよい
        /// （その先で target も終わるなら、また隣へ移る）。
        /// </summary>
        bool CanChangeTo(int target, float gapMul, bool urgent = false)
        {
            if (target < 0 || target >= route.LaneCount || target == lane) return false;
            float ahead = urgent ? speed * LaneChangeTime + 10f : speed * LaneChangeTime + 20f;
            if (!route.LaneOpen(target, d) || !route.LaneOpen(target, d + ahead)) return false;
            if (!urgent && FindLaneEnd(target) < laneEndAt) return false;   // 急がないときは、いまより先に終わる車線へは移らない
            float targetLat = route.LaneLateral(target, d);
            if (Mathf.Abs(targetLat - lat) < 1.5f) return false;   // 車線が寄り合っていて、移っても同じ所
            return GapIsClear(target, targetLat, P.laneGapMul * gapMul);
        }

        void StartChange(int target)
        {
            laneTo = target;
            blend = 0f;
            changing = true;
            pendingLane = -1;
        }

        // =====================================================================
        // 毎フレーム
        // =====================================================================
        void FixedUpdate()
        {
            if (!running || route == null) return;
            float dt = Time.fixedDeltaTime;
            stoppedFor = atEnd || speed < 0.5f ? stoppedFor + dt : 0f;
            if (atEnd) { leadIsPlayer = false; SetBrakeLamp(true); return; }
            if (Time.time >= signalOffAt) SetSignal(Blinker.Off);

            if (route.HasLanes) UpdateLanes(dt);

            float a = ComputeAcceleration();
            // 前のトラックのせいで強くブレーキを踏んだ
            if (leadIsPlayer && a < -0.55f * MaxDecel && speed > 3f) ThinkAbout(ThoughtTrigger.TruckBrake);
            if (Time.time >= nextLook)
            {
                nextLook = Time.time + 0.3f;
                LookAtPlayer(0.3f);
            }
            SetBrakeLamp(a < -1f || (speed < 0.5f && a < 0.1f && leadGap < StopDistance + 3f));
            speed = Mathf.Max(0f, speed + a * dt);

            d += speed * dt;
            if (d >= route.Length)
            {
                if (EndReached != null)
                {
                    // 生成役がいれば、終わりで止まって待つ（見えない所で片付けてもらう）
                    d = Mathf.Max(0f, route.Length - 0.01f);
                    speed = 0f;
                    atEnd = true;
                    EndReached(this);
                }
                else if (loop) PlaceAt(0f);
                else
                {
                    running = false;
                    gameObject.SetActive(false);
                }
                return;
            }

            lat = CurrentLateral();
            Vector3 pos, fwd;
            route.Sample(d, lat, out pos, out fwd);
            Vector3 move = pos - body.position;
            move.y = 0f;
            // 車線変更の間は進む向きへ車体を向ける
            Vector3 face = move.sqrMagnitude > 1e-6f && speed > 0.5f ? move.normalized : fwd;
            Quaternion want = Quaternion.LookRotation(face, Vector3.up);
            body.MovePosition(pos);
            body.MoveRotation(Quaternion.Slerp(body.rotation, want, 8f * dt));
        }

        float CurrentLateral()
        {
            if (route == null || !route.HasLanes) return 0f;
            float from = route.LaneLateral(lane, d);
            if (!changing) return from;
            return Mathf.Lerp(from, route.LaneLateral(laneTo, d), Mathf.SmoothStep(0f, 1f, blend));
        }

        // ---- 速さ（IDM） ----
        float ComputeAcceleration()
        {
            float v = speed;
            float v0 = CruiseSpeed * (Time.time < boostUntil ? boostMul : 1f);
            float admire = AdmireSpeed();
            if (admire >= 0f) v0 = admire;
            if (SpeedCap != null) v0 = Mathf.Min(v0, SpeedCap(body.position));
            if (Time.time < yieldUntil) v0 = Mathf.Min(v0, yieldSpeed);
            v0 = Mathf.Max(0.1f, v0);

            leadGap = float.MaxValue;
            leadSpeed = 0f;
            leadIsCar = false;
            leadIsPlayer = false;
            FindLeader();
            SignalLeader();
            // いまの車線が終わる所を、止まっている車とみなす（合流できないまま進まない）
            if (route.HasLanes && !changing && laneEndAt < float.MaxValue)
                Lead(Mathf.Max(0.1f, laneEndAt - d - halfLength), 0f, false);

            float acc = Acceleration;
            float aFree = v <= v0 ? acc * (1f - Mathf.Pow(v / v0, 4f)) : -Mathf.Min(ComfortDecel * 1.5f, (v - v0) * 1.5f);
            float aInt = 0f;
            if (leadGap < float.MaxValue)
            {
                float dv = v - leadSpeed;
                float sStar = StopDistance + Mathf.Max(0f, v * Headway + v * dv / (2f * Mathf.Sqrt(acc * ComfortDecel)));
                float r = sStar / Mathf.Max(0.1f, leadGap);
                aInt = -acc * r * r;
            }
            return Mathf.Clamp(aFree + aInt, -MaxDecel, acc);
        }

        void Lead(float gap, float v, bool isCar, bool isPlayer = false)
        {
            if (gap >= leadGap) return;
            leadGap = gap;
            leadSpeed = v;
            leadIsCar = isCar;
            leadIsPlayer = isPlayer;
        }

        /// <summary>前の車を探す：同じ道の車は横位置で、それ以外（プレイヤー・ライバル・別の道の車）は前方センサーで。</summary>
        void FindLeader()
        {
            float view = ViewDistance;
            float latA = lat;
            float latB = changing ? route.LaneLateral(laneTo, d) : lat;

            foreach (TrafficCar o in route.cars)
            {
                if (o == this || !o.running || !o.isActiveAndEnabled) continue;
                float ahead = o.d - d;
                if (ahead <= 0f || ahead > view + o.halfLength + halfLength) continue;
                if (!o.Occupies(latA) && !o.Occupies(latB)) continue;
                Lead(ahead - o.halfLength - halfLength, o.speed, true);
            }

            // 前方センサー（球を飛ばす）。同じ道の車は上で見たので、それ以外だけ
            if (!sensor) return;
            Vector3 fwd = transform.forward;
            Vector3 origin = body.position + transform.up * 0.8f + fwd * (halfLength + 0.3f);
            int n = Physics.SphereCastNonAlloc(origin, 0.6f, fwd, hits, view, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Rigidbody hr = hits[i].rigidbody;
                if (hr == null || hr == body) continue;
                TrafficCar oc = hr.GetComponent<TrafficCar>();
                if (oc != null && oc.route == route) continue;
                if (route.HasLanes)
                {
                    // カーブで隣の車線の物に反応しないよう、道の上の横位置で同じ車線かを見る
                    float pd, plat;
                    if (route.Project(hr.position, d + hits[i].distance, out pd, out plat) &&
                        Mathf.Abs(plat - latA) > LaneHalf + 0.3f && Mathf.Abs(plat - latB) > LaneHalf + 0.3f) continue;
                }
                Lead(hits[i].distance, SpeedOf(hr, oc, fwd), oc != null, Player != null && hr == Player);
            }
        }

        /// <summary>横位置 l の車線に、この車がかかっているか（車線変更中は両方の車線）。</summary>
        bool Occupies(float l)
        {
            if (Mathf.Abs(lat - l) < LaneHalf) return true;
            return changing && Mathf.Abs(route.LaneLateral(laneTo, d) - l) < LaneHalf;
        }

        static float SpeedOf(Rigidbody r, TrafficCar car, Vector3 fwd)
        {
            if (car != null) return car.speed;
            RivalTruck rival = r.GetComponent<RivalTruck>();
            if (rival != null) return rival.SpeedKmh / 3.6f;
            return Mathf.Max(0f, Vector3.Dot(r.linearVelocity, fwd));
        }

        /// <summary>信号：赤（黄で止まれる距離なら黄も）なら、停止線を止まっている車とみなす。</summary>
        void SignalLeader()
        {
            if (stopDist == null) return;
            float front = d + halfLength;
            for (int i = 0; i < stopDist.Length; i++)
            {
                float dl = stopDist[i] - front;
                if (dl < -0.5f || dl > 45f) continue;
                if (stopSignal[i] == null || stopSignal[i].CanGo(stopAxis[i], dl)) continue;
                // 停止線の 1.2m 手前で止まるように（IDM は止まるときの車間を空けるので、その分を足す）
                Lead(Mathf.Max(0.1f, dl - 1.2f) + StopDistance, 0f, false);
            }
        }

        // ---- 車線変更 ----
        void UpdateLanes(float dt)
        {
            if (changing)
            {
                blend += dt / Mathf.Max(0.5f, LaneChangeTime);
                if (blend >= 1f)
                {
                    lane = laneTo;
                    changing = false;
                    blend = 0f;
                    lastChangeAt = Time.time;
                    mergeWait = 0f;
                    laneEndAt = FindLaneEnd(lane);
                    FinishSignal();
                }
                return;
            }

            // 閉じた車線の上にいて、横位置がほかの車線と重なっていれば、その車線にいることにする
            if (!route.LaneOpen(lane, d))
            {
                int k = NearestOpenLane(lat);
                if (k != lane && Mathf.Abs(route.LaneLateral(k, d) - lat) < 0.6f)
                {
                    lane = laneTo = k;
                    pendingLane = -1;
                    laneEndAt = FindLaneEnd(lane);
                }
            }

            // 車線の終わりの手前で、合流できずに待っている時間
            bool waiting = laneEndAt - d < 80f && speed < 3f;
            mergeWait = waiting ? mergeWait + dt : 0f;

            // 遅い車の後ろで詰まっている時間
            bool stuck = (leadIsCar || leadIsPlayer) && leadGap < ViewDistance * 0.6f && leadSpeed < CruiseSpeed - 2f;
            stuckTime = stuck ? stuckTime + dt : Mathf.Max(0f, stuckTime - dt * 2f);

            // 合図を出して待っている：時間が来たら、もう一度隙間を見て動き出す
            if (pendingLane >= 0)
            {
                if (Time.time >= pendingStartAt)
                {
                    if (CanChangeTo(pendingLane, pendingGapMul, pendingUrgent)) StartChange(pendingLane);
                    else if (Time.time >= pendingGiveUpAt)
                    {
                        pendingLane = -1;
                        SetSignal(Blinker.Off);
                    }
                }
                return;
            }

            if (Time.time < nextThink) return;
            // 車線がなくなりそうなときは、こまめに考える
            float interval = MergeDirection() != 0 ? Mathf.Min(0.5f, ThinkInterval) : ThinkInterval;
            nextThink = Time.time + interval * Random.Range(0.7f, 1.3f);
            Think();
        }

        void Think()
        {
            laneEndAt = FindLaneEnd(lane);

            // 1. この先で車線がなくなる（工事・事故・車線減少） → 残る車線の方へ、1 車線ずつ早めに移る。
            //    移れないまま終わりが近づいたら、終わりの手前で止まって待つ（ComputeAcceleration）。待つほど狭い隙間へも入る
            int dir = MergeDirection();
            if (dir != 0)
            {
                TryChangeLane(lane + dir, Mathf.Lerp(0.8f, 0.35f, mergeWait / 8f), true);
                return;
            }

            // 2. 後ろからプレイヤーが迫ってくる → 左へよけて道を譲る
            if (PlayerClosingBehind() && Random.value < 0.5f * P.yieldMul)
            {
                if (TryChangeLane(lane - 1, 1f))
                {
                    ThinkAbout(ThoughtTrigger.YieldToTruck);
                    return;
                }
            }

            if (Admiring) return;   // 並んで眺めている間は、自分からは車線を変えない

            // 3. 前が遅い → 右の車線から追い越す（我の強い車は左からも抜く）。抜くときは速さを上げる
            if (stuckTime > P.patience / Mathf.Max(0.05f, C.overtakeMul))
            {
                if (TryChangeLane(lane + 1, 1f) || (P.assertiveness > 0.5f && TryChangeLane(lane - 1, 1f)))
                {
                    SpeedUp(1.05f + 0.07f * P.assertiveness, 5f);
                    stuckTime = 0f;
                    if (leadIsPlayer) ThinkAbout(ThoughtTrigger.OvertakeTruck);   // 遅いのがトラックのときだけ（NPC どうしでは出さない）
                    return;
                }
            }

            // 4. 左の車線が空いていれば戻る（キープレフト）
            if (lane > 0 && Time.time - lastChangeAt > 6f && Random.value < 0.5f * P.keepLeft * C.keepLeftMul && LaneAheadIsFree(lane - 1))
                TryChangeLane(lane - 1, 1.2f);
        }

        // ---- 車線がなくなる所 ----
        const float LaneEndHorizon = 600f;

        /// <summary>車線 k が、いまの位置から先で終わる所（道の起点からの距離）。LaneEndHorizon 先まで終わらなければ MaxValue。</summary>
        float FindLaneEnd(int k)
        {
            if (!route.LaneOpen(k, d)) return d;
            float limit = Mathf.Min(route.Length, d + LaneEndHorizon);
            for (float x = d + 10f; x <= limit; x += 10f)
                if (!route.LaneOpen(k, x)) return x;
            return float.MaxValue;
        }

        /// <summary>横位置 l にいちばん近い、いま開いている車線（無ければいまの車線）。</summary>
        int NearestOpenLane(float l)
        {
            int best = lane;
            float bestD = float.MaxValue;
            for (int k = 0; k < route.LaneCount; k++)
            {
                if (!route.LaneOpen(k, d)) continue;
                float dd = Mathf.Abs(route.LaneLateral(k, d) - l);
                if (dd < bestD) { bestD = dd; best = k; }
            }
            return best;
        }

        /// <summary>
        /// いまの車線がこの先で終わり、移り始めないと間に合わないなら、残る車線の方向（-1 左・+1 右）。急がなくてよければ 0。
        /// 残る車線までの車線の数だけ、車線変更と間の時間がかかるとみて早めに動く。
        /// </summary>
        int MergeDirection()
        {
            if (route == null || !route.HasLanes || laneEndAt >= float.MaxValue) return 0;
            float remain = laneEndAt - d;
            // いまの車線が終わった先でも開いている、いちばん近い車線
            int best = -1;
            for (int steps = 1; steps < route.LaneCount && best < 0; steps++)
                foreach (int k in new[] { lane - steps, lane + steps })
                {
                    if (k < 0 || k >= route.LaneCount) continue;
                    float end = FindLaneEnd(k);
                    if (end > laneEndAt + 100f) { best = k; break; }
                }
            if (best < 0) return 0;
            int n = Mathf.Abs(best - lane);
            float perLane = Mathf.Max(speed, 8f) * (LaneChangeTime + LaneChangeCooldown * 0.4f + P.signalLead * 0.5f) + 40f;
            return remain < perLane * n + 60f ? (best > lane ? 1 : -1) : 0;
        }

        /// <summary>車線 target の前方が、自分の出したい速さで走れるくらい空いているか。</summary>
        bool LaneAheadIsFree(int target)
        {
            float tl = route.LaneLateral(target, d);
            foreach (TrafficCar o in route.cars)
            {
                if (o == this || !o.running || !o.isActiveAndEnabled || !o.Occupies(tl)) continue;
                float ahead = o.d - d;
                if (ahead > 0f && ahead < ViewDistance * 0.8f && o.speed < CruiseSpeed - 1f) return false;
            }
            return true;
        }

        /// <summary>プレイヤーが同じ車線の後ろから追いついてくるか。</summary>
        bool PlayerClosingBehind()
        {
            if (Player == null || !Player.gameObject.activeInHierarchy) return false;
            Vector3 pp = Player.position;
            float view = ViewDistance;
            if ((pp - body.position).sqrMagnitude > view * view) return false;
            float pd, plat;
            if (!route.Project(pp, d, out pd, out plat)) return false;
            if (Mathf.Abs(plat - lat) > LaneHalf) return false;
            float behind = d - pd;
            if (behind < 0f || behind > view * 0.6f) return false;
            return Vector3.Dot(Player.linearVelocity, transform.forward) > speed - 0.5f;
        }

        /// <summary>車線 target に入れる隙間があるか。前は自分が追いつく分、後ろは後ろの車が追いつく分を見込む。</summary>
        bool GapIsClear(int target, float targetLat, float gapMul)
        {
            float stop = StopDistance;
            // 同じ道の車
            foreach (TrafficCar o in route.cars)
            {
                if (o == this || !o.running || !o.isActiveAndEnabled) continue;
                bool inTarget = Mathf.Abs(o.lat - route.LaneLateral(target, o.d)) < LaneHalf || (o.changing && o.laneTo == target);
                if (!inTarget) continue;
                float rel = o.d - d;
                if (rel >= 0f)
                {
                    float front = rel - o.halfLength - halfLength;
                    if (front < (stop + Mathf.Max(0f, speed - o.speed) * 1.5f + speed * 0.4f) * gapMul) return false;
                }
                else
                {
                    float back = -rel - o.halfLength - halfLength;
                    if (back < (stop + Mathf.Max(0f, o.speed - speed) * 2.5f + o.speed * 0.4f) * gapMul) return false;
                }
            }

            // それ以外（プレイヤー・ライバル）：入る車線に箱を置いて、重なる物がないか
            float fN = (stop + speed * 0.6f) * gapMul, bN = (stop + speed * 0.9f) * gapMul;
            Vector3 center, fwd;
            route.Sample(d + (fN - bN) * 0.5f, targetLat, out center, out fwd);
            Vector3 half = new Vector3(1.3f, 1.5f, (fN + bN) * 0.5f + halfLength);
            int n = Physics.OverlapBoxNonAlloc(center + Vector3.up * 1.5f, half, overlaps, Quaternion.LookRotation(fwd, Vector3.up), ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Rigidbody r = overlaps[i].attachedRigidbody;
                if (r == null || r == body) continue;
                TrafficCar oc = r.GetComponent<TrafficCar>();
                if (oc != null && oc.route == route) continue;
                return false;
            }

            // 後ろから速いプレイヤーが来ていないか（箱より後ろでも、すぐ追いつくなら入らない）
            if (Player != null && Player.gameObject.activeInHierarchy)
            {
                float pd, plat;
                if (route.Project(Player.position, d, out pd, out plat) && Mathf.Abs(plat - targetLat) < LaneHalf + 0.5f)
                {
                    float behind = d - pd;
                    float closing = Vector3.Dot(Player.linearVelocity, fwd) - speed;
                    if (behind > 0f && behind < bN + 25f && closing > 0f && behind - closing * 3f < bN) return false;
                }
            }
            return true;
        }
    }
}
