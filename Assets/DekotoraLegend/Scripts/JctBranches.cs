using System;
using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// JCT の分かれ道（Resources/Highways/jct_branches.json。Tools/highway/c2_composite.py が書き出す）。
    /// 高速は 1 本の道として組み立てるので、JCT で「選ばなかった方の道」を、ここに入っている形で途中まで作る。
    /// その道へ入ると配送失敗（出口の通り過ぎと同じ MissZone）。
    /// </summary>
    [Serializable]
    public class JctBranchItem
    {
        public string route;        // 路線データ（Resources の名前。例 "Highways/shuto_c2"）
        public int at;              // 分かれる所（路線データの点の番号）
        public int dir;             // この向きに走るときだけ（1：データの向き、-1：逆向き）
        public int side;            // 間違った道が分かれる側（進む向きに対して 1：右、-1：左）
        public string mainText, wrongText;     // 標識の文字（正しい方・間違った方）
        public string mainArrow, wrongArrow;   // 標識の矢印（← ↑ →）
        public float[] pts;         // 間違った道の形（x, y, z をくり返す。分かれ目から先へ）

        public List<Vector3> Points()
        {
            List<Vector3> p = new List<Vector3>();
            for (int i = 0; i + 2 < pts.Length; i += 3) p.Add(new Vector3(pts[i], pts[i + 1], pts[i + 2]));
            return p;
        }
    }

    [Serializable]
    public class JctBranchFile
    {
        public JctBranchItem[] items;
        public float loopX, loopZ;  // 大橋JCT のループの中心（ゲーム座標）
        public float loopYaw;       // ループのだ円の長い方の軸の向き（z 軸から時計回りの度）
        public float loopA, loopB;  // 道の中心までの半径（長い方・短い方、m）
        public float loopFloor;     // ループの建物の中の底の高さ（ここまで地面を下げる）
        public float[] loopPts;     // 建物の中を通る道の点（x, y, z の並び）
    }

    public static class JctBranches
    {
        static JctBranchFile file;
        static bool loaded;

        static JctBranchFile File
        {
            get
            {
                if (!loaded)
                {
                    loaded = true;
                    TextAsset ta = Resources.Load<TextAsset>("Highways/jct_branches");
                    if (ta != null) file = JsonUtility.FromJson<JctBranchFile>(ta.text);
                }
                return file;
            }
        }

        /// <summary>路線 route を向き dir に走るときの分かれ道。</summary>
        public static List<JctBranchItem> For(string route, int dir)
        {
            List<JctBranchItem> list = new List<JctBranchItem>();
            JctBranchFile f = File;
            if (f == null || f.items == null || string.IsNullOrEmpty(route)) return list;
            foreach (JctBranchItem b in f.items)
                if (b.route == route && b.dir == dir && b.pts != null && b.pts.Length >= 6) list.Add(b);
            return list;
        }

        /// <summary>大橋JCT のループのデータ（無ければ null）。</summary>
        public static JctBranchFile Loop()
        {
            JctBranchFile f = File;
            return f != null && (f.loopX != 0f || f.loopZ != 0f) && f.loopA > 0f ? f : null;
        }

        /// <summary>すべての分かれ道の点（ループの建物の壁を開ける所に使う）。</summary>
        public static List<Vector3> AllBranchPoints()
        {
            List<Vector3> list = new List<Vector3>();
            JctBranchFile f = File;
            if (f != null && f.items != null) foreach (JctBranchItem b in f.items) if (b.pts != null) list.AddRange(b.Points());
            return list;
        }

        /// <summary>大橋JCT のループの中心（データが無ければ false）。</summary>
        public static bool LoopCenter(out Vector3 c)
        {
            JctBranchFile f = File;
            c = f != null ? new Vector3(f.loopX, 0f, f.loopZ) : Vector3.zero;
            return f != null && (f.loopX != 0f || f.loopZ != 0f);
        }
    }
}
