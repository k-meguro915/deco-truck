using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 走行シーンの長距離便（実在の高速道路）。SampleScene の GameManager の高速の部分を移したもの。
    ///   ・EnterHighway：町（道・建物・車・遠景）を隠し、選んだ区間の高速を組み立てて走る（燃料・疲れの減りは高速用）
    ///   ・UpdateAutoRest：テスト用の自動運転で、燃料が少ないか疲れていたら次の SA・PA に寄る
    ///   ・GoToTown：届け先に町の届け先が付いていれば、IC を降りた先で町へ移り、下道の入口から納品場所まで走る
    /// </summary>
    public partial class DriveScene
    {
        RealHighwayBuilder.Result hw;
        CourseInfo cityCourse;
        GameObject cityRoot;
        GameObject skyline;
        NaviMap.MapData cityMap;
        CityLights city;
        float fatigueScale = 1f;
        RealHighwayBuilder.RestStop autoRest;      // 自動運転で立ち寄っている SA・PA
        bool autoRestDone;
        DestinationData townAfter;                  // IC を降りた後に走る町の届け先（無ければ null）
        int tollPaid;                               // 出口の料金所で精算した高速料金（円）

        // ---- 本物の地図の下道（RealTown）----
        /// <summary>1 便の中の世界ひとつ分（出発地の下道 → 高速 → 到着地の下道）。リプレイの区間と同じ並び。</summary>
        class Stage { public GameObject root; public CourseInfo info; }
        readonly System.Collections.Generic.List<Stage> stages = new System.Collections.Generic.List<Stage>();
        const float RealTownFarClip = 3000f;
        RealTown.Town entryTown, exitTown;
        NaviMap.MapData highwayMap;
        float aheadDistance;                        // いま走っている世界の先に残っている道のり（m）
        bool switching;

        /// <summary>リプレイの区間 i の世界（本物の地図の下道が無い便は null）。</summary>
        CourseInfo StageAt(int i, int count)
        {
            return stages.Count > 1 && stages.Count == count && i >= 0 && i < count ? stages[i].info : null;
        }

        /// <summary>町のコースを覚えておく（高速から町へ移るときに戻すため）。</summary>
        void RememberTown()
        {
            cityCourse = course;
            Transform cr = transform.Find("Course");
            cityRoot = cr != null ? cr.gameObject : null;
            cityMap = NaviMap.Capture();
            TruckController.FuelScale = 1f;
        }

        void EnterHighway()
        {
            HighwayRoute r = HighwayRoute.Load(job.highwayRoute);
            if (r == null || job.fromJoint < 0 || job.toJoint < 0 || job.fromJoint >= r.Joints.Count || job.toJoint >= r.Joints.Count)
            {
                Debug.LogWarning("[DriveScene] 長距離便「" + job.name + "」の路線データ（" + job.highwayRoute + "）か IC が見つからないので、町を走ります。");
                return;
            }
            cityCourse.StopTraffic();
            if (cityRoot != null) cityRoot.SetActive(false);
            if (skyline != null) skyline.SetActive(false);
            Material[] rm = CourseBuilder.RoadMaterials;
            hw = RealHighwayBuilder.Build(transform, r, job.fromJoint, job.toJoint, rm[0], rm.Length > 1 ? rm[1] : rm[0]);
            hw.streamer.Truck = truck.transform;
            tollPaid = 0;
            TollBar.Passed = OnTollPassed;
            autoRest = null;
            course = hw.info;
            if (sceneCamera != null) sceneCamera.farClipPlane = 6000f;
            TruckController.FuelScale = 0.3f;
            fatigueScale = 0.22f;
            townAfter = HighwayJobs.Town(DestinationCatalog.Get(job.destinationId));

            // 本物の地図の下道がある IC：出発地・到着地の下道を作っておき、走る順に入れ替える
            highwayMap = NaviMap.Capture();
            stages.Clear();
            entryTown = RealTown.Build(transform, r.Joints[job.fromJoint].Label, true);
            exitTown = townAfter == null ? RealTown.Build(transform, r.Joints[job.toJoint].Label, false) : null;
            if (entryTown != null) stages.Add(new Stage { root = entryTown.root, info = entryTown.info });
            stages.Add(new Stage { root = hw.root, info = hw.info });
            if (exitTown != null)
            {
                stages.Add(new Stage { root = exitTown.root, info = exitTown.info });
                exitTown.root.SetActive(false);
                aheadDistance += exitTown.Length;
            }
            if (entryTown != null)
            {
                hw.root.SetActive(false);
                course = entryTown.info;
                NaviMap.Restore(entryTown.map);
                if (sceneCamera != null) sceneCamera.farClipPlane = RealTownFarClip;
                aheadDistance += hw.info.routeDist[hw.info.routeDist.Length - 1];
            }
        }

        /// <summary>出発地の下道の終わり（本線に入って流れに乗った所）まで来たら、高速の世界へ入れ替える。</summary>
        void UpdateStage()
        {
#if UNITY_EDITOR
            // 動作確認用（エディターだけ）：End キーで、出発地の下道 → 本線、本線 → 出口の料金所の先へ飛ぶ
            UnityEngine.InputSystem.Keyboard kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.endKey.wasPressedThisFrame && !switching && hw != null)
            {
                if (entryTown != null && course == entryTown.info)
                    StartCoroutine(SwitchStage(hw.info, hw.root, highwayMap, HighwayJoinIndex(), 6000f, "東名高速　本線"));
                else OnTollPassed(true);
                return;
            }
#endif
            if (switching || entryTown == null || course != entryTown.info) return;
            if (course.Remaining(truck.transform.position) > 45f) return;
            StartCoroutine(SwitchStage(hw.info, hw.root, highwayMap, HighwayJoinIndex(), 6000f, "東名高速　本線"));
        }

        /// <summary>高速の道筋のうち、合流し終わって本線を走っている点の番号。</summary>
        int HighwayJoinIndex()
        {
            int i = hw.info.cues.Count > 0 ? hw.info.cues[0].index : 0;   // 最初の案内 =「本線に合流」
            float to = hw.info.routeDist[i] + 260f;
            while (i < hw.info.route.Length - 2 && hw.info.routeDist[i] < to) i++;
            return i;
        }

        /// <summary>
        /// 走りながら世界を入れ替える：画面を短く暗くして、次の世界の道筋の at 番目の点へ、同じ速さのまま移す。
        /// </summary>
        System.Collections.IEnumerator SwitchStage(CourseInfo next, GameObject nextRoot, NaviMap.MapData map, int at, float farClip, string toastText)
        {
            switching = true;
            CanvasGroup cover = Cover();
            for (float t = 0f; t < 0.22f; t += Time.unscaledDeltaTime) { cover.alpha = t / 0.22f; yield return null; }
            cover.alpha = 1f;
            yield return null;
            if (phase == Phase.Driving)
            {
                float speed = Mathf.Max(0f, truck.ForwardSpeed);
                bool auto = truck.Autopilot;
                bool toHighway = next == hw.info;
                course.StopTraffic();
                foreach (Stage s in stages) if (s.root != null) s.root.SetActive(s.root == nextRoot);
                course = next;
                NaviMap.Restore(map);
                if (sceneCamera != null) sceneCamera.farClipPlane = farClip;
                TruckController.FuelScale = toHighway ? 0.3f : 1f;
                fatigueScale = toHighway ? 0.22f : 1f;
                aheadDistance = toHighway && exitTown != null ? exitTown.Length : 0f;

                Vector3 p = next.route[at], fwd = next.route[Mathf.Min(at + 2, next.route.Length - 1)] - p;
                fwd.y = 0f;
                truck.SetParked(true);
                truck.Place(p + Vector3.up * 0.05f, Quaternion.LookRotation(fwd.normalized));
                truck.SetParked(false);
                truck.Body.linearVelocity = fwd.normalized * speed;
                next.StartTraffic();
                recorder.NewSegment(next.traffic, toHighway);
                truck.AutoRoute = next.route;
                truck.AutoSpeed = next.routeSpeed;
                truck.AutoStopIndex = next.routeStopIndex;
                truck.AutoStopSignal = next.routeStopSignal;
                truck.AutoStopAxis = next.routeStopAxis;
                truck.Autopilot = auto;

                if (navi != null) Destroy(navi.gameObject);
                navi = NaviMap.Create(transform, course, truck.transform);
                navi.Active = true;
                if (naviMap != null) naviMap.texture = navi.MapTexture;
                ShowNaviInCab();
                EnvironmentPreset preset = TimeOfDay.Preset;
                if (environment != null) environment.Apply(preset);
                if (rainFx != null) rainFx.SetWeather(state.weather);
                city = CityLights.Apply(transform, preset != null ? preset.cityLights : 1f, truck.transform);
                remainingTimer = 0f;
                remainingDistance = course.Remaining(p) + aheadDistance;
                cam.Snap();
                if (!toHighway) { hw = null; autoRest = null; }
                ShowToast(toastText);
            }
            yield return null;
            yield return null;
            for (float t = 0f; t < 0.3f; t += Time.unscaledDeltaTime) { cover.alpha = 1f - t / 0.3f; yield return null; }
            Destroy(cover.gameObject);
            switching = false;
        }

        static CanvasGroup Cover()
        {
            GameObject go = new GameObject("StageCover");
            Canvas c = go.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 500;
            CanvasGroup g = go.AddComponent<CanvasGroup>();
            g.blocksRaycasts = false;
            g.alpha = 0f;
            GameObject q = new GameObject("Black");
            q.transform.SetParent(go.transform, false);
            UnityEngine.UI.Image img = q.AddComponent<UnityEngine.UI.Image>();
            img.color = Color.black;
            RectTransform rt = img.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return g;
        }

        /// <summary>
        /// 料金所の ETC バーを通ったとき。入口では知らせるだけ、出口で高速料金を所持金から引く（1 便に 1 回）。
        /// 引いた額は結果の精算に「高速料金」として出る。
        /// </summary>
        void OnTollPassed(bool exit)
        {
            if (phase != Phase.Driving || hw == null) return;
            if (!exit)
            {
                ShowToast("ETC　ピンポーン　高速に入った（料金は出口の料金所で精算）");
                return;
            }
            if (hw.tollYen <= 0) LeaveToRealTown();
            if (tollPaid > 0 || hw.tollYen <= 0) return;
            tollPaid = hw.tollYen;
            state.money -= tollPaid;
            ShowToast("ETC　高速料金 " + FlowUI.Yen(tollPaid) + " を精算した");
            LeaveToRealTown();
        }

        /// <summary>出口の料金所を通ったら、本物の地図の下道（あれば）へ入れ替える。</summary>
        void LeaveToRealTown()
        {
            if (exitTown == null || switching || hw == null || phase != Phase.Driving) return;
            StartCoroutine(SwitchStage(exitTown.info, exitTown.root, exitTown.map, 2, RealTownFarClip, job.destLabel + " を降りた。" + job.destPlace + " まで下道を走る"));
        }

        /// <summary>IC を降りた先で、高速を片づけて町へ移る。下道の入口に置き直し、町の届け先の道筋で続きを走る。</summary>
        void GoToTown()
        {
            if (tollPaid == 0) OnTollPassed(true);   // 出口のバーの脇を抜けても、高速を降りたら精算する
            DestinationData town = townAfter;
            townAfter = null;
            if (hw != null && hw.root != null) DropHighway(hw.root);   // 記録中なら、リプレイのために隠して残す
            hw = null;
            autoRest = null;
            course = cityCourse;
            if (cityRoot != null) cityRoot.SetActive(true);
            if (skyline != null) skyline.SetActive(true);
            if (sceneCamera != null) sceneCamera.farClipPlane = 1400f;
            TruckController.FuelScale = 1f;
            fatigueScale = 1f;
            NaviMap.Restore(cityMap);
            course.Select(Mathf.Clamp(town.courseIndex, 0, Mathf.Max(0, course.destinations.Count - 1)));

            // 町の道筋のうち、下道の入口（架空の高速の出口ランプを降りきった所）から走る
            int i = TownStartIndex(course.route);
            Vector3 p = course.route[i];
            Vector3 fwd = course.route[Mathf.Min(i + 1, course.route.Length - 1)] - p;
            fwd.y = 0f;
            truck.SetParked(true);
            truck.Place(p, Quaternion.LookRotation(fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward));
            truck.SetParked(false);
            course.StartTraffic();
            recorder.NewSegment(course.traffic, false);   // リプレイ：ここから町の区間
            truck.AutoRoute = course.route;
            truck.AutoSpeed = course.routeSpeed;
            truck.AutoStopIndex = course.routeStopIndex;
            truck.AutoStopSignal = course.routeStopSignal;
            truck.AutoStopAxis = course.routeStopAxis;

            // 地図・空・街の明かりを町に合わせ直す
            if (navi != null) Destroy(navi.gameObject);
            navi = NaviMap.Create(transform, course, truck.transform);
            navi.Active = true;
            if (naviMap != null) naviMap.texture = navi.MapTexture;
            ShowNaviInCab();
            EnvironmentPreset preset = TimeOfDay.Preset;
            if (environment != null) environment.Apply(preset);
            if (rainFx != null) rainFx.SetWeather(state.weather);
            city = CityLights.Apply(transform, preset != null ? preset.cityLights : 1f, truck.transform);

            remainingTimer = 0f;
            remainingDistance = course.Remaining(p);
            cam.Snap();
            ShowToast(job.destLabel + " を降りた。" + town.placeName + " まで下道を走る");
        }

        /// <summary>町の道筋のうち、下道に入る最初の点の番号。</summary>
        static int TownStartIndex(Vector3[] route)
        {
            for (int i = 0; i < route.Length - 1; i++)
                if (route[i].z >= TownBuilder.StartZ - 0.5f) return i;
            return 0;
        }

        /// <summary>テスト用の自動運転：燃料が少ないか疲れていたら、次の SA・PA に寄る（給油は SA だけ）。</summary>
        void UpdateAutoRest()
        {
            if (hw == null || !truck.Autopilot) return;
            if (autoRest == null)
            {
                foreach (RealHighwayBuilder.RestStop r in hw.rests)
                {
                    float ahead = r.sDiverge - hw.streamer.PlayerS;
                    if (ahead < 260f || ahead > 700f || r.route == null) continue;
                    bool needFuel = r.fuel && state.fuel < 10f;
                    bool needRest = state.fatigue > 50f;
                    if (!needFuel && !needRest) continue;
                    autoRest = r;
                    autoRestDone = false;
                    truck.AutoRoute = r.route;
                    truck.AutoSpeed = r.speed;
                    ShowToast("自動運転：" + r.label + "に寄ります（" + (needFuel ? "給油" : "休憩") + "）");
                    break;
                }
                return;
            }
            // 給油・休憩が終わったら出発
            if (!autoRestDone)
            {
                ServiceZone z = ServiceZone.Current;
                bool done = z != null && truck.SpeedKmh < 2f &&
                    (z.kind == ServiceZone.Kind.Fuel ? state.fuel >= state.TankLiters - 0.05f : state.fatigue <= 0.5f);
                if (done)
                {
                    autoRestDone = true;
                    truck.AutoSpeed = autoRest.resumeSpeed;
                    ShowToast("自動運転：本線に戻ります");
                }
            }
            if (hw.streamer.PlayerS > autoRest.sMerge + 220f) autoRest = null;
        }
    }
}
