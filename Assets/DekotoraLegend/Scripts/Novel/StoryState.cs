using System.Collections.Generic;

namespace DekotoraLegend
{
    /// <summary>
    /// 物語の進み具合（見たイベントとフラグ）。PlayerState が持つ。
    /// セーブはまだないので、はじめから遊ぶと消える（セーブを作るときにここも保存する）。
    /// </summary>
    public class StoryState
    {
        readonly HashSet<string> seen = new HashSet<string>();
        readonly HashSet<string> flags = new HashSet<string>();

        public bool Seen(string eventId) { return seen.Contains(eventId); }
        public void MarkSeen(string eventId) { if (!string.IsNullOrEmpty(eventId)) seen.Add(eventId); }

        public bool Has(string flag) { return flags.Contains(flag); }
        public void Set(string flag) { if (!string.IsNullOrEmpty(flag)) flags.Add(flag); }
        public void Clear(string flag) { flags.Remove(flag); }

        public IEnumerable<string> SeenEvents { get { return seen; } }
        public IEnumerable<string> Flags { get { return flags; } }
    }
}
