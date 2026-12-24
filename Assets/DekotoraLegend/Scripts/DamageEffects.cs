using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// ぶつかったときの火花と金属音、壁や車にこすりつけたときの火花と擦れる音、
    /// 損傷が大きくなったときのボンネットからの煙。損傷の数字は TruckController が増やし、ここは見た目と音だけ。
    /// 電球が切れたりちらついたりするのは DecoLightShow（DecoBulb シェーダー）の担当。
    /// </summary>
    public class DamageEffects : MonoBehaviour
    {
        TruckController truck;
        ParticleSystem sparks, smoke;
        AudioSource crashSrc, scrapeSrc;
        AudioClip crashClip;
        Light flash;
        float flashUntil;
        float scrapeLevel, scrapeTarget, scrapeSeen;
        float lastCrash;

        /// <summary>ぶつかった（位置・面の向き・相対速度・強さ）。リプレイの記録に使う。</summary>
        public event System.Action<Vector3, Vector3, Vector3, float> Crashed;
        /// <summary>こすった（位置・面の向き・こすった向きの速度・速さ）。リプレイの記録に使う。</summary>
        public event System.Action<Vector3, Vector3, Vector3, float> Scraped;

        static readonly Vector3 HoodPoint = new Vector3(0f, 2.05f, 5.35f);   // 煙の出どころ（キャブ前面、グリルの上）

        public static DamageEffects Attach(TruckController truck)
        {
            DamageEffects d = truck.gameObject.AddComponent<DamageEffects>();
            d.truck = truck;
            d.Build();
            return d;
        }

        // =====================================================================
        // 準備
        // =====================================================================
        static Material ParticleMat(string shaderName, float intensity)
        {
            Shader s = Shader.Find(shaderName);
            if (s == null) s = Resources.Load<Shader>("Shaders/" + shaderName.Substring(shaderName.IndexOf('/') + 1));
            if (s == null) return null;
            Material m = new Material(s);
            if (m.HasProperty("_Intensity")) m.SetFloat("_Intensity", intensity);
            return m;
        }

        void Build()
        {
            // ---- 火花：重力で落ちながら、速さの方向に伸びる光の粒 ----
            GameObject go = new GameObject("Sparks");
            go.transform.SetParent(transform, false);
            sparks = go.AddComponent<ParticleSystem>();
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = sparks.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.55f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
            main.gravityModifier = 1.4f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 1500;
            var em = sparks.emission; em.enabled = false;
            var shape = sparks.shape; shape.enabled = false;
            var col = sparks.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.95f, 0.75f), 0f), new GradientColorKey(new Color(1f, 0.55f, 0.12f), 0.35f), new GradientColorKey(new Color(0.8f, 0.12f, 0.02f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var size = sparks.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));
            var coll = sparks.collision;     // 路面で跳ねる
            coll.enabled = true;
            coll.type = ParticleSystemCollisionType.World;
            coll.mode = ParticleSystemCollisionMode.Collision3D;
            coll.dampen = 0.45f;
            coll.bounce = 0.35f;
            coll.lifetimeLoss = 0.25f;
            coll.quality = ParticleSystemCollisionQuality.Low;
            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.035f;
            r.lengthScale = 1.2f;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sharedMaterial = ParticleMat("Dekotora/ParticleAdd", 9f);

            // ---- 煙：損傷が大きいとボンネットのあたりから上がる ----
            GameObject sgo = new GameObject("DamageSmoke");
            sgo.transform.SetParent(truck.VisualRoot != null ? truck.VisualRoot : transform, false);
            sgo.transform.localPosition = truck.MapPoint(HoodPoint);
            sgo.transform.localRotation = Quaternion.Euler(-70f, 0f, 0f);
            smoke = sgo.AddComponent<ParticleSystem>();
            smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var sm = smoke.main;
            sm.loop = true;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.2f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(1.0f, 2.2f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            sm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            sm.maxParticles = 300;
            sm.gravityModifier = -0.05f;
            var se = smoke.emission; se.rateOverTime = 0f;
            var ss = smoke.shape; ss.shapeType = ParticleSystemShapeType.Cone; ss.angle = 18f; ss.radius = 0.35f;
            var sc = smoke.colorOverLifetime;
            sc.enabled = true;
            Gradient sg = new Gradient();
            sg.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 1f, 1f), 0f), new GradientColorKey(new Color(0.7f, 0.7f, 0.72f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.1f), new GradientAlphaKey(0.6f, 0.55f), new GradientAlphaKey(0f, 1f) });
            sc.color = sg;
            var ssz = smoke.sizeOverLifetime;
            ssz.enabled = true;
            ssz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 3.2f));
            var srot = smoke.rotationOverLifetime;
            srot.enabled = true;
            srot.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
            ParticleSystemRenderer sr = sgo.GetComponent<ParticleSystemRenderer>();
            sr.renderMode = ParticleSystemRenderMode.Billboard;
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sr.sharedMaterial = ParticleMat("Dekotora/ParticleSmoke", 1f);
            smoke.Play();

            // ---- ぶつかった瞬間に周りを照らす光 ----
            GameObject lg = new GameObject("SparkFlash");
            lg.transform.SetParent(transform, false);
            flash = lg.AddComponent<Light>();
            flash.type = LightType.Point;
            flash.color = new Color(1f, 0.6f, 0.25f);
            flash.range = 7f;
            flash.intensity = 0f;
            flash.shadows = LightShadows.None;
            flash.enabled = false;

            // ---- 音（その場で作る）----
            crashClip = MakeCrashClip();
            crashSrc = gameObject.AddComponent<AudioSource>();
            crashSrc.playOnAwake = false;
            crashSrc.spatialBlend = 0f;
            scrapeSrc = gameObject.AddComponent<AudioSource>();
            scrapeSrc.clip = MakeScrapeClip();
            scrapeSrc.loop = true;
            scrapeSrc.volume = 0f;
            scrapeSrc.playOnAwake = false;
            scrapeSrc.spatialBlend = 0f;
        }

        // =====================================================================
        // ぶつかったとき・こすったとき
        // =====================================================================
        static bool IsGround(ContactPoint p) { return p.normal.y > 0.65f; }

        void OnCollisionEnter(Collision c)
        {
            if (c.contactCount == 0) return;
            ContactPoint p = c.GetContact(0);
            if (IsGround(p)) return;
            float hit = c.relativeVelocity.magnitude;
            if (hit < 2.5f) return;
            PlayCrash(p.point, p.normal, c.relativeVelocity, hit);
            if (Crashed != null) Crashed(p.point, p.normal, c.relativeVelocity, hit);
        }

        /// <summary>ぶつかった火花・光・音（リプレイからも呼ぶ）。</summary>
        public void PlayCrash(Vector3 point, Vector3 normal, Vector3 relVel, float hit)
        {
            float k = Mathf.Clamp01((hit - 2.5f) / 14f);
            EmitSparks(point, normal, relVel, Mathf.RoundToInt(Mathf.Lerp(25f, 160f, k)), Mathf.Lerp(5f, 13f, k));
            flash.transform.position = point + normal * 0.3f;
            flash.intensity = Mathf.Lerp(4f, 14f, k);
            flash.enabled = true;
            flashUntil = Time.time + 0.12f;
            if (Time.time - lastCrash > 0.12f)
            {
                lastCrash = Time.time;
                crashSrc.pitch = Random.Range(0.85f, 1.15f) * Mathf.Lerp(1.15f, 0.8f, k);
                crashSrc.PlayOneShot(crashClip, Mathf.Lerp(0.35f, 1f, k));
            }
        }

        void OnCollisionStay(Collision c)
        {
            if (c.contactCount == 0) return;
            ContactPoint p = c.GetContact(0);
            if (IsGround(p)) return;
            // 接している面に沿った速さ ＝ こすっている速さ
            Vector3 v = c.relativeVelocity;
            Vector3 slide = v - Vector3.Dot(v, p.normal) * p.normal;
            float sp = slide.magnitude;
            if (sp < 1.5f) return;
            PlayScrape(p.point, p.normal, slide, sp, 1f);
            if (Scraped != null) Scraped(p.point, p.normal, slide, sp);
        }

        /// <summary>こすった火花・音（リプレイからも呼ぶ）。countScale は火花の数の倍率（記録は間引いているので多めに出す）。</summary>
        public void PlayScrape(Vector3 point, Vector3 normal, Vector3 slide, float sp, float countScale)
        {
            float k = Mathf.Clamp01((sp - 1.5f) / 18f);
            scrapeTarget = Mathf.Max(Time.time - scrapeSeen > 0.05f ? 0f : scrapeTarget, Mathf.Lerp(0.25f, 1f, k));
            scrapeSeen = Time.time;
            int n = Mathf.RoundToInt(Mathf.Lerp(2f, 12f, k) * Time.fixedDeltaTime * 50f * countScale);
            EmitSparks(point, normal, -slide, n, Mathf.Lerp(3f, 9f, k));
            if (Random.value < 0.25f)
            {
                flash.transform.position = point + normal * 0.3f;
                flash.intensity = Random.Range(2f, 6f);
                flash.enabled = true;
                flashUntil = Time.time + 0.05f;
            }
        }

        void EmitSparks(Vector3 at, Vector3 normal, Vector3 relVel, int count, float speed)
        {
            if (sparks == null) return;
            // 火花はぶつかった面から跳ね返り、こすった向きへ流れる
            Vector3 along = relVel.sqrMagnitude > 0.01f ? relVel.normalized : normal;
            ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = (normal * Random.Range(0.3f, 1f) + along * Random.Range(0.2f, 1.2f) + Random.insideUnitSphere * 0.7f + Vector3.up * 0.4f).normalized;
                ep.position = at + Random.insideUnitSphere * 0.12f;
                ep.velocity = dir * speed * Random.Range(0.4f, 1.3f) + (truck.Body != null ? truck.Velocity * 0.6f : Vector3.zero);
                ep.startLifetime = Random.Range(0.18f, 0.6f);
                ep.startSize = Random.Range(0.02f, 0.055f);
                sparks.Emit(ep, 1);
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (flash != null && flash.enabled && Time.time > flashUntil)
            {
                flash.intensity = Mathf.MoveTowards(flash.intensity, 0f, 80f * dt);
                if (flash.intensity <= 0.01f) flash.enabled = false;
            }

            // こする音：こすっている間だけ大きく、離れたらすっと消える
            if (Time.time - scrapeSeen > 0.08f) scrapeTarget = 0f;
            scrapeLevel = Mathf.MoveTowards(scrapeLevel, scrapeTarget, (scrapeTarget > scrapeLevel ? 12f : 4f) * dt);
            if (scrapeLevel > 0.01f)
            {
                if (!scrapeSrc.isPlaying) scrapeSrc.Play();
                scrapeSrc.volume = scrapeLevel * 0.7f;
                scrapeSrc.pitch = 0.8f + scrapeLevel * 0.45f;
            }
            else if (scrapeSrc.isPlaying) scrapeSrc.Stop();

            // 煙：損傷 50% から出はじめ、100% に近いほど濃く黒くなる
            float damage = truck.ShownDamage;
            float s = Mathf.InverseLerp(50f, 100f, damage);
            var em = smoke.emission;
            em.rateOverTime = s <= 0f ? 0f : Mathf.Lerp(5f, 34f, s);
            var main = smoke.main;
            // 夜でも見えるよう、街の明かりを受けた明るめの灰色。壊れるほど黒っぽく
            main.startColor = Color.Lerp(new Color(0.62f, 0.6f, 0.62f, 0.7f), new Color(0.34f, 0.33f, 0.35f, 1f), s);
        }

        // =====================================================================
        // 音を作る
        // =====================================================================
        static AudioClip MakeCrashClip()
        {
            const int rate = 44100;
            int n = (int)(rate * 0.9f);
            float[] d = new float[n];
            System.Random rnd = new System.Random(7);
            float lp = 0f;
            // 鉄板がへこむ鈍い音（低い衝撃）＋ 金属が鳴る高い響き（倍音がずれた音の重ね）＋ ザッという雑音
            float[] partials = { 187f, 311f, 463f, 742f, 1129f, 1873f, 2741f };
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float noise = (float)(rnd.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.25f;
                float thump = Mathf.Sin(2f * Mathf.PI * 62f * t * (1f - t * 0.6f)) * Mathf.Exp(-t * 14f) * 0.9f;
                float ring = 0f;
                for (int k = 0; k < partials.Length; k++)
                    ring += Mathf.Sin(2f * Mathf.PI * partials[k] * t + k) * Mathf.Exp(-t * (4.5f + k * 1.6f)) / (1f + k * 0.5f);
                float crunch = lp * Mathf.Exp(-t * 7f) * 0.9f + noise * Mathf.Exp(-t * 30f) * 0.5f;
                d[i] = Mathf.Clamp((thump + ring * 0.32f + crunch) * 0.75f, -1f, 1f);
            }
            AudioClip c = AudioClip.Create("Crash", n, 1, rate, false);
            c.SetData(d, 0);
            return c;
        }

        static AudioClip MakeScrapeClip()
        {
            const int rate = 44100;
            int n = rate;   // 1秒をくり返す
            float[] d = new float[n];
            System.Random rnd = new System.Random(11);
            float bp1 = 0f, bp2 = 0f, env = 0.5f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float noise = (float)(rnd.NextDouble() * 2.0 - 1.0);
                // 帯域を絞った雑音（ギャリギャリ）
                bp1 += (noise - bp1) * 0.45f;
                bp2 += (bp1 - bp2) * 0.45f;
                float band = bp1 - bp2;
                if (i % 220 == 0) env = 0.35f + (float)rnd.NextDouble() * 0.65f;   // 引っかかるような揺れ
                float squeal = Mathf.Sin(2f * Mathf.PI * (2350f + 120f * Mathf.Sin(2f * Mathf.PI * 3f * t)) * t) * 0.12f;
                d[i] = Mathf.Clamp((band * 2.2f * env + squeal) * 0.8f, -1f, 1f);
            }
            // つなぎ目が鳴らないように、端を少しずつ重ねる
            int fade = 2000;
            for (int i = 0; i < fade; i++)
            {
                float a = i / (float)fade;
                d[i] = d[i] * a + d[n - fade + i] * (1f - a);
            }
            AudioClip c = AudioClip.Create("Scrape", n - fade, 1, rate, false);
            float[] trimmed = new float[n - fade];
            System.Array.Copy(d, trimmed, n - fade);
            c.SetData(trimmed, 0);
            return c;
        }
    }
}
