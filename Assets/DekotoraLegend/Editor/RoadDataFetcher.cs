// 実在高速道路データの取得（エディタ専用）
// 国土数値情報「高速道路時系列」(N06) と 国土地理院 標高タイルを、プロジェクト直下の RoadData フォルダに保存する。
// 出典：国土数値情報（高速道路時系列データ）国土交通省 / 国土地理院 標高タイル
#if UNITY_EDITOR
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class RoadDataFetcher
{
    const string ZipUrl = "https://nlftp.mlit.go.jp/ksj/gml/data/N06/N06-25/N06-25_GML.zip";
    static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "RoadData"));
    static bool busy;
    static double nextCheck;
    static readonly HttpClient http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };

    static RoadDataFetcher()
    {
        if (http.DefaultRequestHeaders.UserAgent.Count == 0) http.DefaultRequestHeaders.UserAgent.ParseAdd("DekotoraLegend/0.1 (trial game)");
        EditorApplication.update += Poll;
    }

    [DekoTool(DekoToolKind.Data, "高速", "実在高速データを取得", 32, "実在の高速道路のデータを今すぐ取りに行く")]
    public static void FetchNow() { nextCheck = 0; Poll(); }

    static void Poll()
    {
        if (busy || EditorApplication.timeSinceStartup < nextCheck) return;
        nextCheck = EditorApplication.timeSinceStartup + 5;
        try
        {
            Directory.CreateDirectory(Root);
            bool needZip = !File.Exists(Path.Combine(Root, "N06-25_HighwaySection.geojson"));
            string req = Path.Combine(Root, "dem_request.txt");
            string done = Path.Combine(Root, "dem_done.txt");
            bool needDem = File.Exists(req) && (!File.Exists(done) || File.GetLastWriteTimeUtc(done) < File.GetLastWriteTimeUtc(req));
            string ureq = Path.Combine(Root, "url_request.txt");
            string udone = Path.Combine(Root, "url_done.txt");
            bool needUrl = File.Exists(ureq) && (!File.Exists(udone) || File.GetLastWriteTimeUtc(udone) < File.GetLastWriteTimeUtc(ureq));
            string zreq = Path.Combine(Root, "zip_request.txt");
            string zdone = Path.Combine(Root, "zip_done.txt");
            if (File.Exists(zreq) && (!File.Exists(zdone) || File.GetLastWriteTimeUtc(zdone) < File.GetLastWriteTimeUtc(zreq)))
            {
                // zip_request.txt の各行「フォルダ<TAB>zip名」をまとめる（データの受け渡し用）
                busy = true;
                Task.Run(() =>
                {
                    try
                    {
                        foreach (var line in File.ReadAllLines(zreq))
                        {
                            var p = line.Split('\t');
                            if (p.Length < 2) continue;
                            string zip = Path.Combine(Root, p[1].Trim());
                            if (File.Exists(zip)) File.Delete(zip);
                            string dir = Path.Combine(Root, p[0].Trim());
                            using (var zs = File.Create(zip))
                            using (var za = new ZipArchive(zs, ZipArchiveMode.Create))
                            {
                                foreach (var f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                                {
                                    var en = za.CreateEntry(f.Substring(dir.Length + 1).Replace('\\', '/'), System.IO.Compression.CompressionLevel.NoCompression);
                                    using (var es = en.Open())
                                    using (var fs = File.OpenRead(f)) fs.CopyTo(es);
                                }
                            }
                        }
                        File.WriteAllText(zdone, "ok " + DateTime.Now);
                    }
                    catch (Exception e) { File.WriteAllText(zdone, "error " + e); }
                    finally { busy = false; }
                });
                return;
            }
            if (!needZip && !needDem && !needUrl) return;
            busy = true;
            if (needUrl && !needZip && !needDem) { Task.Run(() => WorkUrl(ureq, udone)); return; }
            Task.Run(() => Work(needZip, needDem, req, done));
        }
        catch (Exception e) { Debug.LogWarning("[RoadData] " + e.Message); }
    }

    // url_request.txt の各行「保存名<TAB>URL」を取得して RoadData に保存する（OpenStreetMap の Overpass など）
    static void WorkUrl(string ureq, string udone)
    {
        try
        {
            int ok = 0, fail = 0, skip = 0;
            long bytes = 0;
            var lines = File.ReadAllLines(ureq).Select(l => l.Split('\t')).Where(p => p.Length >= 2).ToArray();
            // 並列で取得。保存名にフォルダを含められる。既にあるファイルは取り直さない（PLATEAU の 3D Tiles など大量のとき用）
            Parallel.ForEach(lines, new ParallelOptions { MaxDegreeOfParallelism = 8 }, p =>
            {
                string path = Path.Combine(Root, p[0].Trim());
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    if (File.Exists(path) && new FileInfo(path).Length > 64) { System.Threading.Interlocked.Increment(ref skip); return; }
                    var r = http.GetAsync(p[1].Trim()).Result;
                    var data = r.Content.ReadAsByteArrayAsync().Result;
                    if (r.IsSuccessStatusCode) { File.WriteAllBytes(path, data); System.Threading.Interlocked.Increment(ref ok); System.Threading.Interlocked.Add(ref bytes, data.Length); }
                    else { File.WriteAllText(path + ".err", "http " + (int)r.StatusCode); System.Threading.Interlocked.Increment(ref fail); }
                }
                catch (Exception e) { try { File.WriteAllText(path + ".err", "error " + e.Message); } catch { } System.Threading.Interlocked.Increment(ref fail); }
            });
            File.WriteAllText(udone, $"ok {ok} skip {skip} fail {fail} bytes {bytes} {DateTime.Now}");
            return;
            File.WriteAllText(udone, $"ok {ok} fail {fail} {DateTime.Now}");
        }
        catch (Exception e) { File.WriteAllText(udone, "error " + e); }
        finally { busy = false; }
    }

    static void Work(bool needZip, bool needDem, string req, string done)
    {
        try
        {
            if (needZip)
            {
                var bytes = http.GetByteArrayAsync(ZipUrl).Result;
                using (var zip = new ZipArchive(new MemoryStream(bytes)))
                {
                    foreach (var e in zip.Entries)
                    {
                        if (!e.FullName.Contains("UTF-8/") || !e.Name.EndsWith(".geojson")) continue;
                        using (var s = e.Open())
                        using (var f = File.Create(Path.Combine(Root, e.Name))) s.CopyTo(f);
                    }
                }
                File.WriteAllText(Path.Combine(Root, "status.txt"), "zip ok " + DateTime.Now);
            }
            if (needDem)
            {
                string demDir = Path.Combine(Root, "dem");
                Directory.CreateDirectory(demDir);
                var tiles = File.ReadAllLines(req).Select(l => l.Trim()).Where(l => l.Length > 0).ToArray();
                int ok = 0, fail = 0;
                Parallel.ForEach(tiles, new ParallelOptions { MaxDegreeOfParallelism = 8 }, t =>
                {
                    string path = Path.Combine(demDir, t.Replace('/', '_') + ".txt");
                    if (File.Exists(path)) { ok++; return; }
                    try
                    {
                        var r = http.GetAsync("https://cyberjapandata.gsi.go.jp/xyz/dem/" + t + ".txt").Result;
                        if (r.IsSuccessStatusCode) { File.WriteAllText(path, r.Content.ReadAsStringAsync().Result); ok++; }
                        else { File.WriteAllText(path, "missing"); fail++; }
                    }
                    catch { fail++; }
                });
                // 取得したタイルを1ファイルにまとめる（16bit・0.1m 単位・gzip 圧縮で軽くする）
                using (var fs = File.Create(Path.Combine(Root, "dem_all.bin.gz")))
                using (var gz = new GZipStream(fs, System.IO.Compression.CompressionLevel.Optimal))
                using (var bw = new BinaryWriter(gz))
                {
                    foreach (var t in tiles)
                    {
                        string path = Path.Combine(demDir, t.Replace('/', '_') + ".txt");
                        if (!File.Exists(path)) continue;
                        string text = File.ReadAllText(path).Trim();
                        if (text == "missing") continue;
                        bw.Write(t);
                        var rows = text.Split('\n');
                        for (int y = 0; y < 256; y++)
                        {
                            var cells = y < rows.Length ? rows[y].Trim().Split(',') : new string[0];
                            for (int x = 0; x < 256; x++)
                            {
                                short v = short.MinValue;
                                if (x < cells.Length && float.TryParse(cells[x], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float h))
                                    v = (short)Mathf.Clamp(Mathf.RoundToInt(h * 10f), -32000, 32000);
                                bw.Write(v);
                            }
                        }
                    }
                }
                File.WriteAllText(done, $"ok {ok} fail {fail} {DateTime.Now}");
            }
        }
        catch (Exception e) { File.WriteAllText(Path.Combine(Root, "status.txt"), "error " + e); }
        finally { busy = false; }
    }
}
#endif
