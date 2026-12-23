using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// 依頼一覧の段の見出し（プレハブ JobSection）：「腕を見込んだ依頼」「魅せる指名」「いつもの便」と、
    /// 右に次の解禁の条件。選べない（パッドでは行から行へ動く）。
    /// 組み立てはメニュー「車庫の UI を作る」（GarageSceneBuilder.JobSectionPrefab）。
    /// </summary>
    public class JobSectionView : MonoBehaviour
    {
        [Tooltip("信頼（盾）・人気（星）の印")]
        public StatIcon statIcon;
        [Tooltip("ふつうの依頼の印（箱）")]
        public CargoIcon boxIcon;
        public Text nameText;
        public Text nextText;
        public Graphic line;

        public void Show(JobTraits.Section s)
        {
            Color c = JobRowView.GroupColor(s.group);
            bool stat = s.group != JobGroup.Regular;
            if (statIcon != null)
            {
                statIcon.gameObject.SetActive(stat);
                statIcon.kind = s.group == JobGroup.Popularity ? StatIcon.Kind.Star : StatIcon.Kind.Shield;
                statIcon.color = c;
                statIcon.SetVerticesDirty();
            }
            if (boxIcon != null) { boxIcon.gameObject.SetActive(!stat); boxIcon.color = c; }
            if (nameText != null) { nameText.text = JobTraits.GroupName(s.group); nameText.color = c; }
            if (nextText != null) nextText.text = s.next;
            if (line != null) line.color = c;
        }
    }
}
