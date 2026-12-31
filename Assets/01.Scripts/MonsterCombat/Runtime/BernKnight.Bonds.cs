using UnityEngine;
using static UnityEngine.Mathf;

namespace OZGL4.Monsters
{
    public sealed partial class BernKnight
    {
        // 공격이 시작되면 잔상 두 개를 그대로 공격 연출에 넘긴다.
        // 판정은 BossTurn이 맡고 여기서는 남은 연계만 보여 준다.
        float dropping, reserve, brokenShield;
        Vector3 partedAt, plantedAt;
        Quaternion partedFacing, plantedFacing;
        bool planting, sheathed;
        float shadeLength;

        internal bool Secondary => Order.Move switch
        {
            BossMove.Draw => !Order.Opened,
            BossMove.Overlap => !Order.Cut,
            BossMove.Muster => bearer && bearer.CurrentMp >= 2,
            BossMove.Brand => !Order.LastHit,
            _ => false
        };

        void ClearBonds()
        {
            reserve = dropping = brokenShield = 0;
            planting = sheathed = false;
            if (shadowBlade) shadowBlade.enabled = false;
            if (fallingSword) fallingSword.enabled = false;
            if (jet) jet.enabled = false;
        }

        void HoldBonds(bool quiet, float level, Vector3 hilt, Vector3 tip, float flourish)
        {
            if (!shadowBlade || !fallingSword || !spectator || ticket != null) return;
            if (braced || swapping || Changing || closeUp.HasValue || level <= .001f || !Order.Bond)
            {
                shadowBlade.enabled = fallingSword.enabled = false;
                if (jet) jet.enabled = false;
                return;
            }

            float dt = quiet ? 1 : Time.deltaTime;
            reserve = MoveTowards(reserve, Secondary ? 1 : 0, dt * 5.97f);
            if (Order.Move == BossMove.Muster)
            {
                var right = spectator.right;
                var from = chest.position + right * 1.316f + Vector3.up * (.734f + .154f * flourish);
                var axis = (Vector3.down - right * .26f).normalized;
                var spin = Quaternion.AngleAxis(-24 + flourish * 16, axis);
                var orientation = spin * Quaternion.FromToRotation(Vector3.up, axis);
                float lift = 1 - reserve;
                SetShade(fallingSword, from + Vector3.up * (lift * .496f), orientation,
                    .819f + .17f * reserve, reserve * level);
            }
            else if (Order.Move == BossMove.Overlap)
            {
                if (sheathed) return;
                if (!Order.Cut)
                {
                    Vector3 origin = hilt + spectator.up * .247f - spectator.forward * .134f;
                    Vector3 span = tip + spectator.up * .534f - spectator.forward * .214f - origin;
                    if (span.sqrMagnitude < .001f) return;
                    var spin = Quaternion.AngleAxis(56 + 4 * flourish, span.normalized);
                    var orientation = spin * Quaternion.FromToRotation(Vector3.up, span.normalized);
                    shadeLength = span.magnitude * .933f;
                    SetShade(shadowBlade, origin, orientation, shadeLength / 1.25f, reserve * level);
                    return;
                }

                if (quiet || !shadowBlade.enabled)
                {
                    shadowBlade.enabled = false;
                    if (jet) jet.enabled = false;
                    sheathed = true;
                    return;
                }
                if (!planting)
                {
                    planting = true;
                    partedAt = shadowBlade.transform.position;
                    partedFacing = shadowBlade.transform.rotation;
                    var point = transform.position - spectator.right * 1.584f - spectator.forward * .641f;
                    point.y = stage.GroundAt(point) - .117f;
                    var axis = (Vector3.down - spectator.right * .293f).normalized;
                    plantedAt = point - axis * shadeLength;
                    plantedFacing = Quaternion.AngleAxis(37, axis) * Quaternion.FromToRotation(Vector3.up, axis);
                }
                dropping += dt;
                float turn = Fade(0, .307f, dropping);
                float fall = Clamp01(dropping / .398f);
                var pos = Vector3.Lerp(partedAt, plantedAt, fall * fall) + Vector3.up * (.386f * Sin(PI * fall));
                float dissolve = 1 - Fade(.401f, .667f, dropping);
                SetShade(shadowBlade, pos, Quaternion.Slerp(partedFacing, plantedFacing, turn),
                    shadeLength / 1.25f, dissolve * level);
                sheathed = dissolve <= .001f;
            }
        }

        void SetShade(Renderer blade, Vector3 grip, Quaternion orientation, float scale, float power)
        {
            bool lit = power > .003f;
            if (blade.enabled != lit) blade.enabled = lit;
            if (!lit)
            {
                if (jet) jet.enabled = false;
                return;
            }
            bool thin = blade == shadowBlade;
            if (jet)
            {
                Vector3 reach = orientation * Vector3.up * ((thin ? 1.25f : 1.725f) * scale);
                float length = BernInk.Axis(jet, grip + reach * .091f, grip + reach, thin ? .173f : .211f);
                BernInk.Write(jet, ink, pulseAge, power * (thin ? .589f : .297f), 0, thin ? 0 : 2, length, 1);
            }
            blade.transform.SetPositionAndRotation(grip, orientation);
            float breadth = thin ? 1.23f : 1;
            blade.transform.localScale = new Vector3(breadth, 1, breadth) * (scale / blade.transform.parent.lossyScale.y);
            ink.Clear();
            ink.SetFloat(Manifest, power);
            ink.SetFloat(Heat, .22f + .327f * (1 - power));
            blade.SetPropertyBlock(ink);
        }
    }
}
