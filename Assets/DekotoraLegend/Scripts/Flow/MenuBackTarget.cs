using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// このボタンを、その画面の「戻る」ボタンとして扱う（ゲームパッドの B で選ばれ、もう一度 B で押される）。
    /// 名前が BackButton・CloseButton などのボタンは付けなくても戻るボタンになる（MenuBackAssist）。
    /// </summary>
    [RequireComponent(typeof(UnityEngine.UI.Button))]
    public class MenuBackTarget : MonoBehaviour
    {
    }
}
