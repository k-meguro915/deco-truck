using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// 依頼の詳細の枠（車庫の依頼一覧）。依頼を決定すると、地図の上に開く。
    ///   ・枠はいつも同じ所（地図の列いっぱい）。開くときは左から右へ伸びる（clip の RectMask2D）。
    ///   ・bridge を入れると、選んだ行と枠を帯でつなぐ（今の画面では使わない。一覧をスクロールしたときに崩れるため）。
    /// 開く・閉じるは GarageScene（決定で Open、キャンセルで Close）。中身は detail（JobDetailView）。
    /// 組み立ては「シーンツール → 車庫 → UI を作る」（GarageSceneBuilder.BuildJobPanel）。
    /// </summary>
    public class JobPanelView : MonoBehaviour
    {
        [Tooltip("枠（地図の列いっぱい）。開くときに左から右へ見せていく")]
        public RectMask2D clip;
        [Tooltip("選んだ行と枠をつなぐ帯（空でよい）")]
        public RectTransform bridge;
        public Button closeButton;
        public JobDetailView detail;
        [Tooltip("開く速さ（秒）")]
        public float openSeconds = 0.18f;

        RectTransform row;
        float openedAt;
        bool open;

        public bool IsOpen { get { return open; } }

        /// <summary>行 r から開く（もう開いていれば、帯だけ r へ動かす）。</summary>
        public void Open(RectTransform r)
        {
            row = r;
            if (!open)
            {
                open = true;
                openedAt = Time.unscaledTime;
                gameObject.SetActive(true);
                Reveal(0f);
            }
            Follow();
        }

        public void Close()
        {
            open = false;
            row = null;
            gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if (!open) return;
            float t = openSeconds > 0f ? Mathf.Clamp01((Time.unscaledTime - openedAt) / openSeconds) : 1f;
            Reveal(1f - (1f - t) * (1f - t));
            Follow();   // 一覧が流れても、帯は行についていく
        }

        void Reveal(float t)
        {
            if (clip == null) return;
            float w = ((RectTransform)clip.transform).rect.width;
            clip.padding = new Vector4(0f, 0f, w * (1f - t), 0f);
        }

        /// <summary>帯を、選んだ行の高さに合わせる（左右の位置と幅は組み立てたまま）。</summary>
        void Follow()
        {
            if (bridge == null) return;
            RectTransform parent = bridge.parent as RectTransform;
            bool show = row != null && parent != null && row.gameObject.activeInHierarchy;
            if (bridge.gameObject.activeSelf != show) bridge.gameObject.SetActive(show);
            if (!show) return;
            Vector3[] c = new Vector3[4];
            row.GetWorldCorners(c);
            Vector3 bottom = parent.InverseTransformPoint(c[0]);
            Vector3 top = parent.InverseTransformPoint(c[1]);
            bridge.anchoredPosition = new Vector2(bridge.anchoredPosition.x, bottom.y - parent.rect.yMin);
            bridge.sizeDelta = new Vector2(bridge.sizeDelta.x, top.y - bottom.y);
        }
    }
}
