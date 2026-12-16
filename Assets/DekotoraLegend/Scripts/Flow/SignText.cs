using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 看板の文字を、OS のフォントで絵（Texture2D）に書く。エディターで看板を作るときに使い、絵は PNG で保存する
    /// （フォントそのものはシーンに残さない）。
    /// 文字の形はフォントの文字の絵から 1 文字ずつ切り出し、RenderTexture に描いて読み取る。
    /// </summary>
    public static class SignText
    {
        static readonly string[] Gothic = { "Yu Gothic UI", "Meiryo UI", "Meiryo", "MS Gothic", "Hiragino Sans", "Noto Sans CJK JP" };
        const int FontSize = 128;

        /// <summary>bg の地に fg の色で text を 1 行、真ん中に書いた w×h の絵。fill は絵の幅・高さに対する文字の大きさの割合。</summary>
        public static Texture2D Bake(string text, int w, int h, Color fg, Color bg, float fill = 0.78f, string[] fonts = null)
        {
            Font font = Font.CreateDynamicFontFromOSFont(fonts ?? Gothic, FontSize);
            font.RequestCharactersInTexture(text, FontSize, FontStyle.Bold);

            float width = 0f, top = float.MinValue, bottom = float.MaxValue;
            CharacterInfo ci;
            foreach (char c in text)
            {
                if (!font.GetCharacterInfo(c, out ci, FontSize, FontStyle.Bold)) continue;
                width += ci.advance;
                if (c == ' ' || c == '　') continue;
                top = Mathf.Max(top, ci.maxY);
                bottom = Mathf.Min(bottom, ci.minY);
            }
            if (width <= 0f || top <= bottom) { top = FontSize; bottom = 0f; width = Mathf.Max(width, 1f); }
            float scale = Mathf.Min(w * fill / width, h * fill / (top - bottom));
            float pen = (w - width * scale) * 0.5f;
            float baseY = (h - (top - bottom) * scale) * 0.5f - bottom * scale;

            RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            GL.Clear(true, true, bg);
            GL.PushMatrix();
            GL.LoadPixelMatrix(0f, w, 0f, h);
            font.material.SetPass(0);
            GL.Begin(GL.QUADS);
            GL.Color(fg);
            foreach (char c in text)
            {
                if (!font.GetCharacterInfo(c, out ci, FontSize, FontStyle.Bold)) continue;
                float l = pen + ci.minX * scale, r = pen + ci.maxX * scale;
                float b = baseY + ci.minY * scale, t = baseY + ci.maxY * scale;
                GL.TexCoord(ci.uvBottomLeft); GL.Vertex3(l, b, 0f);
                GL.TexCoord(ci.uvTopLeft); GL.Vertex3(l, t, 0f);
                GL.TexCoord(ci.uvTopRight); GL.Vertex3(r, t, 0f);
                GL.TexCoord(ci.uvBottomRight); GL.Vertex3(r, b, 0f);
                pen += ci.advance * scale;
            }
            GL.End();
            GL.PopMatrix();

            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Sign_" + text.GetHashCode().ToString("X8") };
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply(true, false);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            if (Application.isPlaying) Object.Destroy(font); else Object.DestroyImmediate(font);
            return tex;
        }
    }
}
