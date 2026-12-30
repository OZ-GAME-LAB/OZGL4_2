using System;

namespace GameLab.UI
{
    // 동작을 재생하는 곳에서만 사용한다. 턴 진행, 판정, 효과음과 화면 UI는 각자의 시간을 쓴다.
    internal static class BattlePace
    {
        // untilContact와 dt는 같은 원본 시계의 초 단위다.
        internal static float Around(float speed, float untilContact, float dt) =>
            untilContact >= 0 ? Before(speed, untilContact, dt) : After(speed, -untilContact);

        // 발사부터 명중까지와 명중 직전 50ms, 직후 150ms 동안 추가 배속을 풀어 둔다.
        internal const float Lead = .05f, Tail = .15f;
        const float Blend = .08333333f;
        internal static float Before(float speed, float untilRelease, float dt)
        {
            if (speed <= 1f || untilRelease <= Lead || dt <= 0f) return 1f;
            float room = untilRelease - Lead;
            // 낮은 프레임에서도 추가 이동량으로 보호 구간을 뛰어넘지 않는다.
            return Math.Max(1f, Math.Min(BlendRate(speed, room), room / dt));
        }

        internal static float After(float speed, float sinceHit) =>
            sinceHit <= Tail ? 1f : BlendRate(speed, sinceHit - Tail);

        internal static float StoryBossRecovery(float sinceHit) => After(1.25f, sinceHit);

        static float BlendRate(float speed, float seconds)
        {
            float t = Math.Min(1f, seconds / Blend);
            return 1f + (speed - 1f) * t * t * (3f - 2f * t);
        }
    }
}
