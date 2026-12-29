using UnityEngine;
using UnityEngine.UI;
using TMPro;
using OZGL4.BattleCore;
using OZGL4.Monsters;
using Key = MonsterActionKey;

namespace GameLab.UI
{
    [System.Serializable]
    public sealed class BattleSymbols
    {
        public Shader plate;
        public Sprite sword, shield, staff, heal, coin, inspect, heart, gem;
    }

    // 명패 하나에 행동 아이콘, 선택 테두리, 체력과 예상 감소량을 한 번에 표시
    internal sealed class BattlePlate
    {
        readonly UiWidget widget;
        Details.BossPlateRows rows;
        bool compact;
        string HealthLabel => compact ? ShownHp.ToString() : $"{ShownHp} / {maxHealth}";

        void Compact(bool next)
        {
            if (compact == next) return;
            compact = next;
            if (next)
            {
                if (!rows && !frame.TryGetComponent(out rows)) rows=frame.gameObject.AddComponent<Details.BossPlateRows>();
                rows.Compact(widget);
            }
            else if (rows) rows.Restore(widget);
            text[4].color=next?new Color32(255,237,197,255):new Color32(231,214,191,255);
        }

        readonly BattleSymbols art;
        readonly Material panel;
        readonly TMP_Text[] text;
        readonly Image frame;
        readonly Sprite normal, focused;
        readonly int order;
        static readonly int IconId=Shader.PropertyToID("_Icon"), TileId=Shader.PropertyToID("_Tile"),
            HealthId=Shader.PropertyToID("_Health"), LossId=Shader.PropertyToID("_Loss"),
            PreviewId=Shader.PropertyToID("_Preview"), StaggerId=Shader.PropertyToID("_Stagger");
        static readonly int RecoilId=Shader.PropertyToID("_Recoil");
        Details.UiDetails.PulseClock pulse;
        Vector4 previousPulse;
        int stagger=-1;
        internal bool ShowingGroggy=>stagger>=MonsterCondition.Threshold;
        float initialStagger,staggerAt;
        Vector4 lastGauge;
        int maxHealth=1;
        readonly bool originalRichText;
        int predictedLoss;
        float revealStart;
        bool revealing;
        string predictedLabel;
        public string Name=>text[3].text;

        public BattlePlate(UiWidget[] labels, BattleSymbols symbols, int index, Shader finish)
        {
            widget=labels[index];
            focused=labels[0].EnemyLayout.sprite;
            normal=labels[1].EnemyLayout.sprite;
            art=symbols;
            frame=widget.graphic;
            text=widget.texts;
            order=index+1;
            panel=new Material(finish?finish:art.plate){name="Monster plate "+order};
            if(finish)panel.EnableKeyword("DETAIL_MONSTER");
            frame.type=Image.Type.Simple;
            frame.color=Color.white;
            frame.material=panel;
            HudLayout.Line(text[1],22,19,28,16.8f,TextAlignmentOptions.Midline);
            HudLayout.Line(text[3],18,57,98,17.4f,min:14);
            HudLayout.Line(text[4],119,57,74,16.8f,TextAlignmentOptions.MidlineRight,13);
            originalRichText=text[4].richText;
            text[4].richText=true;
            text[1].text=order.ToString();
            text[0].color=text[3].color=new Color32(255,240,211,255);
            text[4].color=new Color32(231,214,191,255);
            text[2].color=new Color32(255,203,127,255);
        }

        public void Select(bool active)
        {
            frame.sprite=active?focused:normal;
            text[1].color=active?new Color32(54,29,16,255):new Color32(250,222,176,255);
        }

        // 타격 시점에 확정된 수치만 채우고 예상 구간은 따로 표시
        internal void ShowStagger(int next)
        {
            if(next==stagger)return;
            initialStagger=stagger<0 || next<=0?next:lastGauge.x;
            stagger=next;
            staggerAt=Time.unscaledTime;
        }

        internal void DrawStagger(int forecast,bool reduced)
        {
            if(stagger<0)return;
            const int limit=MonsterCondition.Threshold;
            float amount=reduced?stagger:Mathf.SmoothStep(initialStagger,stagger,(Time.unscaledTime-staggerAt)/.18f);
            var value=new Vector4(amount,forecast>stagger?forecast:0,stagger>=limit?1:0,limit);
            if(lastGauge==value)return;
            lastGauge=value;
            panel.SetVector(StaggerId,value);
        }

        // 예고값을 제외한 실제 체력 변화를 타격 프레임에 맞춰 표시한다.
        internal void DrawChanges(bool reduced)
        {
            Vector4 next=pulse.Sample((float)ShownHp/maxHealth,lastGauge,reduced);
            if(previousPulse==next)return;
            previousPulse=next;
            panel.SetVector(RecoilId,next);
        }

        internal int ShownHp {get;private set;}
        internal void ShowHealth(int hp)
        {
            ShownHp=hp;
            panel.SetFloat(HealthId,(float)hp/maxHealth);
            Predict(0,false);
            text[4].text=HealthLabel;
        }

        // public void Predict(int loss)=>panel.SetFloat(LossId,(float)loss/maxHealth);
        public void Predict(int loss,bool reduced)
        {
            if(predictedLoss!=loss){
                predictedLoss=loss;
                panel.SetFloat(LossId,(float)loss/maxHealth);
                revealing=loss>0;
                if(loss==0){
                    text[4].text=HealthLabel;
                    predictedLabel=null;
                    return;
                }
                revealStart=Time.unscaledTime;
                var space=ShownHp>=100?"":" ";
                predictedLabel=$"<color=#F1E2CE>{ShownHp}</color><color=#E6B876><size=88%>{space}→{space}</size></color><color=#FFDD88><b>{ShownHp-loss}</b></color>";
            }
            if(loss==0)return;
            if(text[4].text!=predictedLabel)text[4].text=predictedLabel;
            if(!revealing)return;
            const float sweep=.42f;
            float elapsed=reduced?sweep:Time.unscaledTime-revealStart;
            float blend=Mathf.SmoothStep(0,1,elapsed/.125f);
            float trace=Mathf.Lerp(1.4f,-.4f,elapsed/sweep);
            panel.SetVector(PreviewId,new Vector4(blend,trace,0,0));
            revealing=elapsed<sweep;
        }

        public void Update(EnemyState enemy, EncounterEnemySide source, BattlePhase phase, string amount, BattleIntentView details)
        {
            maxHealth=Mathf.Max(1,enemy.MaxHp);
            bool changed=ShownHp!=enemy.Hp;
            ShownHp=enemy.Hp;
            if(changed)Predict(0,false);
            panel.SetFloat(HealthId,(float)enemy.Hp/maxHealth);
            if(details)details.Clear(order-1);
            Compact(source?.ItemTarget?.Boss?.Role(enemy.Slot)==BossAlly.Fireball);
            if(compact) {
                if(details)details.ShowOrb(order-1);
                text[4].text=predictedLoss>0 ? predictedLabel : HealthLabel;
                return;
            }
            text[0].color=new Color32(255,240,211,255);
            text[2].color=new Color32(255,203,127,255);
            var condition=source?.ItemTarget?.Condition(enemy.Slot);
            if(condition?.SkipAction==true){
                if(details)details.Show(order-1,enemy.Slot,null,source.ActiveEffects(enemy.Slot));
                Intent(art.inspect,details?"행동 불가":"기절");
                text[0].color=BattleIntentView.Stunned;
                return;
            }
            if(phase==BattlePhase.EnemyTurn && source!=null && source.Acted(enemy.Slot)){
                Intent(art.inspect,"행동 완료");
                return;
            }
            var step=source?.PreviewStep(enemy.Slot);
            if(details && phase==BattlePhase.PlayerTurn){
                var state=source.ActiveEffects(enemy.Slot);
                details.Show(order-1,enemy.Slot,step,state);
                if(state.interrupted){
                    Intent(art.inspect,"시전 차단");
                    text[0].color=BattleIntentView.Positive;
                    return;
                }
                if (BossTell.Read(source.ItemTarget, art, enemy.Slot, out var tell))
                {
                    Intent(tell.Icon, tell.Short, tell.Value);
                    return;
                }
                if(step!=null && step.Action.key==Key.Heal && step.Target>=0){
                    var target=details.Recipient(step.Target);
                    if(target!=null){
                        int gain=Mathf.Min(step.Action.value,target.MaxHp-target.Hp);
                        Intent(art.heal,$"{step.Target+1}번 회복",$"+{gain}");
                        text[0].color=text[2].color=BattleIntentView.Positive;
                        return;
                    }
                }
            }
            if(step==null){
                if(source==null && amount.Length>0)Intent(art.sword,"공격",amount);
                else Intent(art.inspect,phase is BattlePhase.Won or BattlePhase.Lost?"전투 종료":"행동 미공개");
                return;
            }
            var a=step.Action;
            if(step.Strike){
                Intent(art.sword,step.Actor.Released || a.key==Key.HeavyAttack?"강공격":"공격",amount);
                return;
            }
            // 표시명 대신 시트 키 기준. 공격으로 전환된 회복은 위에서 처리
            switch(a.key){
                case Key.Defend: Intent(art.shield,"방어",a.value+"%");break;
                case Key.Taunt: Intent(art.shield,"도발",a.turns+"턴");break;
                case Key.Heal: Intent(art.heal,"회복");break;
                case Key.ManaBurn: Intent(art.staff,"마나 감소",a.value.ToString());break;
                case Key.StealGold: Intent(art.coin,"골드 탈취");break;
                case Key.ChargeHeavyAttack: Intent(art.sword,"강공격 준비");break;
                case Key.DamageTakenUp: Intent(art.staff,"취약",a.value+"%");break;
                case Key.AllyDamageUp: Intent(art.staff,"아군 강화",a.value+"%");break;
                case Key.SelfBuff: Intent(art.sword,"공격 강화",a.value+"%");break;
                case Key.ReflectBuff: Intent(art.shield,"반사",a.value+"%");break;
                default: Intent(art.inspect,a.displayName);break;
            }
        }

        void Intent(Sprite icon,string title,string value="")
        {
            var uv=UnityEngine.Sprites.DataUtility.GetOuterUV(icon);
            panel.SetTexture(IconId,icon.texture);
            panel.SetVector(TileId,new Vector4(uv.x,uv.y,uv.z-uv.x,uv.w-uv.y));
            // float right=value.Length switch {0=>0,1=>22,2=>30,_=>42};
            // HudLayout.Line(text[0],95,18,89-right,18.5f,TextAlignmentOptions.Midline,14);
            // HudLayout.Line(text[2],182-right,18,Mathf.Max(1,right),20,TextAlignmentOptions.MidlineRight,14);
            // 긴 행동명과 퍼센트 사이에도 여백 유지
            const float start=87, end=185;
            float right=value.Length switch {0=>0,1=>20,2=>29,3 when title.Length>=5=>33,_=>42};
            float gap=right>0?5:0;
            HudLayout.Line(text[0],start,18,end-start-right-gap,18.5f,TextAlignmentOptions.Midline,13);
            HudLayout.Line(text[2],end-right,18,Mathf.Max(1,right),20,TextAlignmentOptions.MidlineRight,14);
            text[0].text=title;
            text[2].text=value;
        }

        public void Release()
        {
            if(frame)Compact(false);
            if(text[4]){
                Predict(0,false);
                text[4].richText=originalRichText;
            }
            if(frame && frame.material==panel)frame.material=null;
            Object.Destroy(panel);
        }
    }
}
