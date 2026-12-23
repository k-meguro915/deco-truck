using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using ScrollRect = UnityEngine.UI.ScrollRect;

namespace DekotoraLegend
{
    /// <summary>
    /// ゲームパッド・キーボードで一覧の行を選んだとき、その行がスクロールの外にあれば見える所までずらす。
    /// uGUI の ScrollRect は、選んだものに合わせて自分ではスクロールしないため
    /// （マウスのホイールでは動くが、パッドで下の行へ移ると、選んだ行が見えないまま止まっていた）。
    /// シーンを読み込むたびに、そのシーンのすべての ScrollRect に付ける（依頼一覧・パーツ一覧・ショップなど）。
    /// 選んでいるものが変わったときだけ動かすので、ホイールやドラッグで自由にスクロールした位置は戻さない。
    /// </summary>
    [DisallowMultipleComponent]
    public class ScrollFollowSelection : MonoBehaviour
    {
        const float Margin = 8f;
        ScrollRect scroll;
        GameObject last;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            foreach (ScrollRect s in Object.FindObjectsByType<ScrollRect>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (s.GetComponent<ScrollFollowSelection>() == null) s.gameObject.AddComponent<ScrollFollowSelection>();
        }

        void Awake() { scroll = GetComponent<ScrollRect>(); }

        void LateUpdate()
        {
            if (scroll == null || scroll.content == null || EventSystem.current == null) return;
            GameObject sel = EventSystem.current.currentSelectedGameObject;
            if (sel == last) return;
            last = sel;
            if (sel == null || !sel.transform.IsChildOf(scroll.content)) return;
            Reveal(scroll, sel.transform as RectTransform);
            // 依頼一覧の段の頭の行なら、すぐ上の見出しも見せる
            int i = sel.transform.GetSiblingIndex();
            if (sel.transform.parent == scroll.content && i > 0)
            {
                Transform above = scroll.content.GetChild(i - 1);
                if (above.GetComponent<JobSectionView>() != null) Reveal(scroll, above as RectTransform);
            }
        }

        /// <summary>rt が scroll の見える範囲に入るよう、縦にずらす。</summary>
        public static void Reveal(ScrollRect scroll, RectTransform rt)
        {
            if (scroll == null || rt == null || scroll.content == null) return;
            RectTransform vp = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
            Canvas.ForceUpdateCanvases();
            Vector3[] c = new Vector3[4];
            rt.GetWorldCorners(c);
            Vector3 top = vp.InverseTransformPoint(c[1]), bottom = vp.InverseTransformPoint(c[0]);
            Rect r = vp.rect;
            float shift = 0f;
            if (top.y > r.yMax) shift = top.y - r.yMax + Margin;              // 上に隠れている
            else if (bottom.y < r.yMin) shift = bottom.y - r.yMin - Margin;   // 下に隠れている
            if (Mathf.Abs(shift) < 0.5f) return;
            scroll.StopMovement();
            Vector2 p = scroll.content.anchoredPosition;
            p.y -= shift;
            float max = Mathf.Max(0f, scroll.content.rect.height - r.height);
            p.y = Mathf.Clamp(p.y, 0f, max);
            scroll.content.anchoredPosition = p;
        }
    }
}
