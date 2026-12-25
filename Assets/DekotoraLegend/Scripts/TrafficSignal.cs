using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 交差点の信号機。南北 (NS) と東西 (EW) の2方向を交互に青にする。
    /// 1周 32 秒：南北 青13秒 → 黄3秒 → 全赤1秒 → 東西 青12秒 → 黄2秒 → 全赤1秒。
    /// 灯器は日本と同じ横型（運転手から見て左から 青・黄・赤）。
    /// </summary>
    public class TrafficSignal : MonoBehaviour
    {
        public const int NS = 0, EW = 1;
        /// <summary>時差式の交差点で、NS の対向側（NS より先に青になり、先に赤になる）。</summary>
        public const int NSOpposite = 2;
        public const int Green = 0, Yellow = 1, Red = 2;
        const float Cycle = 32f;

        public float offset;
        /// <summary>時差式：NS を 2 つに分け、対向が止まってから NS を青にする（右折しやすい交差点）。</summary>
        public bool split;

        /// <summary>リプレイの再生中は、記録した時の時刻で色を決める（NaN ならふだんの Time.time）。</summary>
        public static float ClockOverride = float.NaN;

        // 方向ごとの灯器（[青, 黄, 赤] のレンダラー）
        readonly List<Renderer[]>[] heads = { new List<Renderer[]>(), new List<Renderer[]>(), new List<Renderer[]>() };
        readonly int[] shown = { -1, -1, -1 };

        static Material matOff, matGreen, matYellow, matRed, housing;

        static void EnsureMaterials()
        {
            if (matOff != null) return;
            matOff = Prim.Mat(new Color(0.06f, 0.06f, 0.07f), 0f, 0.2f, 0.7f);
            matGreen = Prim.Mat(new Color(0.15f, 1f, 0.75f), 12f);
            matYellow = Prim.Mat(new Color(1f, 0.62f, 0.05f), 12f);
            matRed = Prim.Mat(new Color(1f, 0.08f, 0.04f), 12f);
            housing = Prim.Mat(new Color(0.55f, 0.56f, 0.58f), 0f, 0.6f, 0.45f);
        }

        public static void ResetMaterials() { matOff = null; }

        public int State(int axis)
        {
            float now = float.IsNaN(ClockOverride) ? Time.time : ClockOverride;
            float t = Mathf.Repeat(now + offset, Cycle);
            if (axis == NSOpposite)
                return t < 5f ? Green : t < 7f ? Yellow : Red;
            if (axis == NS)
            {
                if (split && t < 8f) return Red;
                if (t < 13f) return Green;
                if (t < 16f) return Yellow;
                return Red;
            }
            if (t >= 17f && t < 29f) return Green;
            if (t >= 29f && t < 31f) return Yellow;
            return Red;
        }

        /// <summary>停止線まで distToLine (m) の車が進んでよいか。黄色は止まれない距離なら進む。</summary>
        public bool CanGo(int axis, float distToLine)
        {
            int s = State(axis);
            return s == Green || (s == Yellow && distToLine < 7f);
        }

        /// <summary>
        /// 灯器を1基付ける。basePos は柱の根元、forward は信号を見る車の進行方向、
        /// armLength は柱から道路側へ伸ばす腕の長さ（右方向）。
        /// </summary>
        public void AddHead(int axis, Vector3 basePos, Vector3 forward, float armLength)
        {
            EnsureMaterials();
            Transform t = transform;
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            Quaternion face = Quaternion.LookRotation(forward, Vector3.up);   // 板の表が車の方（-forward）を向く
            const float poleH = 5.6f;
            Prim.Box("SignalPole", t, basePos + Vector3.up * (poleH * 0.5f), new Vector3(0.2f, poleH, 0.2f), housing);
            Vector3 armMid = basePos + right * ((armLength + 0.6f) * 0.5f) + Vector3.up * (poleH - 0.3f);
            Prim.Box("SignalArm", t, armMid, face, new Vector3(armLength + 0.6f, 0.12f, 0.12f), housing);

            // 灯器は腕より手前（車の側）に吊る。腕と灯器の間は金具でつなぐ
            Vector3 armEnd = basePos + right * armLength + Vector3.up * (poleH - 0.3f);
            Vector3 c = armEnd - forward * 0.42f;
            for (int k = -1; k <= 1; k += 2)
                Prim.Box("SignalBracket", t, armEnd + right * (k * 0.5f) - forward * 0.12f, face, new Vector3(0.07f, 0.07f, 0.16f), housing);
            Prim.Box("SignalHousing", t, c + forward * 0.12f, face, new Vector3(1.45f, 0.5f, 0.24f), housing);
            Prim.Box("SignalBackplate", t, c + forward * 0.26f, face, new Vector3(1.6f, 0.62f, 0.04f), Prim.Mat(new Color(0.03f, 0.03f, 0.03f), 0f, 0f, 0.3f));
            Renderer[] lamps = new Renderer[3];
            float[] xs = { -0.45f, 0f, 0.45f };   // 運転手から見て 左：青、中：黄、右：赤
            for (int i = 0; i < 3; i++)
            {
                Vector3 p = c + right * xs[i] - forward * 0.005f;
                GameObject lamp = Prim.Quad("SignalLamp", t, p, face, 0.36f, 0.36f, matOff);
                lamps[i] = lamp.GetComponent<Renderer>();
                // ひさし
                Prim.Box("SignalVisor", t, p + Vector3.up * 0.19f - forward * 0.12f, face, new Vector3(0.36f, 0.03f, 0.24f), housing);
            }
            heads[axis].Add(lamps);
        }

        void Update()
        {
            for (int axis = 0; axis < heads.Length; axis++)
            {
                int s = State(axis);
                if (s == shown[axis]) continue;
                shown[axis] = s;
                foreach (Renderer[] lamps in heads[axis])
                {
                    lamps[0].sharedMaterial = s == Green ? matGreen : matOff;
                    lamps[1].sharedMaterial = s == Yellow ? matYellow : matOff;
                    lamps[2].sharedMaterial = s == Red ? matRed : matOff;
                }
            }
        }
    }
}
