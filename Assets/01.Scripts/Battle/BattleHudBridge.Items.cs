using System;
using System.Collections.Generic;
using GameLab.UI;
using OZGL4.BattleCore;
using OZGL4.Monsters;
using UnityEngine;

// 12/19 전찬우 추가 · 아이템별 접촉 시점에 피격 표시 · AI 확인 시 사용자에게 변경 안내
public sealed partial class BattleHudBridge
{
    // 판정은 TryUse에서 완료. 각 발동 직후 해당 단계의 표시만 묶어서 전달
    readonly Dictionary<int,int> pendingImpacts = new();
    readonly List<int> affected = new(3);
    BattleItemCue recording;
    int aim, echo, lastMp, refillTurn;
    readonly Dictionary<BagItem,int> charges = new();
    bool detonated;
    bool Recording => recording && bound?.Phase == BattlePhase.PlayerTurn;

    // 12/21 전찬우 · 사용 판정의 마나 부족량 전달 · AI 검토 시 사용자에게 공유
    // bool UseWithPresentation(BagItem item, int slot, out string feedback)
    bool UseWithPresentation(BagItem item, int slot, out string feedback, out int missingMana)
    {
        var match = bound;
        var cue = hud ? hud.itemCue : null;
        if (!cue || !cue.isActiveAndEnabled || !bag || bag.Folded)
            // 12/21 전찬우 · 마나 판정과 사유 분리 · AI 검토 시 사용자에게 공유
            // return match.Pack.TryUse(item,slot,out feedback);
            return match.Pack.TryUse(item,slot,out feedback,out missingMana);

        cue.FinishSequence();
        aim = slot;
        // 12/19 전찬우 · 처치 전 흡수 연출 시작점 보관 · AI 확인 시 사용자에게 변경 안내
        cue.BeforeStrike(itemLibrary,slot>=0 ? hud.ContactPoint(IndexOf(slot)) : null);
        echo = match.Pack.Echo;
        charges.Clear();
        foreach (var entry in match.Pack.Inventory.Items)
            if (entry.Record.id==11007) charges[entry] = match.Pack.Rage(entry);
        recording = cue;
        var actors = anchors;
        // 12/20 전찬우 · 그로기 모션과 게이지를 같은 타격에 표시 · AI 검토 시 사용자에게 공유
        var presentation = hitSource;
        try
        {
            if (presentation) presentation.QueueItemContact = cue.OnImpact;
            foreach (var anchor in actors)
                if (anchor.feet && anchor.feet.TryGetComponent<MonsterUnit>(out var unit))
                    unit.ItemHit = QueueReaction;
            // 12/21 전찬우 · 마나 판정과 사유 분리 · AI 검토 시 사용자에게 공유
            // return match.Pack.TryUse(item,slot,out feedback);
            return match.Pack.TryUse(item,slot,out feedback,out missingMana);
        }
        finally
        {
            if (presentation) presentation.QueueItemContact = null;
            foreach (var anchor in actors)
                if (anchor.feet && anchor.feet.TryGetComponent<MonsterUnit>(out var unit))
                    unit.ItemHit = null;
            recording = null;
            charges.Clear();
            affected.Clear();
            detonated = false;
            if (cue) cue.FlushUnclaimed();
        }
    }

    void QueueReaction(MonsterAppearance actor)
    {
        if (!Recording) { actor.React(false); return; }
        recording.OnImpact(() => {
            if (actor && actor.isActiveAndEnabled && actor.TryGetComponent<MonsterUnit>(out var unit) && !unit.IsDead)
                actor.React(false);
        });
    }

    void QueueDamage(int slot, int damage, int hp)
    {
        if (slot == aim && affected.Contains(slot)) detonated = true;
        if (!affected.Contains(slot)) affected.Add(slot);
        recording.OnImpact(() => {
            var target = bound?.GetEnemy(slot);
            if (target != null && !target.IsDead && hud && hud.isActiveAndEnabled)
            {
                hud.Guide?.ShowHealth(IndexOf(slot),hp);
                PresentDamage(slot,damage);
            }
        });
    }

    void PlayStep(BagItem item, IReadOnlyList<BagItem> links, ItemLinks.ProjectilePath path)
    {
        var cue = hud.itemCue;
        var key = item.Record.Effect;
        if (!Recording && recording) recording.FlushUnclaimed();
        if (!Recording || key is EffectKey.PulseCore or EffectKey.BladeWheel)
        {
            cue.PlayItem(item,links,path);
            return;
        }
        if (key == EffectKey.MassWeaken)
        {
            foreach (var enemy in bound.Enemies)
                if (!enemy.IsDead && !affected.Contains(enemy.Slot)) affected.Add(enemy.Slot);
        }
        else if (aim >= 0 && !affected.Contains(aim) &&
            BattlePack.NeedsTarget(item))
            affected.Insert(0,aim);

        if (affected.Count > 0)
        {
            // 12/19 전찬우 · 연쇄 공격의 타격별 그로기 표시 · AI 확인 시 사용자에게 변경 안내
            var targets = new (int slot,int stagger)[affected.Count];
            for (int i=0; i<affected.Count; i++)
            {
                int slot=affected[i];
                targets[i]=(slot,bound.Pack.Condition(slot).Stagger);
                pendingImpacts.TryGetValue(slot,out int count);
                pendingImpacts[slot] = count+1;
            }
            affected.Clear();
            cue.OnImpact(() => PresentStep(targets));
        }

        int spent = ItemLinks.Direct(item) ? Mathf.Max(0,echo-bound.Pack.Echo) : 0;
        echo = bound.Pack.Echo;
        charges.TryGetValue(item,out int rage);
        // 12/19 전찬우 · 연쇄 타격별 소모 마나 전달 · AI 확인 시 사용자에게 변경 안내
        // cue.PlayItem(item,links,path,spent,rage,key==EffectKey.Censer && detonated);
        cue.PlayItem(item,links,path,spent,rage,key==EffectKey.Censer && detonated,bound.Pack.StrikeMana);
        detonated = false;
    }

    void PresentStep((int slot,int stagger)[] targets)
    {
        foreach (var (slot,stagger) in targets)
        {
            if (!pendingImpacts.TryGetValue(slot,out int count)) continue;
            if (count==1) pendingImpacts.Remove(slot);
            else pendingImpacts[slot] = count-1;
            if (!hud || !hud.isActiveAndEnabled) continue;
            int index = IndexOf(slot);
            if (index<0) continue;
            hud.Guide?.ShowStagger(index,stagger);
            hud.ItemContact(index);
        }
        if (bound!=null && hud && hud.isActiveAndEnabled && bound.Phase==BattlePhase.PlayerTurn)
            Refresh();
    }

    void TrackRefill(int current)
    {
        // if (bound?.Pack != null && bound.Turn>1 && current-lastMp>3 && bound.Pack.ManaRefill>3)
        // 등불의 추가 회복으로 마나가 실제로 늘어난 턴에만 발동 연출을 예약한다
        if (bound?.Pack != null && bound.Pack.LanternCharging && current>lastMp)
            refillTurn = bound.Turn;
        lastMp = current;
    }

    void ShowRefill(int turn)
    {
        if (turn!=refillTurn || bound?.Pack==null || !hud || !hud.itemCue) return;
        refillTurn = 0;
        foreach (var item in bound.Pack.Inventory.Items)
            if (item.Record.Effect==EffectKey.Moonwell)
            {
                hud.itemCue.PlayItem(item,Array.Empty<BagItem>(),default);
                return;
            }
    }
}
