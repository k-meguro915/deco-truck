using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// ショップでトラックを見せる場所と時間帯を切り替える（ShopScene が使う）。
    ///   ・場所（ShopSpot）を1つだけ表示し、トラックをその場所に止め、カメラも一緒に動かす
    ///   ・屋外の場所では時間帯（朝・昼・夕方・夜）を選べる。空・光・霧・映り込み・画面の仕上げは環境プリセット
    ///     （ShopSpot.PresetFor）を SceneEnvironment でかける
    ///   ・場所ごとに、最後に選んだ時間帯を覚えておく
    ///   ・場所を変えたときはすぐ、時間帯を変えたときはなめらかに移る（場所の明かりも一緒に）
    /// 走行の時間帯の設定（TimeOfDay.Current と保存した値）は変えない。シーンを出れば環境の設定は元に戻る。
    /// </summary>
    public class ShopEnvironment : MonoBehaviour
    {
        public ShopSpot[] spots;
        [Tooltip("プリセットをかけるシーンの環境の置き場")]
        public SceneEnvironment scene;
        public Camera cam;
        public TruckController truck;

        int current = -1;
        TimeOfDay.Mode[] times;

        public int Current { get { return current; } }
        public ShopSpot CurrentSpot { get { return current >= 0 && spots != null && current < spots.Length ? spots[current] : null; } }
        public TimeOfDay.Mode CurrentTime { get { return current >= 0 ? times[current] : TimeOfDay.Mode.Night; } }
        public int Count { get { return spots != null ? spots.Length : 0; } }

        /// <summary>今の場所と時間帯の名前（「港の岸壁・夕方」など）。</summary>
        public string Label
        {
            get
            {
                ShopSpot s = CurrentSpot;
                if (s == null) return "";
                return s.indoor ? s.displayName : s.displayName + "・" + TimeOfDay.Names[(int)CurrentTime];
            }
        }

        /// <summary>最初の場所を表示する（ほかの場所は隠す）。</summary>
        public void Begin()
        {
            if (Count == 0) return;
            if (scene != null)
            {
                scene.Changed -= OnChanged;
                scene.Changed += OnChanged;
            }
            times = new TimeOfDay.Mode[spots.Length];
            for (int i = 0; i < spots.Length; i++) times[i] = spots[i] != null ? spots[i].defaultTime : TimeOfDay.Mode.Night;
            Select(0);
        }

        /// <summary>場所を選ぶ。</summary>
        public void Select(int index)
        {
            if (Count == 0) return;
            index = ((index % spots.Length) + spots.Length) % spots.Length;
            if (spots[index] == null) return;
            for (int i = 0; i < spots.Length; i++)
                if (spots[i] != null) spots[i].gameObject.SetActive(i == index);
            // 場所に映り込み（エディターで写した反射プローブ：ShopDecor）があれば、トラックに付いた映り込み
            // （2 フレームごとに写し直す・重い）は止める。止めないと、そちらが強く効いて床やメッキに部屋が映らない
            if (truck != null)
            {
                Transform tp = truck.transform.Find("TruckReflectionProbe");
                if (tp != null) tp.gameObject.SetActive(spots[index].GetComponentInChildren<ReflectionProbe>(false) == null);
            }
            bool moved = current != index;
            current = index;
            if (moved) MoveTruck(spots[index].Spot);
            Apply(false);
        }

        public void Next(int step) { Select(current + step); }

        /// <summary>時間帯を選ぶ（屋内では何もしない）。</summary>
        public void SetTime(TimeOfDay.Mode m)
        {
            ShopSpot s = CurrentSpot;
            if (s == null || s.indoor) return;
            if (times[current] == m) return;
            times[current] = m;
            Apply(true);
        }

        public void NextTime(int step)
        {
            int n = TimeOfDay.Names.Length;
            SetTime((TimeOfDay.Mode)((((int)CurrentTime + step) % n + n) % n));
        }

        /// <summary>トラックを止め直し、カメラもトラックとの位置関係のまま一緒に動かす（遠くから飛んでこないように）。</summary>
        void MoveTruck(Transform to)
        {
            if (truck == null || to == null) return;
            Vector3 oldPos = truck.transform.position;
            Quaternion turn = to.rotation * Quaternion.Inverse(truck.transform.rotation);
            truck.Place(to.position, to.rotation);
            if (cam == null) return;
            Transform c = cam.transform;
            c.SetPositionAndRotation(to.position + turn * (c.position - oldPos), turn * c.rotation);
        }

        /// <summary>今の場所と時間帯のプリセットをかけ（smooth ならなめらかに移る）、カメラの遠さを合わせる。明かりは OnChanged で合わせる。</summary>
        void Apply(bool smooth)
        {
            ShopSpot s = CurrentSpot;
            if (s == null) return;
            if (cam != null) cam.farClipPlane = s.farClip;
            EnvironmentPreset p = s.PresetFor(times[current]);
            if (scene == null) { s.SetLights(s.indoor || p == null ? 1f : p.cityLights); return; }
            if (smooth) scene.TransitionTo(p);
            else scene.Apply(p);
        }

        /// <summary>見え方が変わったら（移り変わりの途中も）、今の場所の明かりの強さを合わせる。</summary>
        void OnChanged(EnvironmentPreset p)
        {
            ShopSpot s = CurrentSpot;
            if (s != null) s.SetLights(s.indoor || p == null ? 1f : p.cityLights);
        }

        void OnDestroy()
        {
            if (scene != null) scene.Changed -= OnChanged;
        }

        /// <summary>今かけているプリセット。</summary>
        public EnvironmentPreset CurrentPreset { get { return scene != null ? scene.Current : null; } }
    }
}
