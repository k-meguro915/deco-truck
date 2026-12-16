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
            foreach (TrafficCar car in cityCourse.traffic) car.running = false;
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
            if (tollPaid > 0 || hw.tollYen <= 0) return;
            tollPaid = hw.tollYen;
            state.money -= tollPaid;
            ShowToast("ETC　高速料金 " + FlowUI.Yen(tollPaid) + " を精算した");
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
            foreach (TrafficCar car in course.traffic)
            {
                car.ResetCar();
                car.running = true;
            }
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
