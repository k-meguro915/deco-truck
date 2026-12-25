using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 撮影スタジオ（PhotoStudio）に渡す、撮る場面のひとそろい。どのシーンからでも、これを用意すれば撮れる。
    /// かならず要るのは camera・truck・data・player。ほかは、無ければその部品が画面に出ないだけ。
    /// </summary>
    public class PhotoStage
    {
        // ---- かならず要る ----
        public Camera camera;
        public TruckController truck;
        public ReplayData data;             // 走りの記録
        public ReplayPlayer player;         // その再生役

        // ---- あれば使う ----
        /// <summary>電飾の光り方を選べる。</summary>
        public TruckStyler styler;
        /// <summary>時間帯を選べる。</summary>
        public SceneEnvironment environment;
        /// <summary>おすすめの瞬間のボタン。</summary>
        public List<PhotoMoment> moments = new List<PhotoMoment>();
        /// <summary>はじめに見せる瞬間（moments の番号）。そこまで走っていなければ、それより前の瞬間。どれも無ければ、記録の最後を正面から見せる。</summary>
        public int firstMoment;
        /// <summary>場所ごとの演出（花びら・水しぶきなど）。1 つにつき、量のスライダーが 1 行増える。</summary>
        public List<IPhotoEffect> effects = new List<IPhotoEffect>();
        /// <summary>開いたときのお知らせ。</summary>
        public string message;
        /// <summary>下の 2 つのボタンの文字。null ならそのボタンを出さない。押すと PhotoStudio の Retry / Leave が呼ばれる。</summary>
        public string retryLabel, leaveLabel = "終わる";
    }

    /// <summary>おすすめの瞬間：時刻と、そのときのカメラの位置。向きと画角は、トラックが収まるように決まる。</summary>
    public class PhotoMoment
    {
        public string name;
        /// <summary>記録の中の時刻。そこまで走っていなければマイナス（ボタンは押せない）。</summary>
        public float time = -1f;
        public Vector3 eye;
        /// <summary>トラックのほかに、写真に収めたい点。</summary>
        public Vector3[] include;
        /// <summary>まわりの余白（1 でぴったり）。</summary>
        public float margin = 1.35f;
    }

    /// <summary>撮影スタジオで量を変えられる、場所ごとの演出。止めた時刻の見え方を作り直せること。</summary>
    public interface IPhotoEffect
    {
        /// <summary>スライダーの名前。</summary>
        string Name { get; }
        /// <summary>量（0〜2。1 が走行中と同じ）。</summary>
        float Amount { get; set; }
        /// <summary>時刻 t の見え方を作り直して、止める。</summary>
        void Rebuild(ReplayData data, float t);
        /// <summary>止めたままカメラが動いたあと（カメラのまわりだけの演出を置き直す）。</summary>
        void CameraMoved();
        /// <summary>記録を再生しているあいだ、毎フレーム。</summary>
        void Step(ReplayData data, float t, float dt);
    }
}
