// 走っているトラックを本物らしく見せる小さな仕掛け（TruckController が自分に付ける。実行時に作る仕組みの部品）
// ・接地影：車体の下に柔らかい影の板を敷く（夜は日の影が薄く、トラックが浮いて見えるため）
// ・タイヤの回転のぼかし：速くなるほど、ホイールの外側に「回ってぼけた円盤」を濃く重ねる
//   （ホイールの絵は 1 秒に数十回転するので、そのまま描くとスポークが止まって見えたり逆回りに見えたりする。リプレイの再生中も同じ）
using UnityEngine;

namespace DekotoraLegend
{
    [DisallowMultipleComponent]
    public class TruckRideFx : MonoBehaviour
    {
        const float WheelRadius = 0.5f;
        const float BlurStart = 8f;     // この回転の速さ（rad/s、約 14km/h）から重ね始める
        const float BlurFull = 30f;     // この速さ（約 54km/h）で一番濃くする
        const float BlurMax = 0.92f;

        static Texture2D blurTex, shadowTex;
        static Material blurMat, shadowMat;

        TruckController truck;
        Renderer[] discs;
        MaterialPropertyBlock block;
        float shownBlur = -1f;

        void Start()
        {
            truck = GetComponent<TruckController>();
            if (truck == null) { enabled = false; return; }
            int layer = gameObject.layer;

            // 接地影
            if (shadowMat == null)
            {
                shadowMat = Prim.MatGlass(new Color(0f, 0f, 0f, 0.62f), 0f);
                shadowMat.mainTexture = ShadowTexture();
                shadowMat.renderQueue = 3050;   // 濡れた路面の照り返しの後に描き、照り返しも暗くする
            }
            GameObject shadow = Prim.Quad("ContactShadow", transform, new Vector3(0f, 0.04f, -0.2f), Quaternion.Euler(90f, 0f, 0f), truck.Is4t ? 2.8f : 3.1f, truck.Is4t ? 9.2f : 11f, shadowMat);
            shadow.layer = layer;
            Renderer sr = shadow.GetComponent<Renderer>();
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sr.receiveShadows = false;

            // タイヤの回転のぼかし
            if (blurMat == null)
            {
                blurMat = Prim.MatGlass(Color.white, 0.35f);
                blurMat.mainTexture = BlurTexture();
            }
            block = new MaterialPropertyBlock();
            discs = new Renderer[truck.WheelCount];
            for (int i = 0; i < discs.Length; i++)
            {
                Transform w = truck.WheelVisual(i);
                if (w != null) discs[i] = MakeDisc(w, layer);
            }
        }

        Renderer MakeDisc(Transform wheel, int layer)
        {
            // ホイールの絵の外側の面の位置と大きさを、メッシュの範囲から求める（モデルのホイールでも、仮の円柱でも）
            float side = wheel.localPosition.x < 0f ? -1f : 1f;
            float outer = 0.2f, height = WheelRadius * 2f;
            bool any = false;
            foreach (MeshFilter mf in wheel.GetComponentsInChildren<MeshFilter>(false))
            {
                if (mf.sharedMesh == null) continue;
                Matrix4x4 m = wheel.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                Bounds b = mf.sharedMesh.bounds;
                for (int c = 0; c < 8; c++)
                {
                    Vector3 p = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1)));
                    float o = p.x * side;
                    if (!any || o > outer) outer = o;
                    any = true;
                }
            }
            // 板の表（-Z 側）を外へ向ける
            GameObject disc = Prim.Quad("SpinBlur", wheel, new Vector3(side * (outer + 0.012f), 0f, 0f), Quaternion.LookRotation(new Vector3(-side, 0f, 0f), Vector3.up), height * 0.98f, height * 0.98f, blurMat);
            disc.layer = layer;
            Renderer r = disc.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.enabled = false;
            return r;
        }

        void LateUpdate()
        {
            if (discs == null) return;
            float forward = Vector3.Dot(truck.Velocity, transform.forward);   // リプレイの再生中は記録の速さ
            float spin = Mathf.Abs(forward) / WheelRadius;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(BlurStart, BlurFull, spin)) * BlurMax;
            if (Mathf.Abs(k - shownBlur) < 0.005f) return;
            shownBlur = k;
            block.SetColor("_BaseColor", new Color(1f, 1f, 1f, k));
            block.SetColor("_Color", new Color(1f, 1f, 1f, k));
            foreach (Renderer r in discs)
            {
                if (r == null) continue;
                r.enabled = k > 0.01f;
                r.SetPropertyBlock(block);
            }
        }

        /// <summary>回ってぼけたホイール：外側は黒いタイヤ、内側は銀のリムが輪になって流れた絵。</summary>
        static Texture2D BlurTexture()
        {
            if (blurTex != null) return blurTex;
            const int N = 128;
            blurTex = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "WheelSpinBlur", wrapMode = TextureWrapMode.Clamp };
            Color[] px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float v, a = 1f;
                    if (r < 0.16f) v = 0.62f;                                            // ハブ
                    else if (r < 0.62f) v = 0.4f + 0.08f * Mathf.Sin(r * 60f) + 0.1f * (1f - r);   // スポークが流れた輪
                    else if (r < 0.69f) v = 0.7f;                                        // リムの縁
                    else v = 0.045f + 0.02f * Mathf.Sin(r * 140f);                       // タイヤ
                    a *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.94f, 1f, r));  // 縁を柔らかく
                    px[y * N + x] = new Color(v, v, v * 1.02f, a);
                }
            blurTex.SetPixels(px);
            blurTex.Apply(true, true);
            return blurTex;
        }

        /// <summary>接地影：角の丸い長方形が外へ向かって薄れる絵。</summary>
        static Texture2D ShadowTexture()
        {
            if (shadowTex != null) return shadowTex;
            const int W = 64, H = 192;
            shadowTex = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = "TruckContactShadow", wrapMode = TextureWrapMode.Clamp };
            Color[] px = new Color[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    // 端からの近さ（0：外の縁、1：中まで十分入った所）
                    float ex = Mathf.Min(x + 0.5f, W - x - 0.5f) / (W * 0.5f);
                    float ey = Mathf.Min(y + 0.5f, H - y - 0.5f) / (W * 0.5f);   // 縦も横と同じ幅でぼかす
                    float e = Mathf.Min(1f, Mathf.Sqrt(Mathf.Min(ex, 1f) * Mathf.Min(ey, 1f)));
                    float a = Mathf.SmoothStep(0f, 1f, e);
                    px[y * W + x] = new Color(1f, 1f, 1f, a * a);
                }
            shadowTex.SetPixels(px);
            shadowTex.Apply(true, true);
            return shadowTex;
        }
    }
}
