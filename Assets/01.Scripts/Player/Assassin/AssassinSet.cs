using UnityEngine;

// 6번 전용. 동작의 발 위치는 60fps 원본에서 가져오고 적과의 거리에 따라 돌진 길이만 조절한다.
public sealed class AssassinSet : ScriptableObject
{
    public GameObject model;
    public AnimationClip idle, enter, cut, throwStars, fire, focus, guard, stagger, parry, victory, fall;
    public float[] travel, fit, hurt, cast, collapse;
    public Material jade, starFinish;
    public Mesh star;
    public Texture2D smoke, wisp;
    public GameObject vanish, appear, slash, contact, throwTrail, burnTrail, burst, castHand, focusMark, block, deflect;
}
