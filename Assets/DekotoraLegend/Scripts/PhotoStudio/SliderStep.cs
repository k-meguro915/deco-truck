using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// パッド・キーの左右で動かすスライダーの、1 回ぶんの幅（標準は全体の 10% で、細かく合わせられないため）。
    /// Slider と同じ物に、Slider より後に付ける。
    /// </summary>
    [RequireComponent(typeof(Slider))]
    public class SliderStep : MonoBehaviour, IMoveHandler
    {
        [Tooltip("1 回で動く幅（スライダーの値）")]
        public float step = 0.05f;

        Slider slider;
        float last;

        void Awake() { slider = GetComponent<Slider>(); }
        void OnEnable() { last = slider.value; }
        void LateUpdate() { last = slider.value; }

        public void OnMove(AxisEventData e)
        {
            if (!slider.IsInteractable()) return;
            // Slider が先に 10% 動かしているので、動く前の値から計算し直す
            if (e.moveDir == MoveDirection.Left) slider.value = last - step;
            else if (e.moveDir == MoveDirection.Right) slider.value = last + step;
            else return;
            last = slider.value;
        }
    }
}
