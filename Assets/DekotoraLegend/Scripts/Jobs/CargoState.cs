using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 走行中の荷物の状態。傷みの計算（揺れ・急な動き・接触・段差）と鮮度の計算は、全部ここにある。
    /// トラック（TruckController）は、起きたことをここに伝えるだけ。傷みの強さを直すときは下の数字を変える。
    /// </summary>
    public class CargoState
    {
        const float StrapMul = 0.5f;        // 固定ベルトがあると傷みが半分
        const float JoltAccel = 7f;         // これより強い衝撃（m/s²）で、どの荷物も傷む
        const float SwayAccel = 4f;         // 揺れに弱い荷物は、ならした前後・左右の動きがこれを超えると傷む
        const float AccelDamage = 1.2f;     // 超えた分 1m/s² ごとに、1秒で傷む量（%）
        const float HitDamage = 3f;         // 接触の強さ 1m/s ごとに傷む量（%）
        const float BumpDamage = 0.4f;      // 段差で、安全な速さを 1km/h 超えるごとに傷む量（%）
        const float SwaySmoothSec = 0.25f;
        const float SwayQuietSec = 0.5f;    // 揺れがおさまってから知らせるまで

        /// <summary>荷物の状態（%。100 が無傷）。</summary>
        public float Integrity { get; private set; } = 100f;
        /// <summary>固定ベルトを使っているか。</summary>
        public bool Strapped { get; private set; }

        float fragility = 1f;
        bool delicate;
        Vector3 smoothAccel;
        float swayDamage, swayQuiet;

        /// <summary>荷物を積み直す（job が null なら空荷）。</summary>
        public void Load(JobDef job, bool strapped)
        {
            Integrity = 100f;
            Strapped = strapped;
            fragility = job != null ? job.fragility : 1f;
            delicate = job != null && job.delicate;
            swayDamage = 0f;
            swayQuiet = 0f;
            ResetSway();
        }

        /// <summary>壊れやすさと固定ベルトを入れて傷める。傷んだ量（%）を返す。</summary>
        float Damage(float amount)
        {
            float d = amount * fragility * (Strapped ? StrapMul : 1f);
            Integrity = Mathf.Max(0f, Integrity - d);
            return d;
        }

        /// <summary>強い衝撃（accel は m/s²）。傷む強さだったら true。</summary>
        public bool Jolt(float accel, float dt)
        {
            if (accel <= JoltAccel) return false;
            Damage((accel - JoltAccel) * AccelDamage * dt);
            return true;
        }

        /// <summary>車や障害物との接触（strength は速さの変化 m/s）。</summary>
        public void Hit(float strength) { Damage(strength * HitDamage); }

        /// <summary>段差を越えた。傷んだ量（%）を返す（安全な速さなら 0）。</summary>
        public float Bump(float speedKmh, float safeKmh)
        {
            return speedKmh > safeKmh ? Damage((speedKmh - safeKmh) * BumpDamage) : 0f;
        }

        /// <summary>
        /// 揺れに弱い荷物：急ブレーキ・急ハンドルの間だけ少しずつ傷む（毎回の物理の更新で呼ぶ）。
        /// 揺れがおさまったら、傷んだ分をまとめて返す（知らせることが無ければ 0）。
        /// </summary>
        public float Sway(Vector3 accel, float dt)
        {
            if (!delicate) return 0f;
            accel.y = 0f;   // 上下の細かい揺れは入れない（段差は Bump で傷む）
            smoothAccel = Vector3.Lerp(smoothAccel, Vector3.ClampMagnitude(accel, 12f), 1f - Mathf.Exp(-dt / SwaySmoothSec));
            float over = smoothAccel.magnitude - SwayAccel;
            if (over > 0f)
            {
                swayDamage += Damage(over * AccelDamage * dt);
                swayQuiet = 0f;
                return 0f;
            }
            swayQuiet += dt;
            if (swayQuiet < SwayQuietSec) return 0f;
            float total = swayDamage;
            swayDamage = 0f;
            return total >= 1f ? total : 0f;
        }

        /// <summary>車を置き直したとき（前の動きの続きで傷まないように）。</summary>
        public void ResetSway() { smoothAccel = Vector3.zero; }

        // =====================================================================
        // 鮮度（経過時間と納期から決まる）
        // =====================================================================

        /// <summary>鮮度のある荷物か。</summary>
        public static bool IsFresh(JobDef job) { return job != null && job.freshRate > 0f; }

        /// <summary>
        /// 荷物の鮮度（%）。時間とともに落ち、納期を過ぎると大きく落ちる。
        /// 落ちる速さは荷物ごと（CargoData.freshRate）。荷室の冷凍装置（パーツ）で遅くなる。
        /// </summary>
        public static float Freshness(JobDef job, PlayerState state, float elapsed, float limit)
        {
            if (limit <= 0f || !IsFresh(job)) return 100f;
            float drop = 35f * elapsed / limit;
            if (elapsed > limit) drop += 30f + (elapsed - limit) * 0.3f;
            float rate = job.freshRate * (state != null ? state.FreshFallMul : 1f);
            return Mathf.Clamp(100f - drop * rate, 20f, 100f);
        }
    }
}
