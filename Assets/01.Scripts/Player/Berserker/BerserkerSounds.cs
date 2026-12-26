using GameLab.UI;
using UnityEngine;

// 장비 카드와 무관한 소리만 대검에 둔다. 적의 재질, 신음, 그로기와 처치는 공통 타격 경로에서 처리한다.
[System.Serializable]
internal sealed class BerserkerSounds
{
    [SerializeField] AudioClip drawSteel, buckle, vault, weight;
    [SerializeField] AudioClip hew, drop, surge, arc, rend, rubble;
    [SerializeField] AudioClip cleave1, cleave2, anvil1, anvil2, sever1, sever2, fault;
    int cut, slam, wave, rubbleIndex;
    float began, interval;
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

    internal void Reset() => rubbleIndex = 0;

    internal void Rupture(UiRoot ui, float travel)
    {
        began = Time.time;
        interval = travel / 3;
        rubbleIndex = 1;
        if (ui) ui.PlayAccent(rubble, .72f);
    }

    internal void Tick(UiRoot ui, int id, float from, float to)
    {
        if (!ui || ui.IsBlocked || ui.HasModal)
        {
            Reset();
            return;
        }
        bool Pass(float t) => from < t && to >= t;
        if (id == Draw && Pass(.278f)) ui.PlayAccent(drawSteel, .62f);
        else if (id == Stow && Pass(.205f)) ui.PlayAccent(buckle, .64f);
        else if (id == Advance && Pass(.073f)) ui.PlayAccent(vault, .34f);
        else if (id == Retreat && Pass(.694f)) ui.PlayAccent(weight, .335f);
        else if (id == Cut && Pass(.222f)) ui.PlayAccent(hew, .91f);
        else if (id == BerserkerActor.HeavyState)
        {
            if (Pass(.112f)) ui.PlayAccent(surge, .47f);
            if (Pass(.328f)) ui.PlayAccent(drop, 1.04f);
        }
        else if (id == Spin && Pass(.29f)) ui.PlayAccent(arc, .93f);
        else if (id == Lift && Pass(.118f)) ui.PlayAccent(rend, .85f);

        // 지면이 갈라진 네 자리 중 마지막 타격음은 실제 명중할 때만 낸다.
        if (rubbleIndex == 0) return;
        float phase = (Time.time - began) / interval;
        if (phase >= 3 || id != Lift) { Reset(); return; }
        if (phase < rubbleIndex) return;
        ui.PlayAccent(rubble, phase < 2 ? .61f : .52f);
        rubbleIndex = Mathf.FloorToInt(phase) + 1;
    }
}
