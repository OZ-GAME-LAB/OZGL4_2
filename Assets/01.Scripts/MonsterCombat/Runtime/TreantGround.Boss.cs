using UnityEngine;
using static UnityEngine.Mathf;

namespace OZGL4.Monsters
{
    internal sealed partial class TreantGround
    {
        // 발치의 잎이 양쪽 팔로 갈라져 감긴 뒤, 손목이 풀리는 순서대로 떨어진다.
        void LeafGuard(TreantGuardPose pose, Vector3 home, float frame)
        {
            DustBurst(home, (frame - 13) / 52, 86, .71f);
            for (int i = 0; i < 108; i++)
            {
                bool left = i % 2 == 0;
                float sign = left ? -1 : 1;
                int seed = 719 + i * 211;
                float delay = Random01(seed + 1) * 28 + (left ? 0 : 3);
                float t = (frame - 5 - delay) / (74 + 16 * Random01(seed + 2));
                if (t <= 0 || t >= 1)
                    continue;

                float gather = Ease(0, .42f, t), fall = Ease(.56f, 1, t);
                float weight = Ease(0, .13f, t) * Ease(1, .76f, t);
                float angle = Random01(seed) * PI * 2 + sign * (2.47f * gather + 2.24f * t + fall * 1.52f);
                var arm = (left ? pose.left : pose.right).position;
                var palm = (left ? pose.palmL : pose.palmR).position;
                var axis = (palm - arm).normalized;
                var across = Vector3.Cross(axis, forward).normalized;
                var around = Vector3.Cross(across, axis);
                float radius = .44f + Random01(seed + 3) * .29f;
                var sleeve = Vector3.Lerp(arm, palm, .12f + .88f * Random01(seed + 4))
                           + (across * Cos(angle) + around * Sin(angle)) * radius + forward * .23f;
                var start = home + Orient(angle) * (.96f + Random01(seed + 5) * 1.23f) + sideways * sign * .65f;
                start.y = floor + .10f + .38f * Sin(t * PI);
                var point = Vector3.Lerp(start, sleeve, gather);
                point += up * (.22f * Sin(t * PI) + .09f * Sin(angle * 2)) + Orient(angle) * fall * .96f;
                point.y = Max(floor + .06f, Lerp(point.y, floor + .11f, fall));
                float spin = angle + t * 4.31f;
                var u = right * Cos(spin) + above * Sin(spin);
                var v = Vector3.Cross(cam.transform.forward, u);
                float size = .082f + .102f * Random01(seed + 7);
                var tone = Color.Lerp(new Color(.39f, .16f, .036f), new Color(.94f, .69f, .27f), Random01(seed + 8));
                float rim = Ease(.25f, .47f, t) * Ease(.71f, .54f, t);
                dust.Card(point, u * size * (.17f + .49f * Abs(Cos(12 * t + angle))), v * size,
                    Color.Lerp(tone, new Color(.99f, .73f, .34f), .53f * rim), weight, 2);
            }
        }

        internal void DrawGuard(Camera lens, TreantGuardPose pose, Vector3 home, Vector3 front, float frame)
        {
            cam = lens;
            right = lens.transform.right;
            above = lens.transform.up;
            floor = home.y;
            forward = Vector3.ProjectOnPlane(front, up).normalized;
            sideways = Vector3.Cross(up, forward);
            power = 1;
            dust.Reset();
            crust.Reset();
            LeafGuard(pose, home, frame);
            dust.Commit();
            crust.Commit();
        }
    }
}
