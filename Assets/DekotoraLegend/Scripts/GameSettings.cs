using System;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>設定画面の項目。足すときは、ここと GameSettings の Defs に 1 行ずつ足し、Apply で使い道を書く。</summary>
    public enum SettingKey
    {
        MasterVolume,   // 全体の音量
        BgmVolume,      // BGM（カセット）の音量
        SeVolume,       // 効果音（エンジン・雨・ホーン・無線など、BGM 以外のすべて）の音量
    }

    /// <summary>
    /// プレイヤーの設定（音量など）。セーブデータ（SaveGame）とは別に PlayerPrefs に覚えておき、
    /// 「はじめる」でセーブを消しても残る。起動したときに読み込んで、すぐに音へ反映する。
    ///
    /// 音量の効き方：
    ///   ・効果音 … AudioListener.volume ＝ 全体 × 効果音（シーンの音はすべてこれで小さくなる）
    ///   ・BGM   … AudioListener の音量を受けない（ignoreListenerVolume）ようにして、元の音量 × 全体 × BGM にする。
    ///             BGM を鳴らす AudioSource を足したときは、UseBgmVolume で登録する
    /// </summary>
    public static class GameSettings
    {
        struct Def
        {
            public string pref;     // PlayerPrefs のキー
            public float value;     // はじめの値
            public float min, max;
        }

        static readonly Def[] Defs =
        {
            new Def { pref = "DekotoraLegend.Settings.MasterVolume", value = 1f, min = 0f, max = 1f },
            new Def { pref = "DekotoraLegend.Settings.BgmVolume", value = 0.8f, min = 0f, max = 1f },
            new Def { pref = "DekotoraLegend.Settings.SeVolume", value = 1f, min = 0f, max = 1f },
        };

        static float[] values;

        /// <summary>値が変わったとき（設定画面のスライダーを動かしたときなど）。</summary>
        public static event Action<SettingKey> Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            values = null;
            Load();
            Apply();
        }

        static void Load()
        {
            if (values != null) return;
            values = new float[Defs.Length];
            for (int i = 0; i < Defs.Length; i++)
                values[i] = Mathf.Clamp(PlayerPrefs.GetFloat(Defs[i].pref, Defs[i].value), Defs[i].min, Defs[i].max);
        }

        public static float Get(SettingKey key)
        {
            Load();
            return values[(int)key];
        }

        public static float Min(SettingKey key) { return Defs[(int)key].min; }
        public static float Max(SettingKey key) { return Defs[(int)key].max; }

        /// <summary>値を変えて、すぐ反映する（PlayerPrefs への書き出しは Save か、ゲームを終えたとき）。</summary>
        public static void Set(SettingKey key, float value)
        {
            Load();
            Def d = Defs[(int)key];
            value = Mathf.Clamp(value, d.min, d.max);
            if (Mathf.Approximately(values[(int)key], value)) return;
            values[(int)key] = value;
            PlayerPrefs.SetFloat(d.pref, value);
            Apply();
            if (Changed != null) Changed(key);
        }

        /// <summary>はじめの値に戻す。</summary>
        public static void ResetAll()
        {
            for (int i = 0; i < Defs.Length; i++) Set((SettingKey)i, Defs[i].value);
        }

        public static void Save() { PlayerPrefs.Save(); }

        /// <summary>画面に出す値の文字（音量は 0〜100）。</summary>
        public static string Format(SettingKey key, float value)
        {
            // 音量でない項目を足したら、ここで書き分ける
            return Mathf.RoundToInt(value * 100f).ToString();
        }

        // =====================================================================
        // 音量
        // =====================================================================
        public static float MasterVolume { get { return Get(SettingKey.MasterVolume); } }

        /// <summary>BGM に掛ける倍率（全体 × BGM）。</summary>
        public static float BgmScale { get { return Get(SettingKey.MasterVolume) * Get(SettingKey.BgmVolume); } }

        /// <summary>効果音に掛ける倍率（全体 × 効果音）。AudioListener.volume に入れてある。</summary>
        public static float SeScale { get { return Get(SettingKey.MasterVolume) * Get(SettingKey.SeVolume); } }

        /// <summary>BGM の AudioSource にする：AudioListener の音量（効果音）を受けないようにして、BGM の音量を掛けた値を返す。</summary>
        public static float UseBgmVolume(AudioSource src, float baseVolume)
        {
            if (src == null) return 0f;
            src.ignoreListenerVolume = true;
            float v = baseVolume * BgmScale;
            src.volume = v;
            return v;
        }

        static void Apply()
        {
            AudioListener.volume = SeScale;
        }
    }
}
