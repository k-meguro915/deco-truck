using System;
using System.IO;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>撮影スタジオの写真の切り取りと保存（保存先は PhotoMode と同じフォルダ）。</summary>
    public static class PhotoFile
    {
        /// <summary>まんなかを aspect（横 ÷ 縦。0 ならそのまま）の形に切り取る。</summary>
        public static Texture2D Crop(Texture2D src, float aspect)
        {
            int w = src.width, h = src.height;
            if (aspect > 0f)
            {
                if (aspect < (float)w / h) w = Mathf.RoundToInt(h * aspect);
                else h = Mathf.RoundToInt(w / aspect);
            }
            Color[] px = src.GetPixels((src.width - w) / 2, (src.height - h) / 2, w, h);
            Texture2D t = new Texture2D(w, h, TextureFormat.RGB24, false) { name = "Photograph" };   // 透明度は持たせない
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        /// <summary>PNG で保存する。保存できたら場所を返す。できなければ null で、error に理由。</summary>
        public static string Save(Texture2D photo, out string error)
        {
            error = null;
            try
            {
                Directory.CreateDirectory(PhotoMode.PhotoFolder);
                string path = Path.Combine(PhotoMode.PhotoFolder, "Photograph_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".png");
                File.WriteAllBytes(path, photo.EncodeToPNG());
                Debug.Log("[PhotoStudio] 写真を保存した：" + path);
                return path;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                Debug.LogWarning("[PhotoStudio] 写真を保存できなかった: " + ex);
                return null;
            }
        }
    }
}
