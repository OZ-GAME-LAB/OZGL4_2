using OZGL4.BattleCore;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 전투 HUD와 아이템 설명의 대상·예상 피해 공유
    internal sealed partial class BattleGuide
    {
        static readonly Color32 Paper=new(255,240,210,255), Gold=new(240,196,123,255),
            Quiet=new(213,199,183,255), Loss=new(255,162,126,255), Gain=new(138,222,204,255);
        readonly BattleController battle;
        readonly EncounterEnemySide source;
        readonly PlayerStatus player;
        readonly BattlePlate[] plates;
        readonly BattleSymbols art;
        readonly TMP_Text[] fixedText;
        readonly Image fixedIcon;
        TMP_Text[] t=>fixedText;
        Image icon=>fixedIcon;
        readonly BagGrid grid;
        readonly BattleHud status;
        readonly BattleIntentView details;
        int selected=-1;
        BagEntry inspected;
        BattlePack.Outcome projected;
        int demoDamage;
        float previewAt;
        float resultUntil;
        bool wasPresenting;
        bool hidden;
        bool showingResult;
        int received;

        public void EnemyResult(bool showing,int damage)
        {
            showingResult=showing;
            received=damage;
            resultUntil=0;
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
            art=hud.symbols;
            plates=new BattlePlate[hud.VisibleCount];
            for(int i=0;i<plates.Length;i++)plates[i]=new BattlePlate(labels,art,i);
            var card=hud.panel.Find("hud_readout_0");
            fixedText=card.texts;
            fixedIcon=hud.forecastIcon;
            root=hud.GetComponentInParent<UiRoot>();
            slot=hud.panel.bagSlot;
            homeRotation=slot?slot.localRotation:Quaternion.identity;
            canvas=hud.GetComponentInParent<Canvas>();
            slotHome=slot?slot.anchoredPosition:Vector2.zero;
            slotScale=slot?slot.localScale:Vector3.one;
            readout=card.anchor;
            readoutHome=card.anchor.anchoredPosition;
            hero=hud.panel.Find("hud_traveller_0");
            heroHome=hero.anchor.anchoredPosition;
            grid=hud.panel.bag?hud.panel.bag.grid:null;
            if(hud.itemCue){
                hud.bagStatus.Bind(current.Pack,grid,root);
                hud.itemCue.Indicators=hud.bagStatus;
            }
            card.anchor.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,130.8f);
            UiWidget.Place(card.graphic.rectTransform,new Rect(Vector2.zero,card.anchor.rect.size));
            ButtonSurface.Fit(card.graphic);
            icon.preserveAspect=true;
            icon.raycastTarget=false;
            UiWidget.Place(icon.rectTransform,new Rect(42,16,34,34));
            float edge=card.anchor.rect.width-46;
            for(int i=0;i<8;i++){
                t[i].gameObject.SetActive(true);
                t[i].raycastTarget=false;
                t[i].font=t[4].font;
                t[i].fontStyle=i is 0 or 1 or 3?FontStyles.Bold:FontStyles.Normal;
            }
            HudLayout.Line(t[0],82,33,177,20,min:15);
            HudLayout.Line(t[1],253,33,56,24,TextAlignmentOptions.MidlineRight,18);
            HudLayout.Line(t[2],316,33,24,20,TextAlignmentOptions.Midline);
            HudLayout.Line(t[3],edge-126,33,126,24,TextAlignmentOptions.MidlineRight);
            HudLayout.Line(t[4],46,66,208,18.5f,min:14);
            HudLayout.Line(t[5],46,97,208,17.5f,min:14);
            HudLayout.Line(t[6],262,66,edge-262,19,TextAlignmentOptions.MidlineRight,14);
            HudLayout.Line(t[7],262,97,edge-262,17.5f,TextAlignmentOptions.MidlineRight,14);
            t[0].color=t[1].color=t[6].color=Paper;
            t[2].color=t[5].color=Quiet;
            t[4].color=t[7].color=Gold;
            forecast=hud.itemTip;
            tip=forecast?forecast.rectTransform:null;
            ribbon=SetBattleRow(card);
        }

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
            if(!enemy.IsDead)plates[index].Update(enemy,source,battle.Phase,amount,details);
            else if(details)details.Clear(index);
        }

        public void Focus(int index)
        {
            if(selected!=index && selected>=0 && index>=0 && battle.Enemies[selected].Hp>0)resultUntil=0;
            selected=index;
            for(int i=0;i<plates.Length;i++)plates[i].Select(i==selected);
            Refresh();
        }

        public void Incoming(bool unknown)
        {
            hidden=details ? source.IntentHidden : unknown;
            Refresh();
        }

        bool overSeam;
        public void Inspect(BagEntry entry)
        {
            overSeam=entry==null && AtRelaySeam();
            if(overSeam)return;
            // 지나가는 칸에서는 명패가 번쩍이지 않도록 잠깐 대기
            if(entry!=inspected)previewAt=Time.unscaledTime+.064f;
            if(entry!=null && entry.source!=inspected?.source){resultUntil=0;quietUntil=0;}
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
            status.bagStatus.Tick(grid && grid.isActiveAndEnabled && !status.panel.bag.Folded,
                presenting,relayView && relayView.isActiveAndEnabled);
            if(resultUntil==0 || Time.unscaledTime<resultUntil)return;
            resultUntil=0;
            Refresh();
        }

        void PreviewHealth(bool inspecting,bool presenting)
        {
            bool ready=inspecting && Time.unscaledTime>=previewAt;
            bool reduced=root && root.reduceMotion;
            for(int i=0;i<plates.Length;i++){
                var enemy=battle.Enemies[i];
                var plate=plates[i];
                // 적 연출 중 다음 턴 예고는 보류하되, 회복한 적의 그로기 표시는 즉시 해제
                if(plate.ShowingGroggy && status.turnBanner && status.turnBanner.ShowingEnemy &&
                   battle.Pack?.Condition(enemy.Slot) is { Exposed:false } recovered){
                    plate.ShowStagger(recovered.Stagger);
                    if(details)details.Clear(i);
                }
                // 판정 직후부터 명중 신호까지 명패에 표시 중인 예측 유지
                var target=ready && !enemy.IsDead ? projected?.Targets[enemy.Slot] : null;
                bool valid=target!=null && target.Before==enemy.Hp;
                plate.DrawStagger(valid && target.Hp>0 ? target.Condition.Stagger : 0,reduced);
                if(presenting && !enemy.IsDead && plate.ShownHp>enemy.Hp)continue;
                int damage=valid?target.Damage:0;
                if(ready && !enemy.IsDead && projected==null && i==selected)damage=demoDamage;
                plate.Predict(damage,reduced);
            }
        }

        string Target(int index)=>index<0?"대상 없음":$"{index+1}번  {plates[index].Name}";

        void Card(Sprite symbol,string title,int from,string after,Color32 tone,string subject,string value,
            string note,string extra,bool warn=false)
        {
            if(drawingTip)
            {
                if(!forecast)return;
                if(!string.IsNullOrEmpty(subject))forecast.Row(subject,value);
                if(after!=null)forecast.End(note,Change(from,after,tone.Equals(Gain)));
                else forecast.End(note,extra,warn,true);
                return;
            }
            icon.sprite=symbol;
            t[0].text=title;
            t[1].text=after==null?"":from.ToString();
            t[2].text=after==null?"":"→";
            t[3].text=after??(warn?"마나 부족":"");
            t[3].fontSize=after==null?19:24;
            t[3].color=after==null && warn?Loss:tone;
            if(after!=null){
                var digits=t[3].rectTransform;
                float arrow=digits.anchoredPosition.x+digits.rect.width*.5f-t[3].preferredWidth-19;
                float line=t[3].rectTransform.anchoredPosition.y;
                t[2].rectTransform.anchoredPosition=new Vector2(arrow,line);
                t[1].rectTransform.anchoredPosition=new Vector2(arrow-47,line);
            }
            t[4].text=subject;
            if(details)t[7].color=Quiet;
            t[6].text=value;
            t[5].text=note;
            t[5].color=warn?Loss:Quiet;
            t[7].text=extra;
        }

        public void Refresh()
        {
            // 기존 단일 대상 초기화 대신 이번 검사 결과만 보관
            // for(int i=0;i<plates.Length;i++)plates[i].Predict(0);
            ResetLinks();
            projected=null;
            demoDamage=0;
            if(inspected?.definition && PlayerReady && (!status.itemCue || !status.itemCue.Presenting))DrawInspection();
            if(resultUntil>0)return;
            int hp=player.CurrentHp;
            int block=player.CurrentBlock;
            if(showingResult){
                // 연속 공격에서 아직 도착하지 않은 피해 제외
                hp=status.DisplayedHp;
                // Card(art.heart,"피격 후 체력",Mathf.Min(hp+received,player.MaxHp),hp.ToString(),
                Card(art.heart,received>0?"피격 후 체력":"내 체력",Mathf.Min(hp+received,player.MaxHp),hp.ToString(),
                    received>0?Loss:Paper,"적 행동 중",$"받은 피해  {received}",
                    Target(selected),$"체력  {hp} / {player.MaxHp}");
                return;
            }
            if(battle.Phase!=BattlePhase.PlayerTurn){
                Card(art.heart,"내 체력",hp,null,Paper,"방어도",block.ToString(),
                    battle.Finished?"전투 종료":"적 행동 중",$"체력 {hp} / {player.MaxHp}");
                return;
            }
            int loss=hidden?0:battle.PendingDamage;
            int prevented=hidden?0:Mathf.Min(block,source?.ItemTarget?.IncomingDamage??0);
            var enemy=selected<0?null:battle.Enemies[selected];
            Card(art.shield,"턴 종료 후 체력",hp,hidden?"?":(hp-loss).ToString(),loss>0?Loss:Paper,
                hidden?"적 행동 미공개":$"받을 피해  {loss}",hidden?"":$"막을 피해  {prevented}",
                Target(selected),enemy==null?"":$"체력  {plates[selected].ShownHp} / {enemy.MaxHp}");
        }

        public int Value(EffectKey effect,int slot)=>effect switch {
            EffectKey.Block or EffectKey.Crescent=>player.CurrentBlock,
            EffectKey.Heal or EffectKey.RemedyPouch=>player.CurrentHp,
            EffectKey.Mana=>player.CurrentMp,
            _=>battle.GetEnemy(slot)?.Hp??0
        };

        void Gem(BagEntry item,EffectKey effect)
        {
            string rule=effect switch{
                EffectKey.RowBlockBonus=>"같은 행의 방어구",
                EffectKey.ColumnAttackBonus=>"같은 열의 무기",
                _=>"인접한 무기"
            };
            int count=0;
            string first=null;
            if(grid)for(int i=0;i<grid.Items.Count;i++){
                var view=grid.Items[i];
                if(!view.isActiveAndEnabled || !InventoryActions.Affects(item.source,view.entry?.source))continue;
                first??=view.entry.title;
                count++;
            }
            string linked=count switch {0=>"연계 없음",1=>first,_=>$"{first} 외 {count-1}개"};
            Card(item.icon?item.icon:art.gem,item.title,0,null,Paper,rule,
                (effect==EffectKey.RowBlockBonus?"방어도 +":"공격력 +")+item.magnitude,
                linked,count==0?"보석":$"{count}개 연계 중");
        }

        void Action(BagEntry item)
        {
            var data=item.definition.Data;
            int amount=item.magnitude;
            int mp=player.CurrentMp;
            var effect=data.Effect;
            if(mp<item.cost){
                bool attack=effect is EffectKey.PhysicalDamage or EffectKey.Pierce;
                var target=attack && selected>=0?battle.Enemies[selected]:null;
                Card(attack?art.sword:item.icon,item.title,0,null,Loss,
                    target==null?item.detail:Target(selected),target==null?"":$"체력  {target.Hp} / {target.MaxHp}",
                    $"필요 마나  {item.cost}",$"남은 마나  {mp}",true);
                return;
            }
            string cost=item.cost==0?"마나 소모 없음":$"마나  {mp} → {mp-item.cost}";
            int linked=amount-data.value-item.rank;
            string bonus=linked>0?$"연계 +{linked}":item.rank>0?$"강화 +{item.rank}":"";
            switch(effect){
                case EffectKey.PhysicalDamage:
                case EffectKey.Pierce:
                    if(selected<0)return;
                    var enemy=battle.Enemies[selected];
                    int power=battle.Statuses.ModifyPlayerDamage(amount);
                    int hit=source?.PreviewHit(enemy.Slot,power)??Mathf.Min(enemy.Hp,power);
                    // plates[selected].Predict(hit);
                    demoDamage=hit;
                    string attackType=effect==EffectKey.Pierce?"관통 공격":"물리 공격";
                    Card(art.sword,item.title,enemy.Hp,(enemy.Hp-hit).ToString(),Loss,
                        Target(selected),$"예상 피해  {hit}",cost,hit>=enemy.Hp?"처치 가능":bonus.Length>0?bonus:attackType);
                    if(details && hit>0 && hit<enemy.Hp){
                        int reflected=(int)((long)hit*source.ActiveEffects(enemy.Slot).reflect/100);
                        if(reflected>0){
                            int blocked=Mathf.Min(reflected,player.CurrentBlock);
                            t[7].text=blocked==0?$"반사 피해  {reflected}":
                                blocked==reflected?$"반사 방어  {blocked}":$"반사 {reflected}  ·  방어 {blocked}";
                            t[7].color=blocked==reflected?Gain:Loss;
                        }
                    }
                    break;
                case EffectKey.Block:
                    int guard=player.CurrentBlock;
                    Card(art.shield,item.title,guard,(guard+amount).ToString(),Gain,
                        "방어도",$"+{amount}",cost,bonus);
                    break;
                case EffectKey.Heal:
                    int hp=player.CurrentHp;
                    int heal=Mathf.Min(player.MaxHp-hp,amount);
                    Card(item.icon?item.icon:art.heart,item.title,hp,(hp+heal).ToString(),Gain,"체력 회복",heal>0?$"+{heal}":"최대 체력",
                        cost,"소모품");
                    break;
                case EffectKey.Mana:
                    int next=Mathf.Min(player.MaxMp,mp-item.cost+amount);
                    Card(item.icon?item.icon:art.staff,item.title,mp,next.ToString(),Gain,"마나 회복",next>mp?$"+{next-mp}":"최대 마나",
                        cost,"소모품");
                    break;
                default:
                    if(data.category==ItemCategory.Gem){
                        Gem(item,effect);
                        return;
                    }
                    bool known=BattleStatus.TryCreate(effect,amount,data.duration,out var status);
                    bool available=known && battle.Statuses.CanApply(status,out _);
                    Card(art.staff,item.title,0,null,Paper,known && status.Target==StatusTarget.Enemy?Target(selected):"나",
                        item.detail,available?cost:"아직 사용할 수 없음","");
                    break;
            }
        }

        public void Used(BagItem item,int slot,int before)
        {
            var data=item.Record;
            var sprite=inspected?.source==item?inspected.icon:item.Data.Icon;
            quietUntil=Time.unscaledTime+(data.Effect is EffectKey.PulseCore or EffectKey.BladeWheel?1.25f:.56f);
            if(data.category==ItemCategory.Consumable)inspected=null;
            int after=Value(data.Effect,slot);
            int index=-1;
            for(int i=0;i<plates.Length;i++){
                // plates[i].Predict(0);  명중 시 ShowHealth에서 해제
                if(battle.Enemies[i].Slot==slot)index=i;
            }
            if(data.Effect is EffectKey.Block or EffectKey.Crescent or EffectKey.Heal or EffectKey.RemedyPouch or EffectKey.Mana)index=-1;
            var symbol=data.Effect switch{
                EffectKey.Block or EffectKey.Crescent=>art.shield,EffectKey.Heal or EffectKey.RemedyPouch=>sprite?sprite:art.heart,EffectKey.Mana=>sprite?sprite:art.staff,
                EffectKey.PhysicalDamage or EffectKey.Pierce=>art.sword,_=>ItemLinks.Direct(item)?sprite:null
            };
            if(!symbol){Refresh();return;}
            string label=data.Effect switch{
                EffectKey.Block or EffectKey.Crescent=>"방어도",EffectKey.Heal or EffectKey.RemedyPouch=>"체력 회복",EffectKey.Mana=>"마나 회복",_=>Target(index)
            };
            Card(symbol,data.displayName,before,after.ToString(),index>=0?Loss:Gain,label,
                index>=0?$"피해  {before-after}":$"+{after-before}",
                $"남은 마나  {player.CurrentMp} / {player.MaxMp}",index>=0 && after==0?"처치":"사용 완료");
            resultUntil=Time.unscaledTime+1.05f;
        }

        public void Release()
        {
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
