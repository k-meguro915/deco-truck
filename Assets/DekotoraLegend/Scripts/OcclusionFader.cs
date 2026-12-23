using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DekotoraLegend
{
    /// <summary>
    /// 追いかけ視点で、カメラとトラックの間に入ったもの（上を通る道路・看板）を半透明にする。
    /// 見通しは、トラックの少し上からカメラへ球を飛ばして調べる（Physics.SphereCastAll）。
    ///   ・上の道路：道路生成が付けている路面の当たり判定で見つけ、同じまとまり（Chunk）の床・壁なども一緒に透かす
    ///   ・看板：CameraOccluder が後から付けたトリガーの当たり判定で見つける
    /// 道路生成のスクリプトは変えない。透かすときだけ、その見た目の材質を半透明の写しに差し替え、
    /// 見通しから外れたら少しずつ戻して、元の材質に戻す。
    /// 半透明にできない材質（文字など）は、影だけ残して見えなくする。
    /// </summary>
    [DefaultExecutionOrder(100)]   // ChaseCamera がカメラを動かした後
    [RequireComponent(typeof(ChaseCamera))]
    public class OcclusionFader : MonoBehaviour
    {
        const float MinAlpha = 0.22f;      // 透かしたときの濃さ
        const float FadeOutSpeed = 6f;     // 透けていく速さ（1 秒あたり）
        const float FadeInSpeed = 2.5f;    // 戻る速さ
        const float Hold = 0.35f;          // 見通しから外れても、この秒数は透かしたまま（ちらつき防止）
        const float Radius = 0.6f;         // 見通しの球の半径

        class Faded
        {
            public Material[] original;
            public ShadowCastingMode shadow;
            public bool hidden;          // 半透明にできず、影だけにした
            public Color[] baseColors;
            public float alpha = 1f;
            public float lastSeen;
        }

        ChaseCamera chase;
        readonly Dictionary<Renderer, Faded> faded = new Dictionary<Renderer, Faded>();
        readonly Dictionary<Collider, Renderer[]> groupCache = new Dictionary<Collider, Renderer[]>();
        static readonly Dictionary<Material, Material> clearCache = new Dictionary<Material, Material>();
        readonly List<Renderer> drop = new List<Renderer>();
        MaterialPropertyBlock mpb, empty;
        int mask;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        void Awake()
        {
            chase = GetComponent<ChaseCamera>();
            mpb = new MaterialPropertyBlock();
            empty = new MaterialPropertyBlock();
            mask = ~((1 << NightVisuals.TruckLayer) | (1 << NightVisuals.WetLayer) | (1 << NaviMap.NaviLayer));
        }

        void OnDisable() { RestoreAll(); }

        void LateUpdate()
        {
            Transform target = chase != null ? chase.target : null;
            if (target == null || chase.mode != CameraMode.Chase)
            {
                if (faded.Count > 0) RestoreAll();
                return;
            }
            CameraOccluder.ScanNewRoots();
            Detect(target);
            Animate();
        }

        void Detect(Transform target)
        {
            Vector3 focus = target.position + Vector3.up * 1.8f;
            Vector3 to = transform.position - focus;
            float dist = to.magnitude;
            if (dist < 0.5f) return;
            Vector3 dir = to / dist;

            // トラックが今走っている路面（これは透かさない）
            Collider ground = null;
            RaycastHit gh;
            if (Physics.Raycast(target.position + Vector3.up * 1.5f, Vector3.down, out gh, 6f, mask, QueryTriggerInteraction.Ignore)) ground = gh.collider;

            RaycastHit[] hits = Physics.SphereCastAll(focus, Radius, dir, dist, mask, QueryTriggerInteraction.Collide);
            float now = Time.time;
            foreach (RaycastHit h in hits)
            {
                Collider c = h.collider;
                if (c == null || c == ground || c.attachedRigidbody != null) continue;   // 自分の路面・車は透かさない
                Renderer[] rs;
                if (c.isTrigger)
                {
                    CameraOccluder occ = c.GetComponent<CameraOccluder>();
                    if (occ == null) continue;   // 区間の判定など、見た目でないトリガー
                    rs = occ.renderers;
                }
                else
                {
                    // 下にあるもの（坂の先の路面・地面）は見通しを遮っていても透かさない
                    if (h.distance > 0f && h.point.y < focus.y - 0.5f) continue;
                    if (!groupCache.TryGetValue(c, out rs))
                    {
                        rs = RoadGroup(c, ground, h.distance > 0f ? h.point : c.bounds.center);
                        groupCache[c] = rs;
                    }
                }
                foreach (Renderer r in rs) Mark(r, now);
            }
        }

        /// <summary>
        /// 路面の当たり判定から、一緒に透かす見た目を集める：その路面と、同じ親の中で当たった所の近くにある床・壁など。
        /// 今走っている路面と同じ親のときは（同じ道路が上を回っている所）、当たった路面だけにする。
        /// </summary>
        static Renderer[] RoadGroup(Collider c, Collider ground, Vector3 point)
        {
            List<Renderer> list = new List<Renderer>();
            Renderer own = c.GetComponent<Renderer>();
            if (own != null) list.Add(own);
            Transform parent = c.transform.parent;
            if (parent != null && (ground == null || ground.transform.parent != parent))
            {
                foreach (Renderer r in parent.GetComponentsInChildren<Renderer>(false))
                {
                    if (r == own || r is ParticleSystemRenderer) continue;
                    if (r.bounds.SqrDistance(point) < 9f) list.Add(r);
                }
            }
            return list.ToArray();
        }

        void Mark(Renderer r, float now)
        {
            if (r == null || !r.enabled) return;
            Faded f;
            if (!faded.TryGetValue(r, out f))
            {
                f = Begin(r);
                faded[r] = f;
            }
            f.lastSeen = now;
        }

        Faded Begin(Renderer r)
        {
            Faded f = new Faded { original = r.sharedMaterials, shadow = r.shadowCastingMode };
            Material[] clear = new Material[f.original.Length];
            f.baseColors = new Color[f.original.Length];
            for (int i = 0; i < clear.Length; i++)
            {
                Material src = f.original[i];
                Material m = Clear(src);
                if (m == null) { f.hidden = true; break; }
                clear[i] = m;
                f.baseColors[i] = src.HasProperty(BaseColorId) ? src.GetColor(BaseColorId) : Color.white;
            }
            if (f.hidden) r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;   // 影だけ残す
            else r.sharedMaterials = clear;
            return f;
        }

        /// <summary>URP の Lit 系の材質の、半透明の写し（材質ごとに 1 つ作って使い回す）。できない材質は null。</summary>
        static Material Clear(Material src)
        {
            if (src == null) return null;
            Material m;
            if (clearCache.TryGetValue(src, out m)) return m;
            if (!src.HasProperty("_Surface") || !src.HasProperty(BaseColorId)) { clearCache[src] = null; return null; }
            m = new Material(src) { name = src.name + " (透かし)" };
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            if (m.HasProperty("_AlphaClip")) m.SetFloat("_AlphaClip", 0f);
            m.DisableKeyword("_ALPHATEST_ON");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            clearCache[src] = m;
            return m;
        }

        void Animate()
        {
            float now = Time.time, dt = Time.deltaTime;
            drop.Clear();
            foreach (KeyValuePair<Renderer, Faded> kv in faded)
            {
                Renderer r = kv.Key;
                Faded f = kv.Value;
                if (r == null) { drop.Add(r); continue; }
                bool want = now - f.lastSeen <= Hold;
                f.alpha = want ? Mathf.MoveTowards(f.alpha, MinAlpha, FadeOutSpeed * dt) : Mathf.MoveTowards(f.alpha, 1f, FadeInSpeed * dt);
                if (!want && f.alpha >= 1f) { Restore(r, f); drop.Add(r); continue; }
                if (f.hidden) continue;
                for (int i = 0; i < f.baseColors.Length; i++)
                {
                    Color c = f.baseColors[i];
                    c.a *= f.alpha;
                    r.GetPropertyBlock(mpb, i);
                    mpb.SetColor(BaseColorId, c);
                    r.SetPropertyBlock(mpb, i);
                }
            }
            foreach (Renderer r in drop) faded.Remove(r);
        }

        void Restore(Renderer r, Faded f)
        {
            if (r == null) return;
            if (f.hidden) r.shadowCastingMode = f.shadow;
            else
            {
                r.sharedMaterials = f.original;
                empty.Clear();
                for (int i = 0; i < f.original.Length; i++) r.SetPropertyBlock(empty, i);
            }
        }

        void RestoreAll()
        {
            foreach (KeyValuePair<Renderer, Faded> kv in faded) Restore(kv.Key, kv.Value);
            faded.Clear();
            groupCache.Clear();
        }
    }
}
