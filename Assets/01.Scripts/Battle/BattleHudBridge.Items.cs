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
    BattleImpact impacts;
    readonly List<int> struckSlots = new(3);
    // 12/26 전찬우 · 연쇄 공격 중 그로기 진입 연출 중복 방지. AI 검토 시 사용자에게 공유.
    // 한 번의 사용에 연쇄 타격이 여럿 있어도 그로기를 일으킨 단계만 표시한다.
    readonly HashSet<int> exposedSlots = new();
    int aim, echo, lastMp, refillTurn, shieldBefore;
    readonly Dictionary<BagItem,int> charges = new();
    bool detonated;
    bool Recording => recording && bound?.Phase == BattlePhase.PlayerTurn;

    // 모든 예측 결과에서 대신 막을 때만 목표 앞에 있던 뿌리를 먼저 올린다. 실제 차감은 명중 때 처리한다.
    void PrimeInterception(BattleController match, BagItem item, int slot)
    {
        // 창기사는 휘두르기 시작할 때 자리를 잡고, 엄호 소모와 피해는 명중할 때 확정한다.
        if (slot >= 0 && playerPresenter && battleDemo && match.Knights?.Playback is { } guard && ItemLinks.Direct(item))
        {
            guard.Anticipate(slot, playerPresenter);
            return;
        }
        if (!playerPresenter || !battleDemo || slot < 0 || !ItemLinks.Direct(item) ||
            match.Encounter?.Fish is not { } plan ||
            plan.Intercept(slot, item.Data.AttackStyle == AttackStyle.Melee) == FishmanPattern.Contact.Hit) return;
        var unit = battleDemo.Stage.GetUnit(slot);
        if (unit && unit.TryGetComponent<FishmanMotion>(out var fish)) fish.Anticipate(playerPresenter);
    }

    void PrimeTreeGuard(BattleController match, BagItem item, int slot)
    {
        if (slot < 0 || match.Encounter?.Trees is not { } trees || !battleDemo) return;
        BattlePack.UseForecast forecast = null;
        foreach (var enemy in match.Enemies)
        {
            int i = enemy.Slot;
            if (enemy.IsDead || !trees.Covers(i, slot)) continue;
            forecast ??= match.Pack.Forecast(item, slot);
            if (forecast.Outcomes.Count == 0) return;
            bool covers = true;
            foreach (var outcome in forecast.Outcomes)
            {
                if (outcome.Trees != null && outcome.Trees.Bark(i) < trees.Bark(i)) continue;
                covers = false;
                break;
            }
            if (!covers) continue;
            var protector = battleDemo.Stage.GetUnit(i);
            if (protector && protector.TryGetComponent<TreantGrowth>(out var tree))
                tree.ReachFor(battleDemo.Stage.GetUnit(slot), playerPresenter);
        }
    }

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
        aim = match.PhysicalTarget(slot);
        shieldBefore = match.Encounter?.Boss?.Shield ?? 0;
        // 12/19 전찬우 · 처치 전 흡수 연출 시작점 보관 · AI 확인 시 사용자에게 변경 안내
        cue.BeforeStrike(itemLibrary,aim>=0 ? hud.ContactPoint(IndexOf(aim)) : null);
        echo = match.Pack.Echo;
        charges.Clear();
        foreach (var entry in match.Pack.Inventory.Items)
            if (entry.Record.FamilyId==11007) charges[entry] = match.Pack.Rage(entry);
        exposedSlots.Clear();
        foreach (var enemy in match.Enemies)
            if (!enemy.IsDead && match.Pack.Condition(enemy.Slot) is { Exposed: true })
                exposedSlots.Add(enemy.Slot);
        recording = cue;
        var actors = anchors;
        // 12/20 전찬우 · 그로기 모션과 게이지를 같은 타격에 표시 · AI 검토 시 사용자에게 공유
        var presentation = hitSource;
        // 코어 연쇄는 발동한 무기마다 공격 동작을 따로 재생한다.
        var striker = playerPresenter;
        if (striker) striker.HoldAutoAttack = striker.RepeatsStrikes &&
            item.Record.Effect is EffectKey.PulseCore or EffectKey.BladeWheel;
        try
        {
            if (match.Knights != null) match.Knights.Contact = cue.OnImpact;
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
            if (striker) striker.HoldAutoAttack = false;
            if (match.Knights != null) match.Knights.Contact = null;
            if (presentation) presentation.QueueItemContact = null;
            foreach (var anchor in actors)
                if (anchor.feet && anchor.feet.TryGetComponent<MonsterUnit>(out var unit))
                    unit.ItemHit = null;
            recording = null;
            struckSlots.Clear();
            charges.Clear();
            affected.Clear();
            detonated = false;
            if (cue) cue.FlushUnclaimed();
        }
    }

    // 연쇄에서 차례가 된 무기로 slot 의 적을 공격하는 동작을 시작한다. 적에게 닿는 순간 onContact 를 부른다.
    bool StartStrike(BagItem item, int slot, Action onContact)
    {
        if (!isActiveAndEnabled || bound == null || !playerPresenter || !battleDemo || battleDemo.Stage == null) return false;
        var unit = battleDemo.Stage.GetUnit(slot);
        if (!unit) return false;
        // 선택 표시와 상관없이 이번 무기가 맞힌 적을 향한다.
        FacePlayerToward(unit.transform);
        if (!playerPresenter.TryPlayItemAttack(bound, slot, onContact, item.Data.AttackStyle, true)) return false;
        impacts?.PrepareAttack(item);
        PrimeInterception(bound, item, slot);
        return true;
    }

    // 연쇄 공격 동작이 남아 있는지 확인한다. 그동안 입력과 적의 행동, 승리 자세를 미룬다.
    bool StrikesPending() => hud && hud.itemCue && hud.itemCue.Striking;

    // 지금 쓰러진 적을 연쇄 차례가 올 때까지 세워 두어야 하는지 확인한다.
    bool StrikeWaits() => hud && hud.itemCue && hud.itemCue.NextStrikeWaits;

    void QueueReaction(MonsterAppearance actor)
    {
        if (!Recording) { actor.React(false); return; }
        recording.OnImpact(() => {
            if (actor && actor.isActiveAndEnabled && actor.TryGetComponent<MonsterUnit>(out var unit) && !unit.IsDead)
                actor.React(false);
            // 마지막 타격을 기다리며 서 있는 몸도 앞선 타격에 반응한다.
            else if (actor && actor.DefeatVisual is { } body && body && body.isActiveAndEnabled && !body.Dying)
                body.React(false);
        });
    }

    // 판정으로는 쓰러졌지만 쓰러뜨린 장비가 화면에서 아직 닿지 않은 적
    readonly HashSet<int> falling = new();

    // 쓰러뜨린 피해 숫자를 띄우고 명패를 내리는 일을 그 장비가 닿는 순간까지 미룬다.
    void QueueFall(int slot, int damage)
    {
        var match = bound;
        falling.Add(slot);
        recording.OnImpact(() => {
            if (bound != match || !falling.Contains(slot)) return;
            if (hud && hud.isActiveAndEnabled) PresentDamage(slot, damage);
            falling.Remove(slot);
            int index = IndexOf(slot);
            // 기사 영혼은 부활하거나 소멸할 때까지 같은 명패를 쓴다.
            if (index >= 0 && match.Knights?.IsSoul(slot) != true)
            {
                anchors[index].head = null;
                anchors[index].isTargetable = false;
            }
            Refresh();
        });
    }

    void QueueDamage(int slot, int damage, int hp)
    {
        // 대상이 바뀐 장비도 자기 대상을 기준으로 표시한다.
        aim = bound.Pack.StrikeSlot;
        if (slot == aim && affected.Contains(slot)) detonated = true;
        if (!affected.Contains(slot)) affected.Add(slot);
        recording.OnImpact(() => {
            var target = bound?.GetEnemy(slot);
            // if (target != null && !target.IsDead && hud && hud.isActiveAndEnabled)
            // 아직 쓰러지는 모습을 보여 주지 않은 적은 앞선 타격의 체력과 숫자를 그대로 표시한다.
            if (target != null && (!target.IsDead || falling.Contains(slot)) && hud && hud.isActiveAndEnabled)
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
        // 이번 장비까지 전류가 흘러온 길을 연출에 알린다.
        cue.ArriveBy(bound?.Pack?.StrikeLeg ?? -1);
        // 이번 장비가 노린 적을 연출에 알린다.
        cue.StrikeAt(bound?.Pack?.StrikeSlot ?? -1);
        // 영약은 더 센 강화만 유지하므로 중첩을 뜻하는 덧셈 표시는 쓰지 않는다.
        if (key == EffectKey.Boost)
        {
            if (Recording) cue.OnImpact(ShowBoost);
            else ShowBoost();
        }
        // A fully absorbed hit consumes shield without sending EnemyDamaged.
        // Sample every link, including utility steps, before queuing the visual contact.
        bool woodGuard = false;
        if (Recording && bound?.Encounter?.Trees != null)
        {
            var target = aim >= 0 ? battleDemo.Stage.GetUnit(aim) : null;
            foreach (var enemy in bound.Enemies)
            {
                var unit = battleDemo.Stage.GetUnit(enemy.Slot);
                if (!unit || !unit.TryGetComponent<TreantGrowth>(out var tree)) continue;
                int absorbedByTree = tree.AfterItem(cue.OnImpact, struckSlots.Contains(enemy.Slot), target);
                if (absorbedByTree <= 0) continue;
                woodGuard = true;
                int slot = enemy.Slot;
                bool ally = unit != target;
                int barkLeft = bound.Encounter.Trees.Bark(slot);
                if (ally && !affected.Contains(slot)) affected.Add(slot);
                cue.OnImpact(() =>
                {
                    if (!hud || !hud.isActiveAndEnabled || bound?.Encounter?.Trees == null) return;
                    int i = IndexOf(slot);
                    if (i < 0) return;
                    hud.Guide?.ShowCover(i, barkLeft);
                    string text = (ally ? "호위 " : "보호막 흡수 ") + absorbedByTree;
                    hud.Impact(text, hud.DamageOrigin(i), new Color32(202, 226, 164, 255), Minimal);
                });
            }
            if (woodGuard && target && !struckSlots.Contains(aim)) struckSlots.Add(aim);
        }
        var boss = bound?.Encounter?.Boss;
        bool absorbed = Recording && boss != null && boss.Shield < shieldBefore && !struckSlots.Contains(0);
        if (Recording && boss != null && boss.Shield < shieldBefore)
        {
            int left = boss.Shield;
            if (!affected.Contains(0)) affected.Add(0);
            cue.OnImpact(() =>
            {
                if (hud && hud.isActiveAndEnabled && bound?.Encounter?.Boss == boss)
                    hud.Guide?.ShowCover(IndexOf(0),left);
            });
        }
        shieldBefore = boss?.Shield ?? 0;
        if (!Recording && recording) recording.FlushUnclaimed();
        if (!Recording || key is EffectKey.PulseCore or EffectKey.BladeWheel)
        {
            cue.PlayItem(item,links,path,beat:bound?.Pack?.StrikeBeat ?? default);
            // 남은 전류가 벽까지 흐르는 연출은 마지막 장비 뒤에 이어진다.
            if (key == EffectKey.PulseCore) cue.DrainAfter(bound.Pack);
            return;
        }
        // 이번 장비의 실제 대상으로 조준을 맞춘다.
        aim = bound.Pack.StrikeSlot;
        if (hud.ContactPoint(IndexOf(aim)) is Vector3 point) cue.AimAt(point);
        // 사망한 적도 마지막 접촉은 표시한다. 조준만 했거나 상태만 바꾼 적은 제외한다.
        if (bound.Pack.StrikeEvaded)
        {
            int defender = aim;
            bool shield = bound.Encounter?.Fish?.ShieldBearer(aim) == true;
            cue.OnImpact(() =>
            {
                if (!hud || !hud.isActiveAndEnabled || !cue || cue.Flushing) return;
                int index = IndexOf(defender);
                if (index >= 0) hud.Impact(shield ? "패링" : "회피", FishStatusOrigin(index), StanceTint(shield), Minimal, hold: .57f);
            });
        }
        if (absorbed) struckSlots.Add(0);
        if (struckSlots.Count > 0)
        {
            var targets = new BattleImpact.Target[struckSlots.Count];
            for (int i = 0; i < struckSlots.Count; i++)
            {
                int slot = struckSlots[i];
                var unit = battleDemo.Stage.GetUnit(slot);
                // bool stagger = bound.Pack.Condition(slot).Exposed && unit &&
                    // unit.TryGetComponent<MonsterAppearance>(out var model) && !model.IsGroggy;
                // targets[i] = new BattleImpact.Target(unit, slot == aim, bound.GetEnemy(slot).IsDead, stagger);
                bool killed = bound.GetEnemy(slot).IsDead;
                bool stagger = !killed && bound.Pack.Condition(slot).Exposed && exposedSlots.Add(slot);
                targets[i] = new BattleImpact.Target(unit, slot == aim, killed, stagger,
                    slot == aim && (woodGuard || slot == bound.Pack.GuardedStrikeSlot), absorbed && slot == 0);
            }
            struckSlots.Clear();
            cue.OnImpact(() => {
                if (!cue || !cue.isActiveAndEnabled || cue.Flushing || impacts == null) return;
                if (impacts.HasBurst) cue.MarkContact();
                impacts.Strike(item, targets);
                // 모험가가 검으로 직접 벤 순간에만 한 번 더한다. 방어와 회피에는 기존 소리만 낸다.
                int family = item.Record.FamilyId;
                if (impacts.Adventurer && family is 11001 or 11004 or 11026 or 11027 &&
                    uiRoot && !uiRoot.HasModal && !uiRoot.IsBlocked &&
                    Array.Exists(targets, hit => hit.unit && hit.direct && !hit.resisted))
                    uiRoot.PlayAccent(impacts.Sound("PlainEdge"), .58f * WeaponAudio.ImpactBlend(family));
            });
        }
        else if (item.Record.FamilyId == 11005 && playerPresenter &&
                 playerPresenter.TryGetComponent<PlayerAnimation>(out var pose) && pose.Clockwork)
        {
            // 달의 마도서는 즉시 피해 없이 화상만 건다. 방패·나무에 맞은 경우에는 위의 충돌음을 쓴다.
            cue.OnImpact(() => {
                if (cue && cue.isActiveAndEnabled && !cue.Flushing && pose && pose.Clockwork)
                    pose.Clockwork.GrimoireContact();
            });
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
            // 쳐내거나 피한 대상에는 가방의 기본 타격 불빛도 남기지 않는다. 같은 공격의 다른 표적은 그대로 보여 준다.
            int miss = bound.Pack.StrikeEvaded ? aim : -1;
            cue.OnImpact(() => PresentStep(targets, miss));
        }

        int spent = ItemLinks.Direct(item) ? Mathf.Max(0,echo-bound.Pack.Echo) : 0;
        echo = bound.Pack.Echo;
        charges.TryGetValue(item,out int rage);
        // 같은 무기가 연쇄 중에 다시 발동하면 그때 남아 있는 분노만 보여 준다.
        if (charges.ContainsKey(item)) charges[item] = bound.Pack.Rage(item);
        // 12/26 전찬우 · 연계 중 실제 분노를 쓴 무기에서만 효과 표시. AI 검토 시 사용자에게 공유.
        if (bound.Pack.IsBerserker) rage=bound.Pack.StrikeFury;
        // 12/19 전찬우 · 연쇄 타격별 소모 마나 전달 · AI 확인 시 사용자에게 변경 안내
        // cue.PlayItem(item,links,path,spent,rage,key==EffectKey.Censer && detonated);
        cue.PlayItem(item,links,path,spent,rage,key==EffectKey.Censer && detonated,bound.Pack.StrikeMana,bound.Pack.StrikeBeat);
        detonated = false;
    }

    void PresentStep((int slot,int stagger)[] targets, int miss)
    {
        foreach (var (slot,stagger) in targets)
        {
            if (!pendingImpacts.TryGetValue(slot,out int count)) continue;
            if (count==1) pendingImpacts.Remove(slot);
            else pendingImpacts[slot] = count-1;
            if (!hud || !hud.isActiveAndEnabled) continue;
            int index = IndexOf(slot);
            if (index<0 || slot == miss) continue;
            hud.Guide?.ShowStagger(index,stagger);
            hud.ItemContact(index);
        }
        if (bound!=null && hud && hud.isActiveAndEnabled && bound.Phase==BattlePhase.PlayerTurn)
            Refresh();
    }

    void ShowBoost()
    {
        if (hud && hud.isActiveAndEnabled)
            hud.Impact("공격 강화", PlayerValueOrigin(), new Color32(255, 213, 133, 255), Minimal);
    }

    void TrackRefill(int current)
    {
        // 아이템이 실제로 채운 양만 띄운다. 턴 시작 자동 충전과 마나 소모는 제외한다.
        if (Recording && current > lastMp)
        {
            int restored = current - lastMp;
            recording.OnImpact(() => {
                if (hud && hud.isActiveAndEnabled)
                    hud.ShowValue(BattleValue.Mana, restored, PlayerValueOrigin(), Minimal);
            });
        }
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
