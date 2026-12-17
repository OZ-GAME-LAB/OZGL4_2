using UnityEngine;
using UnityEngine.UI;
using TMPro;
using OZGL4.BattleCore;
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
        readonly BattleSymbols art;
        readonly Material panel;
        readonly TMP_Text[] text;
        readonly Image frame;
        readonly Sprite normal, focused;
        readonly int order;
        static readonly int IconId=Shader.PropertyToID("_Icon"), TileId=Shader.PropertyToID("_Tile"),
            HealthId=Shader.PropertyToID("_Health"), LossId=Shader.PropertyToID("_Loss");
        int maxHealth=1;
        public string Name=>text[3].text;

        public BattlePlate(UiWidget[] labels, BattleSymbols symbols, int index)
        {
            var widget=labels[index];
            focused=labels[0].EnemyLayout.sprite;
            normal=labels[1].EnemyLayout.sprite;
            art=symbols;
            frame=widget.graphic;
            text=widget.texts;
            order=index+1;
            panel=new Material(art.plate){name="Monster plate "+order};
            frame.type=Image.Type.Simple;
            frame.color=Color.white;
            frame.material=panel;
            HudLayout.Line(text[1],22,19,28,16.8f,TextAlignmentOptions.Midline);
            HudLayout.Line(text[3],18,57,98,17.4f,min:14);
            HudLayout.Line(text[4],119,57,74,16.8f,TextAlignmentOptions.MidlineRight,13);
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

        public void Predict(int loss)=>panel.SetFloat(LossId,(float)loss/maxHealth);

        public void Update(EnemyState enemy, EncounterEnemySide source, BattlePhase phase, string amount)
        {
            maxHealth=Mathf.Max(1,enemy.MaxHp);
            panel.SetFloat(HealthId,(float)enemy.Hp/maxHealth);
            if(phase==BattlePhase.EnemyTurn && source!=null && source.Acted(enemy.Slot)){
                Intent(art.inspect,"행동 완료");
                return;
            }
            var step=source?.PreviewStep(enemy.Slot);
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
            if(frame && frame.material==panel)frame.material=null;
            Object.Destroy(panel);
        }
    }
}
