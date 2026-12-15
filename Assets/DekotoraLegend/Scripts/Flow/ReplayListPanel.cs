using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using Text = UnityEngine.UI.Text;
using Button = UnityEngine.UI.Button;

namespace DekotoraLegend
{
    /// <summary>
    /// 車庫の「リプレイ」の一覧。フォルダ（ReplayFile.Folder）のリプレイを新しい順に並べ、見る・消すができる。
    /// ほかの人からもらったファイル（.dkr）も、フォルダに入れれば並ぶ。
    /// 画面はメニュー「デコトラ・レジェンド → 車庫の UI を作る」で作る（行はひな形を写して作る）。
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

        public void Open()
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Refresh(null);
        }

        public void Close()
        {
            gameObject.SetActive(false);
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
