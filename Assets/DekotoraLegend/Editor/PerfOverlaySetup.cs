using UnityEditor;

/// <summary>
/// デバッグ用の負荷表示（PerfOverlay）で CPU・GPU の時間を計れるように、
/// Player 設定の「Frame Timing Stats」を入れておく（入っていなければ、エディタを開いたときに入れる）。
/// </summary>
static class PerfOverlaySetup
{
    [InitializeOnLoadMethod]
    static void EnsureFrameTiming()
    {
        if (!PlayerSettings.enableFrameTimingStats) PlayerSettings.enableFrameTimingStats = true;
    }
}
