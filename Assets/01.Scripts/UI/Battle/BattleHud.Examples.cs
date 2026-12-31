using System;
using UnityEngine;
using OZGL4.Monsters;

namespace GameLab.UI
{
    // 관리 씬은 전투 판정기가 없다. 예시의 입력만 바꾸고 실제 전투와 동일한 명패를 쓴다.
    public sealed partial class BattleHud
    {
        BattlePlate[] examples;

        internal void ShowExamples(UiExample data)
        {
            if (Guide!=null || enemyLabels==null) return;
            var setup=Array.Find(data.layout,d=>d.key=="hud_turn-stamp_0");
            if (setup?.labels?.Length>=2)
            {
                var turnText=setup.labels[0].text.Replace("TURN","").Trim();
                if(int.TryParse(turnText,out int n))
                    ShowTurn(panel.Find(setup.key).texts,n,setup.labels[1].text);
            }
            ClearExamples();
            if (data.route=="battle/menu")return;
            var finish=Shader.Find("GameLab/UI/Details");
            var template=Resources.Load<BattleMarkStrip>("GameLab/BattleMarkStrip");
            if (!finish || !template)return;
            examples=new BattlePlate[enemyLabels.Length];
            bool boss=data.screen=="enemy" && Array.FindAll(data.layout,d=>d.role=="enemy").Length==1;
            for(int i=0;i<enemyLabels.Length;i++)
            {
                var item=enemyLabels[i];
                if (item==null || item.texts.Length<5 || !Array.Exists(data.layout,d=>d.key==item.key))continue;
                var sample=examples[i]=new BattlePlate(enemyLabels,symbols,i,finish,template);
                sample.Example(item.EnemyLayout,boss);
                sample.Select(i==target);
            }
            if (previewLoss)
            {
                if (data.mode=="aim" && previewLoss.gameObject.activeSelf && examples[0]!=null)
                    examples[0].Predict(Mathf.RoundToInt(examples[0].Maximum*(1-previewLoss.rectTransform.anchorMin.x)),true);
                previewLoss.gameObject.SetActive(false);
            }
        }

        internal void PreviewExample(int damage,bool aim)
        {
            if (examples==null || examples[0]==null)return;
            var p=examples[0];
            if(aim)p.Predict(damage,true);
            else p.ShowHealth(Mathf.Max(0,p.Maximum-damage));
            for(int j=5;j<enemyLabels[0].texts.Length;j++)enemyLabels[0].texts[j].gameObject.SetActive(false);
            if(previewLoss)previewLoss.gameObject.SetActive(false);
        }

        void ClearExamples()
        {
            if(examples==null)return;
            foreach(var p in examples)p?.Release();
            examples=null;
        }
    }

    internal sealed partial class BattlePlate
    {
        internal void Example(UiWidgetState data,bool boss)
        {
            string Label(string tag)=>Array.Find(data.labels,a=>a.tag==tag)?.text ?? "";
            string title=Label("intent"), value=Label("b");
            for(int i=0;i<text.Length;i++)
            {
                text[i].gameObject.SetActive(i<5);
                if(i<5)text[i].font=text[0].font;
            }
            var health=Label("small").Split('/');
            if(health.Length!=2 || !int.TryParse(health[0],out int now) || !int.TryParse(health[1],out int limit))return;
            maxHealth=Mathf.Max(1,limit);
            Rows.Configure(boss,BossAlly.None,Label("foe-label"),false);
            ShowHealth(now);
            ShowStagger(0);
            DrawStagger(0,true);
            switch(title)
            {
                case "마나번": Intent(BattleMark.Mana,"마나 감소",value);break;
                case "회복": Intent(BattleMark.Heal,title,"+"+value);break;
                case "강공격": Intent(BattleMark.Heavy,title,value);break;
                case "공격": Intent(BattleMark.Sword,title,value);break;
                default:Intent(BattleMark.Unknown,"행동 미공개","","");break;
            }
            string buff=Array.Find(data.labels,a=>a.tag is "foe-condition" or "foe-condition boost")?.text ?? "";
            Rows.Effects(string.IsNullOrWhiteSpace(buff)?0:1,true);
            if(Rows.Marks.Visible>0)
            {
                bool reflects=buff.StartsWith("반사");
                bool power=buff.StartsWith("자기 강화");
                Rows.Marks.Draw(0,reflects ? BattleMark.Mirror : power ? BattleMark.Power : BattleMark.Defense,
                    power ? buff.Replace("자기 강화 ","") : buff);
            }
            DrawChanges(true);
        }
    }
}
