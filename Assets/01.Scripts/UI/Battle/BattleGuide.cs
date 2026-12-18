using OZGL4.BattleCore;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 가방 아래 카드와 명패가 하나의 대상과 예상 피해를 공유
    internal sealed class BattleGuide
    {
        static readonly Color32 Paper=new(255,240,210,255), Gold=new(240,196,123,255),
            Quiet=new(213,199,183,255), Loss=new(255,162,126,255), Gain=new(138,222,204,255);
        readonly BattleController battle;
        readonly EncounterEnemySide source;
        readonly PlayerStatus player;
        readonly BattlePlate[] plates;
        readonly BattleSymbols art;
        readonly TMP_Text[] t;
        readonly Image icon;
        readonly BagGrid grid;
        readonly BattleHud status;
        int selected=-1;
        BagEntry inspected;
        float resultUntil;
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
            battle=current;
            source=preview;
            player=actor;
            art=hud.symbols;
            plates=new BattlePlate[hud.VisibleCount];
            for(int i=0;i<plates.Length;i++)plates[i]=new BattlePlate(labels,art,i);
            var card=hud.panel.Find("hud_readout_0");
            t=card.texts;
            icon=hud.forecastIcon;
            grid=hud.panel.bag?hud.panel.bag.grid:null;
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
        }

        public void Enemy(int index,EnemyState enemy,string amount)
        {
            if(!enemy.IsDead)plates[index].Update(enemy,source,battle.Phase,amount);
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
            hidden=unknown;
            Refresh();
        }

        public void Inspect(BagEntry entry)
        {
            if(entry!=null && entry.source!=inspected?.source)resultUntil=0;
            inspected=entry;
            Refresh();
        }

        public void Tick()
        {
            if(resultUntil==0 || Time.unscaledTime<resultUntil)return;
            resultUntil=0;
            Refresh();
        }

        string Target(int index)=>index<0?"대상 없음":$"{index+1}번  {plates[index].Name}";

        void Card(Sprite symbol,string title,int from,string after,Color32 tone,string subject,string value,
            string note,string extra,bool warn=false)
        {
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
                t[2].rectTransform.anchoredPosition=new Vector2(arrow,-33);
                t[1].rectTransform.anchoredPosition=new Vector2(arrow-47,-33);
            }
            t[4].text=subject;
            t[6].text=value;
            t[5].text=note;
            t[5].color=warn?Loss:Quiet;
            t[7].text=extra;
        }

        public void Refresh()
        {
            for(int i=0;i<plates.Length;i++)plates[i].Predict(0);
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
            if(inspected?.definition){
                Action(inspected);
                return;
            }
            int loss=hidden?0:battle.PendingDamage;
            var enemy=selected<0?null:battle.Enemies[selected];
            Card(art.shield,"턴 종료 후 체력",hp,hidden?"?":(hp-loss).ToString(),loss>0?Loss:Paper,
                hidden?"적 행동 미공개":$"받을 피해  {loss}",$"방어도  {block}",
                Target(selected),enemy==null?"":$"체력  {enemy.Hp} / {enemy.MaxHp}");
        }

        public int Value(EffectKey effect,int slot)=>effect switch {
            EffectKey.Block=>player.CurrentBlock,
            EffectKey.Heal=>player.CurrentHp,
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
                    plates[selected].Predict(hit);
                    string attackType=effect==EffectKey.Pierce?"관통 공격":"물리 공격";
                    Card(art.sword,item.title,enemy.Hp,(enemy.Hp-hit).ToString(),Loss,
                        Target(selected),$"예상 피해  {hit}",cost,hit>=enemy.Hp?"처치 가능":bonus.Length>0?bonus:attackType);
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
            if(data.category==ItemCategory.Consumable)inspected=null;
            int after=Value(data.Effect,slot);
            int index=-1;
            for(int i=0;i<plates.Length;i++){
                plates[i].Predict(0);
                if(battle.Enemies[i].Slot==slot)index=i;
            }
            var symbol=data.Effect switch{
                EffectKey.Block=>art.shield,EffectKey.Heal=>sprite?sprite:art.heart,EffectKey.Mana=>sprite?sprite:art.staff,
                EffectKey.PhysicalDamage or EffectKey.Pierce=>art.sword,_=>null
            };
            if(!symbol){Refresh();return;}
            string label=data.Effect switch{
                EffectKey.Block=>"방어도",EffectKey.Heal=>"체력 회복",EffectKey.Mana=>"마나 회복",_=>Target(index)
            };
            Card(symbol,data.displayName,before,after.ToString(),index>=0?Loss:Gain,label,
                index>=0?$"피해  {before-after}":$"+{after-before}",
                $"남은 마나  {player.CurrentMp} / {player.MaxMp}",index>=0 && after==0?"처치":"사용 완료");
            resultUntil=Time.unscaledTime+1.05f;
        }

        public void Release()
        {
            foreach(var plate in plates)plate.Release();
        }
    }
}
