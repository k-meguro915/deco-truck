using UnityEngine;
using Text = UnityEngine.UI.Text;

namespace DekotoraLegend
{
    /// <summary>
    /// 町の走行と同じ計器盤とサイドミラーを、ほかの遊び（花吹雪走行など）の画面に出す部品。
    /// 速さの目安は、速度計の文字盤の色の帯（Begin の bands）と、計器盤の上の短い言葉（Hint）で伝える。
    /// 運転席の視点では、計器は車内、ミラーはキャブ横の鏡を見るので、言葉だけを画面の下に残す。
    /// 組み立ては DriveSceneBuilder.BuildCockpit。
    /// </summary>
    public class ModeCockpit : MonoBehaviour
    {
        public DriveMeters meters;
        public GameObject leftFrame, rightFrame;
        public UnityEngine.UI.RawImage leftMirror, rightMirror;

        [Header("速さの目安の言葉")]
        public RectTransform plate;
        public UnityEngine.UI.Image plateEdge;
        public Text plateText;
        [Tooltip("画面の下からの高さ：追従視点（計器盤のすぐ上）・運転席の視点")]
        public float plateY = 170f, cabinPlateY = 20f;

        /// <summary>走り出すとき：鏡の映像をつなぎ、速度計に色の帯を付ける。</summary>
        public void Begin(SideMirrors mirrors, params GaugeBand[] bands)
        {
            if (leftMirror != null) leftMirror.texture = mirrors.LeftTexture;
            if (rightMirror != null) rightMirror.texture = mirrors.RightTexture;
            if (meters != null) meters.SetSpeedBands(bands);
        }

        public void Show(TruckController truck, PlayerState state, TruckSignals signals, bool cabin, bool mirrorsOn)
        {
            Set(leftFrame, mirrorsOn && !cabin);
            Set(rightFrame, mirrorsOn && !cabin);
            if (plate != null) plate.anchoredPosition = new Vector2(0f, cabin ? cabinPlateY : plateY);
            if (meters == null) return;
            Set(meters.gameObject, !cabin);
            if (cabin) return;
            meters.Show(new MeterValues
            {
                kmh = truck.SpeedKmh,
                rpm = truck.EngineRpm,
                fuel = state.fuel,
                tank = state.TankLiters,
                damage = state.damage,
                pedal = truck.ControlEnabled ? GameInput.Vertical : 0f,
                handbrake = truck.ControlEnabled && GameInput.Handbrake,
                blinker = signals.Mode,
                blinkOn = signals.LampOn,
            });
        }

        /// <summary>計器盤の上の、短い言葉。文字と縁を同じ色にする。</summary>
        public void Hint(string text, Color c)
        {
            if (plateText != null) { plateText.text = text; plateText.color = c; }
            if (plateEdge != null) plateEdge.color = c;
        }

        static void Set(GameObject go, bool on)
        {
            if (go != null && go.activeSelf != on) go.SetActive(on);
        }
    }
}
