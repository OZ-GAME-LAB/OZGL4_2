using GameLab.UI;
using UnityEngine;

// 장비 카드와 무관한 소리만 대검에 둔다. 적의 재질, 신음, 그로기와 처치는 공통 타격 경로에서 처리한다.
[System.Serializable]
internal sealed class BerserkerSounds
{
    [SerializeField] AudioClip drawSteel, buckle, vault, weight;
    [SerializeField] AudioClip hew, drop, surge, arc, rend, rubble;
    [SerializeField] AudioClip cleave1, cleave2, anvil1, anvil2, sever1, sever2, fault;
    int cut, slam, wave;
    bool rolling;
    float began, travelTime;
    static readonly int Draw = Animator.StringToHash("BattleStart");
    static readonly int Stow = Animator.StringToHash("Victory");
    static readonly int Advance = Animator.StringToHash("Advance");
    static readonly int Retreat = Animator.StringToHash("Retreat");
    static readonly int Spin = Animator.StringToHash("AttackRanged");
    static readonly int Lift = Animator.StringToHash("AttackMagic");
    static readonly int Cut = Animator.StringToHash("Attack");

    internal bool Ready => hew && drop && arc && rend && rubble && cleave1 && cleave2 &&
        anvil1 && anvil2 && sever1 && sever2 && fault;

    internal AudioClip Contact(bool ranged, bool magic, bool heavy)
    {
        if (magic) return fault;
        if (ranged) return (++wave & 1) != 0 ? sever1 : sever2;
        if (heavy) return (++slam & 1) != 0 ? anvil1 : anvil2;
        return (++cut & 1) != 0 ? cleave1 : cleave2;
    }

    internal void Reset() => rolling = false;

    internal void Rupture(UiRoot ui, float travel, PlayerCombo combo)
    {
        began = Time.time;
        travelTime = travel;
        // 첫 균열이 열리고 다음 갈래가 퍼진 뒤에만 자갈이 한 번 더 구른다.
        rolling = ui && travel > .16f * Time.timeScale;
        if (ui) ui.PlayAccent(combo ? combo.Voice("Rubble", rubble) : rubble, .68f);
    }

    internal void Tick(UiRoot ui, int id, float from, float to, PlayerCombo combo)
    {
        if (!ui || ui.IsBlocked || ui.HasModal)
        {
            Reset();
            return;
        }
        AudioClip Swing(string key, AudioClip fallback) => combo ? combo.Voice(key, fallback) : fallback;
        bool Pass(float t) => from < t && to >= t;
        if (id == Draw && Pass(.278f)) ui.PlayAccent(drawSteel, .62f);
        else if (id == Stow && Pass(.205f)) ui.PlayAccent(buckle, .64f);
        else if (id == Advance && Pass(.073f)) ui.PlayAccent(vault, .34f);
        else if (id == Retreat && Pass(.694f)) ui.PlayAccent(weight, .335f);
        else if (id == Cut && Pass(.222f)) ui.PlayAccent(Swing("Drop", hew), combo ? 1.04f : .91f);
        else if (id == BerserkerActor.HeavyState)
        {
            if (Pass(.112f)) ui.PlayAccent(Swing("Surge", surge), .47f);
            if (Pass(.328f)) ui.PlayAccent(Swing("Drop", drop), 1.04f);
        }
        else if (id == Spin && Pass(.29f)) ui.PlayAccent(Swing("Arc", arc), .93f);
        else if (id == Lift && Pass(.118f)) ui.PlayAccent(Swing("Rend", rend), .85f);

        if (!rolling) return;
        float age = Time.time - began;
        if (id != Lift || age >= travelTime - .058f * Time.timeScale) { Reset(); return; }
        if (age < .53f * travelTime) return;
        // 실제 도착음에 돌 깨지는 소리가 겹치지 않도록 거리가 짧으면 더 낮춘다.
        ui.PlayAccent(Swing("Rubble", rubble), Mathf.Lerp(.32f, .47f, Mathf.InverseLerp(.234f, .31f, travelTime)));
        Reset();
    }
}
