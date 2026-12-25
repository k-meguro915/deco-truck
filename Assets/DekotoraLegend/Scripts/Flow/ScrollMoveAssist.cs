using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// すべてのメニューの、スクロールする一覧の移動の補助（ゲームパッド・キーボード）。
    ///   ・一覧の中の上下：隠れている行も含めて、必ず隣の行へ。一覧の端まで来て、その先に行が無いときだけ外へ出る
    ///   ・一覧の外から　：見えている行だけに入る（隠れている行は選ばない）
    /// uGUI の自動の移動は画面上の近さだけで決めるため、隠れている次の行より下の「戻る」が先に選ばれていた。
    /// 選んでいるもの 1 つにだけ行き先を入れ、選択が移ったら自動に戻す。
    /// 移動先を自分で決めているもの（依頼一覧・リプレイ・設定など、Automatic 以外）には触らない。
    /// </summary>
    [DefaultExecutionOrder(100)]   // ScrollFollowSelection がずらしたあとの位置で決める
    public class ScrollMoveAssist : MonoBehaviour
    {
        Selectable current;      // 今、行き先を入れてあるもの
        Navigation given;        // 入れた行き先（ほかから書き換えられていないかを見る）
        static readonly Vector3[] corners = new Vector3[4];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (FindAnyObjectByType<ScrollMoveAssist>() != null) return;
            GameObject go = new GameObject("ScrollMoveAssist");
            go.hideFlags = HideFlags.HideInHierarchy;
            DontDestroyOnLoad(go);
            go.AddComponent<ScrollMoveAssist>();
        }

        void LateUpdate()
        {
            GameObject sel = GameInput.MenuMode && EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            Selectable s = sel != null && sel.activeInHierarchy ? sel.GetComponent<Selectable>() : null;
            bool mine = current != null && current.navigation.Equals(given);
            if (s != current)
            {
                if (mine) current.navigation = new Navigation { mode = Navigation.Mode.Automatic };
                current = null;
                mine = false;
            }
            if (s == null || (!mine && s.navigation.mode != Navigation.Mode.Automatic)) { current = null; return; }

            Slider slider = s as Slider;   // つまみの向きの入力は、値を変えるのに使う
            bool sideways = slider != null && (slider.direction == Slider.Direction.LeftToRight || slider.direction == Slider.Direction.RightToLeft);
            bool upright = slider != null && !sideways;
            current = s;
            given = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = upright ? null : Find(s, Vector3.up),
                selectOnDown = upright ? null : Find(s, Vector3.down),
                selectOnLeft = sideways ? null : Find(s, Vector3.left),
                selectOnRight = sideways ? null : Find(s, Vector3.right),
            };
            s.navigation = given;
        }

        static Selectable Find(Selectable from, Vector3 dir)
        {
            ScrollRect scroll = ListOf(from);
            if (scroll != null)
            {
                Selectable next = InList(from, scroll, dir);
                if (next != null) return next;
            }
            Selectable best = Outside(from, scroll, dir);
            return best != null || scroll != null ? best : from.FindSelectable(from.transform.rotation * dir);
        }

        /// <summary>同じ一覧の中の隣：上下はいちばん近い行、左右は同じ高さに並んだもの。</summary>
        static Selectable InList(Selectable from, ScrollRect scroll, Vector3 dir)
        {
            Rect me = RectIn(from, scroll.content);
            bool vertical = dir.y != 0f;
            Selectable best = null;
            float bestGap = float.MaxValue, bestSide = float.MaxValue;
            foreach (Selectable s in scroll.content.GetComponentsInChildren<Selectable>())
            {
                if (s == from || !Usable(s) || ListOf(s) != scroll) continue;
                Rect r = RectIn(s, scroll.content);
                float gap, side, slack;
                if (vertical)
                {
                    gap = dir.y > 0f ? r.yMin - me.yMax : me.yMin - r.yMax;
                    side = Mathf.Abs(r.center.x - me.center.x);
                    slack = Mathf.Min(r.height, me.height) * 0.5f;
                }
                else
                {
                    if (r.yMax <= me.yMin || r.yMin >= me.yMax) continue;
                    gap = dir.x > 0f ? r.xMin - me.xMax : me.xMin - r.xMax;
                    side = Mathf.Abs(r.center.y - me.center.y);
                    slack = Mathf.Min(r.width, me.width) * 0.5f;
                }
                if (gap < -slack) continue;   // その向きには無い
                // 同じ段に並んだものは、横のずれが小さいほう
                bool same = Mathf.Abs(gap - bestGap) < 6f;
                if (same ? side < bestSide : gap < bestGap) { best = s; bestGap = gap; bestSide = side; }
            }
            return best;
        }

        /// <summary>一覧の外：uGUI の自動の移動と同じ決め方で、一覧に隠れているものだけを除く。</summary>
        static Selectable Outside(Selectable from, ScrollRect scroll, Vector3 dir)
        {
            RectTransform rt = from.transform as RectTransform;
            if (rt == null) return null;
            Rect rect = rt.rect;
            Vector3 pos = rt.TransformPoint((Vector3)rect.center + Vector3.Scale(dir, rect.size * 0.5f));
            Vector3 world = rt.rotation * dir;
            Selectable best = null;
            float bestScore = float.NegativeInfinity;
            foreach (Selectable s in Selectable.allSelectablesArray)
            {
                if (s == null || s == from || !Usable(s)) continue;
                ScrollRect list = ListOf(s);
                if (list != null && (list == scroll || !Visible(s, list))) continue;
                RectTransform r = s.transform as RectTransform;
                Vector3 v = (r != null ? r.TransformPoint(r.rect.center) : s.transform.position) - pos;
                float dot = Vector3.Dot(world, v);
                if (dot <= 0f) continue;
                float score = dot / v.sqrMagnitude;
                if (score > bestScore) { bestScore = score; best = s; }
            }
            return best;
        }

        static bool Usable(Selectable s)
        {
            return s.isActiveAndEnabled && s.IsInteractable() && s.navigation.mode != Navigation.Mode.None;
        }

        /// <summary>s が中身として入っている一覧（スクロールバーは中身ではない）。</summary>
        static ScrollRect ListOf(Selectable s)
        {
            ScrollRect r = s.GetComponentInParent<ScrollRect>();
            return r != null && r.content != null && s.transform.IsChildOf(r.content) ? r : null;
        }

        static bool Visible(Selectable s, ScrollRect scroll)
        {
            RectTransform vp = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
            return vp.rect.Contains(RectIn(s, vp).center);
        }

        static Rect RectIn(Selectable s, RectTransform space)
        {
            ((RectTransform)s.transform).GetWorldCorners(corners);
            Vector2 a = space.InverseTransformPoint(corners[0]), b = space.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }
    }
}
