using UnityEngine;

namespace OZGL4.Monsters
{
    // 전투의 피격 시간은 그대로 두고 각 클립에서 읽는 자세만 바꾼다.
    // 각 키는 명중 후 경과 시간(초), 원본 시각(초), 해당 지점의 순간 배속이다.
    internal static class MonsterHitTiming
    {
        static Keyframe Key(float time, float source, float slope) => new(time, source, slope, slope);

        // 어인은 머리가 먼저 젖혀지고 골반이 뒤따른 뒤 중심을 되찾는다.
        static readonly AnimationCurve Fishman = new(
            Key(0, 0, 3.3f), Key(.08f, .245f, 2.6f), Key(.19f, .47f, 1.1f),
            Key(.32f, .58f, .9f), Key(.60f, .92f, 1.26f), Key(.98f, 1.32f, .88f),
            Key(1.14f, 1.485f, .85f), Key(1.65f, 1.81f, .57f), Key(2, 2, .58f));

        // 기사는 초반 준비 자세를 짧게 지나고 무게가 실린 채 잠시 버틴다.
        static readonly AnimationCurve Knight = new(
            Key(0, 0, 3.65f), Key(.10f, .335f, 2.6f), Key(.22f, .54f, 1.05f),
            Key(.38f, .67f, .88f), Key(.83f, 1.19f, .94f), Key(1.17f, 1.47f, .83f),
            Key(1.66f, 1.86f, .71f), Key(2.2f, 2.2f, .65f));

        // 두 용이 공유하는 동작은 몸통의 반동 뒤에 목과 날개가 따라온다.
        static readonly AnimationCurve BlueDragon = new(
            Key(0, 0, 1.4f), Key(.075f, .11f, 1.5f), Key(.24f, .395f, 1.05f),
            Key(.40f, .505f, .73f), Key(25f / 30, 25f / 30, .85f));
        static readonly AnimationCurve BlackDragon = new(
            Key(0, 0, 1.2f), Key(.085f, .11f, 1.35f), Key(.29f, .395f, .97f),
            Key(.46f, .525f, .76f), Key(25f / 30, 25f / 30, .91f));

        // 나무 보스의 짧은 첫 움찔과 머리가 꺾이는 두 번째 반동을 구분한다.
        static readonly AnimationCurve Treant = new(
            Key(0, 0, 1.4f), Key(.05f, .067f, 1.25f),
            // 정지 직후 목이 꺾이는 원본 .10~.14초를 나눠 읽고 가지가 펼쳐질 때 속도를 되찾는다.
            Key(.077f, .097f, .86f), Key(.118f, .13f, .81f), Key(.15f, .164f, 1.28f),
            Key(.215f, .264f, 1.50f), Key(.31f, .371f, .94f),
            Key(.53f, .56f, .83f), Key(.86f, .90f, 1.02f),
            Key(40f / 30, 40f / 30, 1));

        internal static AnimationCurve For(MonsterAppearance view, KnightVeil knight, AnimationClip hit)
        {
            if (!view.TryGetComponent<MonsterUnit>(out var unit)) return null;
            var curve = unit.Type switch
            {
                MonsterType.MidBoss => Treant,
                MonsterType.FinalBoss => BlackDragon,
                _ when knight => Knight,
                _ when view.TryGetComponent<MonsterSpeedProfile>(out var profile) && profile.dragonVfx => BlueDragon,
                // 같은 GotHit04-Front1을 쓰는 테스트 전투에서도 보스의 하체 보정을 함께 쓴다.
                _ when view.TryGetComponent<TreantGrowth>(out _) => Treant,
                _ => Fishman
            };
            // 다른 길이의 동작을 도입한 경우에는 원본 타이밍을 사용한다.
            return Mathf.Abs(curve[curve.length - 1].time - hit.length) < .001f ? curve : null;
        }
    }
}
