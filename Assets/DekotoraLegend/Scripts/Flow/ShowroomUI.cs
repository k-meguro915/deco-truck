using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using Text = UnityEngine.UI.Text;
using Button = UnityEngine.UI.Button;

namespace DekotoraLegend
{
    /// <summary>
    /// トラックを止めて見せる画面（Garage のカスタマイズと Shop）で共通に使うもの。
    /// 止めたトラックとカメラの用意、ステータスの表示、パーツの1行の中身、ボタンの文字など。
    /// </summary>
    public static class ShowroomUI
    {
        // =====================================================================
        // トラックとカメラ
        // =====================================================================
        /// <summary>今の装備と見た目でトラックを組み立て、spot に止める。</summary>
        public static TruckController BuildParkedTruck(Transform parent, Transform spot, MainGameManager gm)
        {
            return BuildParkedTruck(parent, spot != null ? spot.position : Vector3.zero, spot != null ? spot.rotation : Quaternion.identity, gm, gm.State);
        }

        static TruckController BuildParkedTruck(Transform parent, Vector3 pos, Quaternion rot, MainGameManager gm, PlayerState state)
        {
            TruckController truck = TruckController.Create(parent, state.Equipped<TruckTypePart>(PartCategory.Chassis));
            truck.SetParked(true);
            truck.Place(pos, rot);
            SignPainter painter = SignPainter.Create(parent);
            painter.Custom = CustomDesign.Load();
            TruckStyler styler = TruckStyler.Attach(truck, painter);
            styler.Apply(gm.Look);
            DecoLightShow.Attach(truck, styler);
            TruckSignals.Attach(truck).SetHorn(state.Equipped<HornPart>(PartCategory.Horn));
            truck.ApplyLoadout(state, null, LoadBalance.Center, false);
            return truck;
        }

        /// <summary>装備を変えたあと、トラックの見た目（パーツ・重さ・ホーン）を合わせる。</summary>
        /// <remarks>
        /// 車種（荷台の長さ）を替えたときは、トラックを作り直して新しいトラックを返す。
        /// 呼ぶ側は返ってきたトラックに持ち替え、カメラなどの向け先も直すこと（作り直さなければ同じトラックが返る）。
        /// </remarks>
        public static TruckController RefreshTruck(TruckController truck, PlayerState state)
        {
            if (truck == null) return null;
            TruckTypePart want = state.Equipped<TruckTypePart>(PartCategory.Chassis);
            if (!truck.IsType(want))
            {
                Transform t = truck.transform;
                TruckController rebuilt = BuildParkedTruck(t.parent, t.position, t.rotation, MainGameManager.Instance, state);
                TruckStyler oldStyler = truck.GetComponent<TruckStyler>();
                if (oldStyler != null && oldStyler.Painter != null) Object.Destroy(oldStyler.Painter.gameObject);
                Object.Destroy(truck.gameObject);
                return rebuilt;
            }
            truck.ApplyLoadout(state, null, LoadBalance.Center, false);
            TruckSignals signals = truck.GetComponent<TruckSignals>();
            if (signals != null) signals.SetHorn(state.Equipped<HornPart>(PartCategory.Horn));
            return truck;
        }

        /// <summary>作り直したトラックに、ショールームのカメラを向け直す。</summary>
        public static void Retarget(ChaseCamera cam, TruckController truck)
        {
            if (cam == null || truck == null) return;
            cam.target = truck.transform;
            cam.targetBody = truck.Body;
        }

        /// <summary>トラックのまわりを回って見せるカメラ（右ドラッグで回る）。</summary>
        public static ChaseCamera SetupCamera(Camera sceneCamera, TruckController truck, GarageView view)
        {
            if (sceneCamera == null) sceneCamera = Camera.main;
            if (sceneCamera == null || truck == null) return null;
            ChaseCamera cam = sceneCamera.GetComponent<ChaseCamera>();
            if (cam == null) cam = sceneCamera.gameObject.AddComponent<ChaseCamera>();
            cam.target = truck.transform;
            cam.targetBody = truck.Body;
            cam.cam = sceneCamera;
            cam.mode = CameraMode.Garage;
            cam.garageView = view;
            return cam;
        }

        /// <summary>右ドラッグでカメラを回す（毎フレーム呼ぶ）。</summary>
        public static void OrbitCamera(ChaseCamera cam)
        {
            if (cam != null && GameInput.RightMouseHeld) cam.garageYaw += GameInput.LookDelta.x * 1.5f;
        }

        // =====================================================================
        // ステータス
        // =====================================================================
        /// <summary>ステータス6項目（速度・ハンドリング・重量・かっこよさ・燃料・燃費 の順）を表示する。</summary>
        public static void ShowStats(StatRowView[] rows, PlayerState state, float cargoKg)
        {
            TruckStats st = state.Stats(cargoKg);
            SetStat(rows, 0, st.SpeedBar, "最高 " + st.topSpeedKmh.ToString("F0") + " km/h");
            SetStat(rows, 1, st.handling / 100f, st.handling + " / 100");
            SetStat(rows, 2, st.MassBar, (st.massKg / 1000f).ToString("F2") + " t");
            SetStat(rows, 3, st.LooksBar, st.looks.ToString());
            SetStat(rows, 4, st.TankBar, state.fuel.ToString("F1") + " / " + st.tankLiters.ToString("F0") + " L");
            SetStat(rows, 5, st.efficiency / 100f, st.efficiency + " / 100");
        }

        static void SetStat(StatRowView[] rows, int i, float v, string label)
        {
            if (rows != null && i < rows.Length && rows[i] != null) rows[i].Set(v, label);
        }

        /// <summary>一部のカテゴリの装備を入れ替えたときのステータス（入れ替えはすぐ戻す。値が null なら外す）。</summary>
        public static TruckStats StatsWith(PlayerState state, Dictionary<PartCategory, CustomPart> swap, float cargoKg)
        {
            Dictionary<PartCategory, CustomPart> keep = new Dictionary<PartCategory, CustomPart>();
            foreach (KeyValuePair<PartCategory, CustomPart> kv in swap)
            {
                keep[kv.Key] = state.Equipped(kv.Key);
                if (kv.Value != null) state.Equip(kv.Value); else state.Unequip(kv.Key);
            }
            TruckStats st = state.Stats(cargoKg);
            foreach (KeyValuePair<PartCategory, CustomPart> kv in keep)
            {
                if (kv.Value != null) state.Equip(kv.Value); else state.Unequip(kv.Key);
            }
            return st;
        }

        /// <summary>ステータスの名前（ShowStats と同じ順）。</summary>
        public static readonly string[] StatNames = { "速度", "ハンドリング", "重量", "かっこよさ", "燃料", "燃費" };

        /// <summary>
        /// ステータス6項目を「前 → 後」で表示する（ショップの試着・選んだパーツとの比べ）。
        /// バーは後の値。前と後が違う項目は、良くなれば緑・悪くなれば赤で後の値を出す。
        /// </summary>
        public static void ShowStatsCompare(StatRowView[] rows, PlayerState state, TruckStats before, TruckStats after)
        {
            if (rows == null) return;
            for (int i = 0; i < rows.Length && i < StatNames.Length; i++)
            {
                if (rows[i] == null) continue;
                float b = StatNumber(before, i), a = StatNumber(after, i);
                // 付けたあとの値と、増える・減る量を1行で出す
                string label = StatShort(after, state, i);
                if (Mathf.Abs(a - b) > 0.005f)
                {
                    bool better = i == 2 ? a < b : a > b;   // 重量だけは軽い方が良い
                    float d = a - b;
                    label += " <color=" + (better ? "#7FE0A0" : "#FF9B8A") + ">" + (d > 0f ? "+" : "-")
                        + Mathf.Abs(d).ToString(i == 2 ? "F2" : "F0") + "</color>";
                }
                rows[i].Set(StatBar(after, i), label);
            }
        }

        static float StatNumber(TruckStats st, int i)
        {
            switch (i)
            {
                case 0: return st.topSpeedKmh;
                case 1: return st.handling;
                case 2: return st.massKg / 1000f;
                case 3: return st.looks;
                case 4: return st.tankLiters;
                default: return st.efficiency;
            }
        }

        static float StatBar(TruckStats st, int i)
        {
            switch (i)
            {
                case 0: return st.SpeedBar;
                case 1: return st.handling / 100f;
                case 2: return st.MassBar;
                case 3: return st.LooksBar;
                case 4: return st.TankBar;
                default: return st.efficiency / 100f;
            }
        }

        /// <summary>横に並べる小さい枠に入る短い書き方。</summary>
        static string StatShort(TruckStats st, PlayerState state, int i)
        {
            switch (i)
            {
                case 0: return st.topSpeedKmh.ToString("F0") + " km/h";
                case 1: return st.handling.ToString();
                case 2: return (st.massKg / 1000f).ToString("F2") + " t";
                case 3: return st.looks.ToString();
                case 4: return st.tankLiters.ToString("F0") + " L";
                default: return st.efficiency.ToString();
            }
        }

        /// <summary>車高と車幅（低すぎ・広すぎは注意の色）。</summary>
        public static string SizeLine(PlayerState state)
        {
            string clr = state.Clearance < 0.25f ? "<color=#ff8866>（低い：段差・坂は徐行）</color>" : "";
            string wid = state.Width > Tuning.BaseWidth + 0.01f ? "<color=#ff8866>（広い：工事の狭路に注意）</color>" : "";
            return "車高 " + (state.Clearance * 100f).ToString("F0") + " cm" + clr + "　車幅 " + state.Width.ToString("F1") + " m" + wid;
        }

        // =====================================================================
        // パーツの一覧
        // =====================================================================
        /// <summary>一覧に並べるカテゴリ（見た目の細かいカスタム＝ InGarage のものは SampleScene だけなので除く）。</summary>
        public static IEnumerable<PartCategory> ListedCategories()
        {
            foreach (PartCategory c in PartCategories.All)
                if (!PartCategories.InGarage(c)) yield return c;
        }

        /// <summary>カテゴリの見出しを置く（性能パーツの最初には区切りも置く）。</summary>
        public static void AddSection(Text sectionLabelPrefab, RectTransform list, PartCategory c)
        {
            if (c == PartCategory.Engine)
                Object.Instantiate(sectionLabelPrefab, list).text = "<color=#9fe8ff>― 性能パーツ（見た目は変わらない）―</color>";
            Object.Instantiate(sectionLabelPrefab, list).text = "【" + PartCategories.Name(c) + "】";
        }

        /// <summary>パーツの1行の、変わらない中身（効果・メリット・デメリット）を入れる。</summary>
        public static void FillPartRow(PartItemView v, CustomPart p)
        {
            string fx = p.EffectText;
            v.effectText.gameObject.SetActive(true);
            v.effectText.text = fx;
            bool hasMerit = !string.IsNullOrEmpty(p.merit) || !string.IsNullOrEmpty(p.demerit);
            v.meritText.gameObject.SetActive(hasMerit);
            v.meritText.text = "▲ " + p.merit + "\n<color=#ff8866>▼ " + p.demerit + "</color>";
            UiTheme.ApplyTo(v.gameObject);
        }

        // =====================================================================
        // 画面の部品
        // =====================================================================
        /// <summary>一覧の中身を全部消す。</summary>
        public static void Clear(RectTransform list)
        {
            if (list == null) return;
            for (int i = list.childCount - 1; i >= 0; i--)
            {
                GameObject child = list.GetChild(i).gameObject;
                child.SetActive(false);   // 今のフレームの並べ直しに入れない
                Object.Destroy(child);
            }
        }

        /// <summary>ボタンの文字と押せるかどうか（押せないときも選ぶことはできる。UiLock）。</summary>
        public static void SetButton(Button b, string label, bool canPress)
        {
            if (b == null) return;
            UiLock.Set(b, !canPress);
            Text t = b.GetComponentInChildren<Text>(true);
            if (t == null) return;
            t.text = label;
            // 押せないときの色は UiButtonSkin が付ける
        }

        /// <summary>ゲームパッド・キーボードで選べるように、パネルの最初の押せるものを選ぶ（押せるものが無ければ、最初の選べるもの）。</summary>
        public static void SelectFirst(GameObject panel)
        {
            if (EventSystem.current == null || panel == null) return;
            UnityEngine.UI.Selectable first = null;
            foreach (UnityEngine.UI.Selectable sel in panel.GetComponentsInChildren<UnityEngine.UI.Selectable>())
            {
                if (!sel.IsInteractable() || sel is UnityEngine.UI.Scrollbar) continue;
                if (first == null) first = sel;
                if (UiLock.IsLocked(sel)) continue;
                first = sel;
                break;
            }
            if (first != null) EventSystem.current.SetSelectedGameObject(first.gameObject);
        }
    }
}
