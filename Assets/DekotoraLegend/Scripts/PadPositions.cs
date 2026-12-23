#if ENABLE_INPUT_SYSTEM
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

namespace DekotoraLegend
{
    /// <summary>
    /// ゲームパッドの右側の 4 つのボタンの「位置」を、機種によらず同じにする。
    ///
    /// このゲームはボタンを位置（下・右・上・左）で読む。ふつうは Input System が位置を正しく教えてくれるが、
    /// Switch 用のパッドが Xbox のパッドとして認識されたときなどに、違う位置のボタンとして届くことがある。
    /// 本物の Xbox のパッドと名乗り方が同じで見分けられないので、プレイヤーに 4 つを順に押してもらって覚える
    /// （設定 → 操作の割り当て → ボタンの位置合わせ。KeyConfigPanel）。
    /// 覚えるのは認識のされ方ごと。同じパッドを Switch のモードに戻せば、覚えた分はかからない。
    ///
    /// 直すのは入力が届いた時点（InputSystem.onEvent）なので、走行・メニュー・UI の決定と戻るのすべてに効く。
    /// </summary>
    public static class PadPositions
    {
        /// <summary>押してもらう順（下・右・上・左）。</summary>
        public static readonly string[] Order = { "buttonSouth", "buttonEast", "buttonNorth", "buttonWest" };
        public static readonly string[] OrderNames = { "下", "右", "上", "左" };

        const string Prefix = "DekotoraLegend.PadPos.";

        /// <summary>true の間は直さない（位置合わせで、届いたままのボタンを見るため）。</summary>
        public static bool Suspended;

        class Map { public ButtonControl[] to, from; }
        static readonly Dictionary<int, Map> maps = new Dictionary<int, Map>();   // 直さなくてよいパッドは null

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            Suspended = false;
            Stop();
            InputSystem.onEvent += OnEvent;
            InputSystem.onDeviceChange += OnDeviceChange;
            Application.quitting += Stop;
        }

        static void Stop()
        {
            maps.Clear();
            InputSystem.onEvent -= OnEvent;
            InputSystem.onDeviceChange -= OnDeviceChange;
            Application.quitting -= Stop;
        }

        static void OnDeviceChange(InputDevice device, InputDeviceChange change) { maps.Remove(device.deviceId); }

        /// <summary>認識のされ方の名前（つなぎ方・メーカー・製品・Input System の種類）。</summary>
        static string KeyOf(Gamepad g)
        {
            return Prefix + g.description.interfaceName + "|" + g.description.manufacturer + "|" + g.description.product + "|" + g.layout;
        }

        /// <summary>画面に出すパッドの名前。</summary>
        public static string NameOf(Gamepad g)
        {
            return string.IsNullOrEmpty(g.description.product) ? g.displayName : g.description.product;
        }

        /// <summary>位置 Order[i] のボタンを押したときに届いたボタンの名前（raw[i]）を覚える。4 つが別々でなければ false。</summary>
        public static bool Save(Gamepad g, IList<string> raw)
        {
            if (!Valid(raw)) return false;
            bool same = true;
            for (int i = 0; i < Order.Length; i++) if (raw[i] != Order[i]) same = false;
            if (same) PlayerPrefs.DeleteKey(KeyOf(g));
            else PlayerPrefs.SetString(KeyOf(g), string.Join(",", raw));
            PlayerPrefs.Save();
            maps.Clear();
            return true;
        }

        static bool Valid(IList<string> raw)
        {
            if (raw.Count != Order.Length) return false;
            foreach (string s in Order) if (!raw.Contains(s)) return false;
            return true;
        }

        static Map MapOf(Gamepad g)
        {
            Map m;
            if (maps.TryGetValue(g.deviceId, out m)) return m;
            string saved = PlayerPrefs.GetString(KeyOf(g), "");
            string[] raw = saved.Split(',');
            if (saved.Length > 0 && Valid(raw))
            {
                m = new Map { to = new ButtonControl[Order.Length], from = new ButtonControl[Order.Length] };
                for (int i = 0; i < Order.Length; i++)
                {
                    m.to[i] = InputBindings.PadButton(g, Order[i]);
                    m.from[i] = InputBindings.PadButton(g, raw[i]);
                    if (m.to[i] == null || m.from[i] == null) { m = null; break; }
                }
            }
            maps[g.deviceId] = m;
            return m;
        }

        static readonly float[] values = new float[4];

        /// <summary>届いた入力の 4 つのボタンを、覚えた位置に入れ替える。</summary>
        static void OnEvent(InputEventPtr e, InputDevice device)
        {
            if (Suspended || !e.IsA<StateEvent>()) return;
            Gamepad g = device as Gamepad;
            if (g == null) return;
            Map m = MapOf(g);
            if (m == null) return;
            // 先に全部読んでから書く（書きながら読むと、入れ替えた後の値を読んでしまう）
            for (int i = 0; i < values.Length; i++)
                if (!m.from[i].ReadValueFromEvent(e, out values[i])) return;
            for (int i = 0; i < values.Length; i++) m.to[i].WriteValueIntoEvent(values[i], e);
        }
    }
}
#endif
