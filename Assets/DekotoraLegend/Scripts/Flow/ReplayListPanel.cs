using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using Text = UnityEngine.UI.Text;
using Button = UnityEngine.UI.Button;
using Selectable = UnityEngine.UI.Selectable;
using Navigation = UnityEngine.UI.Navigation;

namespace DekotoraLegend
{
    /// <summary>
    /// 車庫の「リプレイ」の一覧。フォルダ（ReplayFile.Folder）のリプレイを新しい順に並べ、見る・消すができる。
    /// ほかの人からもらったファイル（.dkr）も、フォルダに入れれば並ぶ。
    /// 画面は「シーンツール → 車庫 → UI を作る」で作る（行はひな形を写して作る）。
    /// </summary>
    public class ReplayListPanel : MonoBehaviour
    {
        [SerializeField] RectTransform list;
        [Tooltip("1 行のひな形（隠しておく。開くたびに写して並べる）")]
        [SerializeField] ReplayRowView rowTemplate;
        [Tooltip("1 つも無いとき・読めなかったときの文")]
        [SerializeField] Text emptyText;
        [SerializeField] Text folderText;
        [SerializeField] Button closeButton;

        readonly List<ReplayRowView> rows = new List<ReplayRowView>();
        GameObject returnTo;
        int openedFrame = -1;

        /// <summary>開いているか。</summary>
        public static bool IsOpen { get; private set; }

        public void Open()
        {
            returnTo = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            IsOpen = true;
            openedFrame = Time.frameCount;
            Refresh(null);
        }

        /// <summary>閉じて、開く前に選んでいたボタン（ハブの「リプレイ」）を選び直す。
        /// 選び直さないと、選択が消えた（隠れた）ボタンに残り、パッドで何も選べなくなっていた。</summary>
        public void Close()
        {
            if (!gameObject.activeSelf) return;
            gameObject.SetActive(false);
            if (EventSystem.current != null)
            {
                if (returnTo != null && returnTo.activeInHierarchy) EventSystem.current.SetSelectedGameObject(returnTo);
                else EventSystem.current.SetSelectedGameObject(null);
            }
            returnTo = null;
        }

        void OnDisable() { IsOpen = false; }

        void Update()
        {
            // B・Esc で閉じる（開いたフレームは、開くのに使った入力なので見ない）
            if (Time.frameCount != openedFrame && !SettingsPanel.BlocksBack && (GameInput.MenuBackPressed || GameInput.EscapePressed)) Close();
        }

        /// <summary>
        /// 上下左右の移動を、この一覧の中だけにする（行は「見る」「消す」、その下に一覧の外のボタンを 1 つずつ縦に）。
        /// 自動の移動のままだと、いちばん下の行からさらに下へ動かすと、後ろの車庫のメニューが選ばれていた。
        /// 上下は回らない（いちばん上・いちばん下で止まる）。
        /// </summary>
        void LinkNavigation()
        {
            List<Selectable[]> grid = new List<Selectable[]>();
            HashSet<Selectable> inRows = new HashSet<Selectable>();
            foreach (ReplayRowView r in rows)
            {
                Selectable[] g = { r.WatchButton, r.DeleteButton };
                grid.Add(g);
                foreach (Selectable s in g) if (s != null) inRows.Add(s);
            }
            List<Selectable> others = new List<Selectable>();
            foreach (Selectable s in GetComponentsInChildren<Selectable>(false))
                if (!inRows.Contains(s) && s.interactable && s.navigation.mode != Navigation.Mode.None && s.GetComponentInParent<ReplayRowView>() == null)
                    others.Add(s);
            foreach (Selectable s in others) grid.Add(new[] { s });   // 「フォルダを開く」「閉じる」は縦に並んでいる
            int n = grid.Count;
            for (int i = 0; i < n; i++)
            {
                Selectable[] g = grid[i];
                for (int c = 0; c < g.Length; c++)
                {
                    if (g[c] == null) continue;
                    Navigation nav = new Navigation { mode = Navigation.Mode.Explicit };
                    Selectable[] up = i > 0 ? grid[i - 1] : null, down = i + 1 < n ? grid[i + 1] : null;
                    nav.selectOnUp = Pick(up, c);
                    nav.selectOnDown = Pick(down, c);
                    nav.selectOnLeft = c > 0 ? g[c - 1] : null;
                    nav.selectOnRight = c + 1 < g.Length ? g[c + 1] : null;
                    g[c].navigation = nav;
                }
            }
        }

        static Selectable Pick(Selectable[] g, int col)
        {
            if (g == null || g.Length == 0) return null;
            Selectable s = g[Mathf.Min(col, g.Length - 1)];
            if (s != null) return s;
            foreach (Selectable x in g) if (x != null) return x;
            return null;
        }

        /// <summary>フォルダを開く（ファイルを人に渡す・もらったファイルを入れるとき）。</summary>
        public void OpenFolder()
        {
            try
            {
                Directory.CreateDirectory(ReplayFile.Folder);
                Application.OpenURL("file:///" + ReplayFile.Folder.Replace('\\', '/'));
            }
            catch (Exception e) { Debug.LogWarning("[Replay] フォルダを開けなかった: " + e.Message); }
        }

        void Refresh(string message)
        {
            foreach (ReplayRowView r in rows) if (r != null) Destroy(r.gameObject);
            rows.Clear();
            if (rowTemplate != null) rowTemplate.gameObject.SetActive(false);
            if (folderText != null) folderText.text = "フォルダ：" + ReplayFile.Folder;

            List<ReplayFile.Entry> entries = ReplayFile.List();
            foreach (ReplayFile.Entry e in entries)
            {
                if (rowTemplate == null || list == null) break;
                ReplayRowView row = Instantiate(rowTemplate, list);
                row.gameObject.SetActive(true);
                row.Show(e, Watch, Delete);
                rows.Add(row);
            }
            if (emptyText != null)
            {
                string s = message ?? (entries.Count == 0 ? "保存したリプレイはまだ無い。配送の結果の画面の「リプレイを保存」で保存できる。" : "");
                emptyText.text = s;
                emptyText.gameObject.SetActive(s.Length > 0);
            }
            LinkNavigation();
            GameObject first = rows.Count > 0 ? rows[0].FirstButton : (closeButton != null ? closeButton.gameObject : null);
            if (first != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(first);
        }

        void Watch(ReplayFile.Entry e)
        {
            ReplayData d = ReplayFile.Load(e.path);
            if (d == null || !d.Playable)
            {
                Refresh("「" + Path.GetFileName(e.path) + "」を読めなかった。");
                return;
            }
            MainGameManager.Instance.WatchReplay(d);
        }

        void Delete(ReplayFile.Entry e)
        {
            Refresh(ReplayFile.Delete(e.path) ? null : "「" + Path.GetFileName(e.path) + "」を消せなかった。");
        }
    }
}
