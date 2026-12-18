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

        [Header("補正")]
        public VehicleCategory category;
        public DriverPersonality personality;

        [Header("走る道")]
        public bool loop = true;
        public bool running;
        [Tooltip("前の車を見るか（対向車線の見た目だけの車は見ない）")]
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

        // =====================================================================
        // 状態
        // =====================================================================
        /// <summary>走る道。</summary>
        public TrafficRoute Route { get { return route; } }
        /// <summary>道筋の始まりから走った距離。</summary>
        public float Traveled { get { return d; } }
        /// <summary>いまの速さ（m/s）。</summary>
        public float Speed { get { return speed; } }
        /// <summary>いまの横位置（道の中心から右がプラス）。</summary>
        public float Lateral { get { return lat; } }
        /// <summary>いまの車線（車線変更中は元の車線）。</summary>
        public int Lane { get { return lane; } }
        public bool ChangingLane { get { return changing; } }
        /// <summary>ブレーキランプが点いているか（リプレイの記録に使う）。</summary>
        public bool Braking { get { return braking; } }

        const float LaneHalf = 1.9f;   // 横位置がこれより近い車は同じ車線にいる

        TrafficRoute route;
        Rigidbody body;
        float halfLength = 2.1f;
        Material tailMat;
        bool braking;

        float d;              // 道の起点から走った距離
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
        bool leadIsCar;

        // 譲る・速さを上げる
        float yieldUntil = -1f, yieldSpeed;
        float boostUntil = -1f, boostMul = 1f;
        float yieldLaneTriedAt = -100f;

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
        public void Setup(Rigidbody rb, TrafficRoute route, int lane, float cruiseSpeed, bool loop, float halfLength, Material tailLamp,
            VehicleCategory category, DriverPersonality personality)
        {
            body = rb;
            this.cruiseSpeed = cruiseSpeed;
            this.loop = loop;
            this.halfLength = halfLength;
            tailMat = tailLamp;
            this.category = category;
            this.personality = personality;
            homeLane = lane;
            SetRoute(route);
            if (body != null) body.mass = Mass;
        }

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

        /// <summary>startDistance の位置から走り直す。</summary>
        public void ResetCar()
        {
            PlaceAt(startDistance);
        }

        void PlaceAt(float distance)
        {
            gameObject.SetActive(true);
            if (route == null) return;
            speed = CruiseSpeed;
            d = Mathf.Clamp(distance, 0f, Mathf.Max(0f, route.Length - 0.01f));
            lane = laneTo = Mathf.Clamp(homeLane, 0, route.LaneCount - 1);
            changing = false;
            blend = 0f;
            stuckTime = 0f;
            yieldUntil = boostUntil = -1f;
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
            if (body != null) body.interpolation = RigidbodyInterpolation.None;
        }

        public void EndReplay()
        {
            if (body != null) body.interpolation = RigidbodyInterpolation.Interpolate;
            running = false;   // 走り終えた後なので、走らせ直さない
        }

        public void ApplyReplay(Vector3 pos, Quaternion rot, bool active, bool brake)
        {
            if (gameObject.activeSelf != active) gameObject.SetActive(active);
            if (!active) return;
            transform.SetPositionAndRotation(pos, rot);
            if (body != null) { body.position = pos; body.rotation = rot; }
            SetBrakeLamp(brake);
        }

        void SetBrakeLamp(bool on)
        {
            if (on == braking) return;
            braking = on;
            if (tailMat != null && tailMat.HasProperty("_EmissionColor"))
                tailMat.SetColor("_EmissionColor", new Color(1f, 0.05f, 0.03f) * (braking ? 9f : 2.5f));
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
            return Random.value < Mathf.Clamp(baseChance * P.yieldMul, 0.03f, 0.97f);
        }

        /// <summary>
        /// 道を譲る：しばらく速さを落として車間を空ける。awayDir（-1 左・+1 右）へ車線を空けられれば、そちらへ移ることもある。
        /// 譲っている間は毎フレーム呼んでよい。
        /// </summary>
        public void YieldTo(float playerSpeed, int awayDir = 0)
        {
            yieldSpeed = Mathf.Max(2f, playerSpeed - YieldMargin);
            yieldUntil = Time.time + 0.6f;
            boostUntil = -1f;
            // 隣の車線へよけて、まるごと空ける（譲りやすい性格ほどよくやる）。1 回の譲りで 1 度だけ試す
            if (awayDir != 0 && route != null && route.HasLanes && !changing && Time.time - yieldLaneTriedAt > 8f)
            {
                yieldLaneTriedAt = Time.time;
                if (Random.value < 0.3f * P.yieldMul) TryChangeLane(lane + awayDir, 1f);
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

        /// <summary>隣の車線（target）へ移る。隙間が足りない・車線が閉じているときは移らずに false。gapMul が小さいほど狭い隙間へも入る。</summary>
        public bool TryChangeLane(int target, float gapMul)
        {
            if (route == null || !route.HasLanes || changing) return false;
            if (target < 0 || target >= route.LaneCount || target == lane) return false;
            float ahead = speed * LaneChangeTime + 20f;
            if (!route.LaneOpen(target, d) || !route.LaneOpen(target, d + ahead)) return false;
            float targetLat = route.LaneLateral(target, d);
            if (Mathf.Abs(targetLat - lat) < 1.5f) return false;   // 車線が寄り合っていて、移っても同じ所
            if (!GapIsClear(target, targetLat, P.laneGapMul * gapMul)) return false;
            laneTo = target;
            blend = 0f;
            changing = true;
            return true;
        }

        // =====================================================================
        // 毎フレーム
        // =====================================================================
        void FixedUpdate()
        {
            if (!running || route == null) return;
            float dt = Time.fixedDeltaTime;

            if (route.HasLanes) UpdateLanes(dt);

            float a = ComputeAcceleration();
            SetBrakeLamp(a < -1f || (speed < 0.5f && a < 0.1f && leadGap < StopDistance + 3f));
            speed = Mathf.Max(0f, speed + a * dt);

            d += speed * dt;
            if (d >= route.Length)
            {
                if (loop) PlaceAt(0f);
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
            if (SpeedCap != null) v0 = Mathf.Min(v0, SpeedCap(body.position));
            if (Time.time < yieldUntil) v0 = Mathf.Min(v0, yieldSpeed);
            v0 = Mathf.Max(0.1f, v0);

            leadGap = float.MaxValue;
            leadSpeed = 0f;
            leadIsCar = false;
            if (sensor) FindLeader();
            SignalLeader();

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

        void Lead(float gap, float v, bool isCar)
        {
            if (gap >= leadGap) return;
            leadGap = gap;
            leadSpeed = v;
            leadIsCar = isCar;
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
                Lead(hits[i].distance, SpeedOf(hr, oc, fwd), oc != null);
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
                }
                return;
            }

            // 遅い車の後ろで詰まっている時間
            bool stuck = leadIsCar && leadGap < ViewDistance * 0.6f && leadSpeed < CruiseSpeed - 2f;
            stuckTime = stuck ? stuckTime + dt : Mathf.Max(0f, stuckTime - dt * 2f);

            if (Time.time < nextThink) return;
            nextThink = Time.time + ThinkInterval * Random.Range(0.7f, 1.3f);
            Think();
        }

        void Think()
        {
            // 1. この先で車線がなくなる（工事・事故・車線減少） → 開いている隣の車線へ。急ぐので狭い隙間でも入る
            if (!route.LaneOpen(lane, d + speed * 5f + 40f) && route.LaneOpen(lane, d))
            {
                if (TryChangeLane(lane + 1, 0.6f) || TryChangeLane(lane - 1, 0.6f)) return;
            }

            // 2. 後ろからプレイヤーが迫ってくる → 左へよけて道を譲る
            if (PlayerClosingBehind() && Random.value < 0.5f * P.yieldMul)
            {
                if (TryChangeLane(lane - 1, 1f)) return;
            }

            // 3. 前が遅い → 右の車線から追い越す（我の強い車は左からも抜く）。抜くときは速さを上げる
            if (stuckTime > P.patience / Mathf.Max(0.05f, C.overtakeMul))
            {
                if (TryChangeLane(lane + 1, 1f) || (P.assertiveness > 0.5f && TryChangeLane(lane - 1, 1f)))
                {
                    SpeedUp(1.05f + 0.07f * P.assertiveness, 5f);
                    stuckTime = 0f;
                    return;
                }
            }

            // 4. 左の車線が空いていれば戻る（キープレフト）
            if (lane > 0 && Time.time - lastChangeAt > 6f && Random.value < 0.5f * P.keepLeft * C.keepLeftMul && LaneAheadIsFree(lane - 1))
                TryChangeLane(lane - 1, 1.2f);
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
