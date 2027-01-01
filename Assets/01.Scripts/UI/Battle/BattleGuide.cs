using OZGL4.BattleCore;
using OZGL4.Monsters;
using UnityEngine;

namespace GameLab.UI
{
    // 전투 HUD와 아이템 설명의 대상·예상 피해 공유
    internal sealed partial class BattleGuide
    {
        readonly BattleController battle;
        readonly OZGL4.Monsters.Knights.KnightCombat knights;
        readonly EncounterEnemySide source;
        readonly PlayerStatus player;
        BattlePlate[] plates;
        readonly BattleMarkStrip marks;
        readonly bool boss;
        readonly BagGrid grid;
        readonly BattleHud status;
        readonly BattleIntentView details;
        int selected=-1;
        BagEntry inspected;
        BattlePack.Outcome projected;
        internal BattlePack.Outcome Aim { get; private set; }
        internal int AimSlot { get; private set; } = -1;
        BossTurn rootReminder;
        BagItem repeatCandidate;
        int demoDamage;
        float previewAt;
        bool wasPresenting;
        bool showingResult;

        public void EnemyResult(bool showing,int damage)
        {
            if(showing && !showingResult)
                foreach(var plate in plates) plate.Select(false);
            showingResult=showing;
            Refresh();
        }

        public BattleGuide(BattleHud hud,BattleController current,PlayerStatus actor,EncounterEnemySide preview,UiWidget[] labels)
        {
            status=hud;
            if(preview!=null && hud.TryGetComponent<BattleIntentView>(out var view) && view.enabled){
                details=view;
                details.Bind(hud,current,preview);
            }
            battle=current;
            source=preview;
            player=actor;
            marks = Resources.Load<BattleMarkStrip>("GameLab/BattleMarkStrip");
            boss = current.Setup.Grade is MonsterGrade.MidBoss or MonsterGrade.FinalBoss;
            plates=new BattlePlate[hud.VisibleCount];
            for(int i=0;i<plates.Length;i++)plates[i]=new BattlePlate(labels,hud.symbols,i,hud.PlateFinish,marks);
            root=hud.GetComponentInParent<UiRoot>();
            slot=hud.panel.bagSlot;
            homeRotation=slot?slot.localRotation:Quaternion.identity;
            slotHome=slot?slot.anchoredPosition:Vector2.zero;
            slotScale=slot?slot.localScale:Vector3.one;
            grid=hud.panel.bag?hud.panel.bag.grid:null;
            if(hud.itemCue){
                hud.bagStatus.Bind(current.Pack,grid,root);
                if (current.Pack?.IsBerserker==true)
                    hud.bagStatus.BindFury(hud.panel.Find("hud_traveller_0").anchor);
                hud.itemCue.Indicators=hud.bagStatus;
            }
            forecast=hud.itemTip;
            tip=forecast?forecast.rectTransform:null;
            knights=current.Knights;
            if(knights!=null)knights.HealthPresented+=ShowKnightHealth;
        }

        // 다음 행동을 미리 보여 주지 않고, 적 차례에 화상과 회복이 닿을 때 체력만 바꾼다.
        void ShowKnightHealth(int slot,int hp,int gain)
        {
            if(!status || !status.isActiveAndEnabled)return;
            for(int i=0;i<plates.Length && i<battle.Enemies.Count;i++)
            {
                if(battle.Enemies[i].Slot!=slot)continue;
                if(knights.Fight.State(slot).Rising && hp>0)
                {
                    plates[i].ShowReassembly(hp,knights,slot,details);
                    return;
                }
                if(plates[i].KnightSoul)return;
                plates[i].ShowHealth(hp);
                if(gain>0)status.ShowValue(BattleValue.Heal,gain,status.DamageOrigin(i),root && root.reduceMotion);
                return;
            }
        }

        internal void Extend(UiWidget[] labels)
        {
            int old = plates.Length;
            if (status.VisibleCount > old)
            {
                System.Array.Resize(ref plates, status.VisibleCount);
                for (int i = old; i < plates.Length; i++)
                    plates[i] = new BattlePlate(labels, status.symbols, i, status.PlateFinish,marks);
            }
            projected = null;
            if (selected >= plates.Length) selected = 0;
        }

        internal int DisplayedHealth(int index) =>
            (uint)index < (uint)plates.Length ? plates[index].ShownHp : 0;

        internal void ShowHealth(int index,int hp)
        {
            if(index>=0 && index<plates.Length)plates[index].ShowHealth(hp);
        }

        internal void ShowStagger(int index,int value)
        {
            if(index>=0 && index<plates.Length)plates[index].ShowStagger(value);
        }

        public void Enemy(int index,EnemyState enemy,string amount)
        {
            if(!enemy.IsDead && battle.Pack?.Condition(enemy.Slot) is {} condition)
                plates[index].ShowStagger(condition.Stagger);
            if (enemy.IsDead && battle.Knights?.IsSoul(enemy.Slot) != true)
            {
                if (details) details.Clear(index);
                return;
            }
            bool duplicate=false;
            for (int i=0;i<battle.Enemies.Count;i++)
            {
                var other=battle.Enemies[i];
                if (other.Slot!=enemy.Slot && other.MonsterId==enemy.MonsterId && !other.IsDead) { duplicate=true; break; }
            }
            bool locked = battle.Phase==BattlePhase.PlayerTurn && !battle.CanTarget(enemy.Slot);
            var plate=plates[index];
            plate.Update(enemy,source,battle.Phase,amount,details,locked,boss,duplicate);
            plate.Select(index==selected && !showingResult);
        }

        internal void ActionQueued(int slot, ChaTierView actors)
        {
            for (int i=0; i<plates.Length && i<battle.Enemies.Count; i++)
            {
                if (battle.Enemies[i].Slot!=slot) continue;
                plates[i].Queue(actors,source?.ItemTarget?.UnitAt(slot));
                if (details && source!=null) details.Queue(i,source.ActiveEffects(slot));
                break;
            }
        }

        public void Focus(int index)
        {
            selected=index;
            for(int i=0;i<plates.Length;i++)plates[i].Select(i==selected && !showingResult);
            Refresh();
        }

        bool overSeam;
        public void Inspect(BagEntry entry)
        {
            overSeam=entry==null && AtRelaySeam();
            if(overSeam)return;
            // 지나가는 칸에서는 명패가 번쩍이지 않도록 잠깐 대기
            if(entry!=inspected)previewAt=Time.unscaledTime+.064f;
            if(entry!=null && entry.source!=inspected?.source)quietUntil=0;
            if (entry != inspected)
            {
                var turn = source?.ItemTarget.Boss;
                repeatCandidate = turn is { Move: BossMove.Roots, Cut: false } &&
                    turn.FirstGear == entry?.source ? turn.FirstGear : null;
            }
            inspected=entry;
            Refresh();
        }

        public void Tick()
        {
            if(overSeam && !AtRelaySeam())Inspect(null);
            bool presenting=status.itemCue && status.itemCue.Presenting;
            if(wasPresenting && !presenting) Refresh();
            wasPresenting=presenting;
            PositionGuide(presenting);
            if(!presenting && PlayerReady && grid)
            {
                var mana=status.panel.bag.mana;
                if(!mana || !mana.PendingTurn && (!player || mana.Value==player.CurrentMp))
                    status.bagStatus.ReadMana(selected);
            }
            status.bagStatus.Tick(grid && grid.isActiveAndEnabled && !status.panel.bag.Folded,
                presenting,relayView && relayView.isActiveAndEnabled);
            status.bagStatus.UpdateFury(PlayerReady);
            for(int i=0;i<plates.Length;i++)
            {
                if (plates[i].FinishAction() && details) details.AfterAction(i);
                plates[i].DrawChanges(root && root.reduceMotion);
            }
            if (details) details.RefreshMarks();
        }

        void PreviewHealth(bool inspecting,bool presenting)
        {
            bool ready=inspecting && Time.unscaledTime>=previewAt;
            var turn = source?.ItemTarget.Boss;
            AimSlot = !presenting && PlayerReady && turn != null && selected >= 0 && selected < battle.Enemies.Count &&
                !battle.Enemies[selected].IsDead ? battle.Enemies[selected].Slot : -1;
            Aim = ready && turn != null && projected?.Turn?.Round == turn.Round ? projected : null;
            if (ready && repeatCandidate != null && repeatCandidate == inspected.source &&
                turn is { Move: BossMove.Roots, Cut: false } && turn != rootReminder &&
                turn.FirstGear == repeatCandidate && Time.unscaledTime >= previewAt + .38f)
            {
                rootReminder = turn;
                status.panel.bag.Say("다른 장비를 써 봐. 그래야 뿌리가 풀려.");
            }
            bool reduced=root && root.reduceMotion;
            for(int i=0;i<plates.Length;i++){
                var enemy=battle.Enemies[i];
                var plate=plates[i];
                // 적 연출 중 다음 턴 예고는 보류하되, 회복한 적의 그로기 표시는 즉시 해제
                if(plate.ShowingGroggy && status.turnBanner && status.turnBanner.ShowingEnemy &&
                   battle.Pack?.Condition(enemy.Slot) is { Exposed:false } recovered){
                    plate.ShowStagger(recovered.Stagger);
                    if(details)details.Recovered(i);
                }
                // 판정 직후부터 명중 신호까지 명패에 표시 중인 예측 유지
                var target=ready && !enemy.IsDead && enemy.Slot < projected?.Targets.Count ? projected.Targets[enemy.Slot] : null;
                bool valid=target!=null && target.Before==enemy.Hp;
                plate.DrawStagger(valid && target.Hp>0 ? target.Condition.Stagger : 0,reduced);
                if(presenting && !enemy.IsDead && plate.ShownHp>enemy.Hp)continue;
                int damage=valid?target.Damage:0;
                if(ready && !enemy.IsDead && projected==null && i==selected)damage=demoDamage;
                plate.Predict(damage,reduced);
            }
        }

        string Target(int index)=>(uint)index < (uint)plates.Length ? plates[index].Name : "대상 없음";

        public void Refresh()
        {
            status.bagStatus.ManaChanged();
            // 기존 단일 대상 초기화 대신 이번 검사 결과만 보관
            // for(int i=0;i<plates.Length;i++)plates[i].Predict(0);
            Aim = null;
            AimSlot = -1;
            ResetLinks();
            projected=null;
            demoDamage=0;
            if(inspected?.definition && PlayerReady && (!status.itemCue || !status.itemCue.Presenting))DrawInspection();
        }

        public void Used(BagItem item)
        {
            repeatCandidate = null;
            status.ReportItem(item);
            var data=item.Record;
            if (data.Effect == EffectKey.Boost && player)
            {
                if (player.TryGetComponent(out PlayerAnimation visual) && visual.Lucia) visual.Lucia.PlayBuff();
                else if (visual && visual.Clockwork) visual.Clockwork.Charge();
                else if (visual && visual.Assassin) visual.Assassin.Charge();
                else if (visual && visual.Berserker) visual.Berserker.Use("Buff");
                else player.GetComponentInChildren<SpellbladeActor>()?.PlayBuff();
            }
            else if (player && data.Effect is (EffectKey.Block or EffectKey.Crescent) &&
                     player.TryGetComponent(out PlayerAnimation shieldUser))
            {
                if (shieldUser.Lucia) shieldUser.Lucia.PlayShieldUse();
                else if (shieldUser.Spellblade) shieldUser.Spellblade.PlayShieldUse();
                else if (shieldUser.Clockwork) shieldUser.Clockwork.Fortify();
                else if (shieldUser.Assassin) shieldUser.Assassin.Guard(null);
                else if (shieldUser.Berserker) shieldUser.Berserker.Use("GuardReady");
            }
            quietUntil=Time.unscaledTime+(data.Effect is EffectKey.PulseCore or EffectKey.BladeWheel?1.25f:.56f);
            if(data.category==ItemCategory.Consumable)inspected=null;
            Refresh();
        }

        public void Release()
        {
            if(knights!=null)knights.HealthPresented-=ShowKnightHealth;
            if(status.itemCue)status.itemCue.Indicators=null;
            status.bagStatus.Release();
            ResetLinks();
            ReleaseShots();
            if(relayView)Object.Destroy(relayView.gameObject);
            if(linkView)Object.Destroy(linkView.gameObject);
            RestoreGuide();
            if(details)details.Unbind();
            foreach(var plate in plates)plate.Release();
        }
    }
}
