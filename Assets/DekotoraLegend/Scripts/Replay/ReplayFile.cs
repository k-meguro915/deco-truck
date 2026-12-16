using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// リプレイのファイル（.dkr）。「ピクチャ/デコトラ・レジェンド/リプレイ」に置く。
    /// ほかの人のファイルもここに入れれば一覧に出て、見られる（道は毎回同じに作るので、同じ版のゲームなら同じ走りになる）。
    /// 中身（gzip で圧縮）：
    ///   "DKRP"・形式の番号・見出し（ReplayHeader の JSON）・手描きの絵（PNG×3）・
    ///   トラックのコマ・車輪・区間ごとの周りの車・出来事
    /// </summary>
    public static class ReplayFile
    {
        public const int Format = 1;
        public const string Extension = ".dkr";
        const string Magic = "DKRP";

        public static string Folder
        {
            get
            {
                string pics = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
                if (string.IsNullOrEmpty(pics)) pics = Application.persistentDataPath;
                return Path.Combine(Path.Combine(pics, "デコトラ・レジェンド"), "リプレイ");
            }
        }

        /// <summary>一覧の 1 行ぶん（中身は読まず、見出しだけ）。</summary>
        public class Entry
        {
            public string path;
            public ReplayHeader header;
            public DateTime written;
            public long bytes;
            public bool OtherVersion { get { return header != null && header.gameVersion != Application.version; } }
        }

        // =====================================================================
        // 保存
        // =====================================================================
        /// <summary>保存して、ファイルの場所を返す（できなければ null）。</summary>
        public static string Save(ReplayData data)
        {
            if (data == null || !data.Playable) return null;
            try
            {
                Directory.CreateDirectory(Folder);
                string path = Path.Combine(Folder, "Replay_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + Extension);
                data.header.format = Format;
                data.header.gameVersion = Application.version;
                data.header.savedAt = DateTime.Now.ToString("yyyy/MM/dd HH:mm");
                data.header.duration = data.Duration;
                if (data.design != null) data.header.designJson = JsonUtility.ToJson(data.design);
                using (FileStream fs = File.Create(path))
                using (GZipStream gz = new GZipStream(fs, CompressionMode.Compress))
                using (BinaryWriter w = new BinaryWriter(gz, Encoding.UTF8))
                    Write(w, data);
                return path;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Replay] 保存できなかった: " + e.Message);
                return null;
            }
        }

        static void Write(BinaryWriter w, ReplayData d)
        {
            w.Write(Encoding.ASCII.GetBytes(Magic));
            w.Write(Format);
            w.Write(JsonUtility.ToJson(d.header));
            for (int i = 0; i < 3; i++)
            {
                Texture2D t = d.design != null && d.design.paint != null && i < d.design.paint.Length ? d.design.paint[i] : null;
                byte[] png = t != null ? t.EncodeToPNG() : new byte[0];
                w.Write(png.Length);
                w.Write(png);
            }

            w.Write(d.clockStart);
            w.Write(d.wheelCount);
            w.Write(d.truck.Count);
            foreach (ReplayData.TruckSample s in d.truck)
            {
                w.Write(s.t);
                W(w, s.pos);
                W(w, s.rot);
                W(w, s.vel);
                w.Write(s.rpm);
                w.Write(s.throttle);
                w.Write(s.steer);
                w.Write(s.damage);
                w.Write((byte)s.blinker);
                w.Write((byte)((s.lampOn ? 1 : 0) | (s.horn ? 2 : 0)));
                w.Write((short)s.segment);
            }
            for (int i = 0; i < d.wheelPos.Count; i++)
            {
                W(w, d.wheelPos[i]);
                W(w, d.wheelRot[i]);
            }

            w.Write(d.segments.Count);
            foreach (ReplayData.Segment s in d.segments)
            {
                w.Write(s.highway);
                w.Write(s.cars.Length);
                w.Write(s.times.Count);
                foreach (float t in s.times) w.Write(t);
                for (int i = 0; i < s.pos.Count; i++)
                {
                    W(w, s.pos[i]);
                    W(w, s.rot[i]);
                    w.Write(s.flags[i]);
                }
            }

            w.Write(d.events.Count);
            foreach (ReplayData.Event e in d.events)
            {
                w.Write(e.t);
                w.Write((byte)e.kind);
                W(w, e.point);
                W(w, e.normal);
                W(w, e.vel);
                w.Write(e.strength);
            }
        }

        static void W(BinaryWriter w, Vector3 v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
        static void W(BinaryWriter w, Quaternion q) { w.Write(q.x); w.Write(q.y); w.Write(q.z); w.Write(q.w); }
        static Vector3 V(BinaryReader r) { return new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); }
        static Quaternion Q(BinaryReader r) { return new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); }

        // =====================================================================
        // 読み込み
        // =====================================================================
        /// <summary>フォルダのリプレイの一覧（新しい順）。読めないファイルは飛ばす。</summary>
        public static List<Entry> List()
        {
            List<Entry> list = new List<Entry>();
            try
            {
                if (!Directory.Exists(Folder)) return list;
                foreach (string f in Directory.GetFiles(Folder, "*" + Extension))
                {
                    ReplayHeader h = ReadHeader(f);
                    if (h == null) continue;
                    FileInfo fi = new FileInfo(f);
                    list.Add(new Entry { path = f, header = h, written = fi.LastWriteTime, bytes = fi.Length });
                }
            }
            catch (Exception e) { Debug.LogWarning("[Replay] 一覧を読めなかった: " + e.Message); }
            list.Sort((a, b) => b.written.CompareTo(a.written));
            return list;
        }

        static ReplayHeader ReadHeader(string path)
        {
            try
            {
                using (FileStream fs = File.OpenRead(path))
                using (GZipStream gz = new GZipStream(fs, CompressionMode.Decompress))
                using (BinaryReader r = new BinaryReader(gz, Encoding.UTF8))
                    return ReadStart(r);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Replay] " + Path.GetFileName(path) + " を読めなかった: " + e.Message);
                return null;
            }
        }

        static ReplayHeader ReadStart(BinaryReader r)
        {
            if (Encoding.ASCII.GetString(r.ReadBytes(4)) != Magic) throw new InvalidDataException("リプレイのファイルではない");
            int format = r.ReadInt32();
            if (format > Format) throw new InvalidDataException("新しい版のゲームで作ったファイル（形式 " + format + "）");
            ReplayHeader h = JsonUtility.FromJson<ReplayHeader>(r.ReadString());
            if (h == null || h.job == null) throw new InvalidDataException("見出しが壊れている");
            return h;
        }

        /// <summary>全部読む（できなければ null）。周りの車は区間の Bind で後から入れる。</summary>
        public static ReplayData Load(string path)
        {
            try
            {
                using (FileStream fs = File.OpenRead(path))
                using (GZipStream gz = new GZipStream(fs, CompressionMode.Decompress))
                using (BinaryReader r = new BinaryReader(gz, Encoding.UTF8))
                    return Read(r);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Replay] " + Path.GetFileName(path) + " を読めなかった: " + e.Message);
                return null;
            }
        }

        static ReplayData Read(BinaryReader r)
        {
            ReplayData d = new ReplayData();
            d.header = ReadStart(r);
            byte[][] paints = new byte[3][];
            for (int i = 0; i < 3; i++) paints[i] = r.ReadBytes(r.ReadInt32());
            d.design = MakeDesign(d.header.designJson, paints);

            d.clockStart = r.ReadSingle();
            d.wheelCount = r.ReadInt32();
            int n = r.ReadInt32();
            for (int i = 0; i < n; i++)
            {
                ReplayData.TruckSample s = new ReplayData.TruckSample();
                s.t = r.ReadSingle();
                s.pos = V(r);
                s.rot = Q(r);
                s.vel = V(r);
                s.rpm = r.ReadSingle();
                s.throttle = r.ReadSingle();
                s.steer = r.ReadSingle();
                s.damage = r.ReadSingle();
                s.blinker = (Blinker)r.ReadByte();
                byte f = r.ReadByte();
                s.lampOn = (f & 1) != 0;
                s.horn = (f & 2) != 0;
                s.segment = r.ReadInt16();
                d.truck.Add(s);
            }
            for (int i = 0; i < n * d.wheelCount; i++)
            {
                d.wheelPos.Add(V(r));
                d.wheelRot.Add(Q(r));
            }

            int segs = r.ReadInt32();
            for (int k = 0; k < segs; k++)
            {
                ReplayData.Segment s = new ReplayData.Segment();
                s.highway = r.ReadBoolean();
                s.cars = new TrafficCar[r.ReadInt32()];
                int times = r.ReadInt32();
                for (int i = 0; i < times; i++) s.times.Add(r.ReadSingle());
                for (int i = 0; i < times * s.cars.Length; i++)
                {
                    s.pos.Add(V(r));
                    s.rot.Add(Q(r));
                    s.flags.Add(r.ReadByte());
                }
                d.segments.Add(s);
            }

            int events = r.ReadInt32();
            for (int i = 0; i < events; i++)
            {
                ReplayData.Event e = new ReplayData.Event();
                e.t = r.ReadSingle();
                e.kind = (ReplayData.EventKind)r.ReadByte();
                e.point = V(r);
                e.normal = V(r);
                e.vel = V(r);
                e.strength = r.ReadSingle();
                d.events.Add(e);
            }
            // 区間の番号が壊れていないか
            foreach (ReplayData.TruckSample s in d.truck)
                if (s.segment < 0 || s.segment >= d.segments.Count) throw new InvalidDataException("区間の番号が壊れている");
            return d;
        }

        /// <summary>見出しの絵柄の JSON と手描きの絵から、荷台の絵柄を作る（無ければ null：自分の絵柄で見せる）。</summary>
        static CustomDesign MakeDesign(string json, byte[][] paints)
        {
            if (string.IsNullOrEmpty(json)) return null;
            CustomDesign d = JsonUtility.FromJson<CustomDesign>(json);
            if (d == null) return null;
            if (d.side == null) d.side = new CustomDesign.BoardDesign();
            if (d.rear == null) d.rear = new CustomDesign.BoardDesign();
            if (d.andon == null) d.andon = new CustomDesign.BoardDesign();
            d.paint = new Texture2D[3];
            for (int i = 0; i < 3; i++)
            {
                d.paint[i] = CustomDesign.NewPaint(i);
                if (paints[i] == null || paints[i].Length == 0) continue;
                Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (t.LoadImage(paints[i]) && t.width == d.paint[i].width && t.height == d.paint[i].height)
                {
                    d.paint[i].SetPixels32(t.GetPixels32());
                    d.paint[i].Apply();
                }
                UnityEngine.Object.Destroy(t);
            }
            return d;
        }

        public static bool Delete(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Replay] 消せなかった: " + e.Message);
                return false;
            }
        }
    }
}
