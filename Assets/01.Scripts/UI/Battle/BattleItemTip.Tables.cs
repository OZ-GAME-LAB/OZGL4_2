using System;
using TMPro;
using UnityEngine;
using OZGL4.BattleCore;

namespace GameLab.UI
{
    public sealed partial class BattleItemTip
    {
        bool forge,opal;
        int tableBonus,meal;
        string[] stoneValues,stoneStagger;
        bool flipped;

        // 전투 판정이 정해진 눈만 강조한다. 굴리기 전에는 범위와 모든 경우를 표시한다.
        internal void Dice(BattlePack.Dice dice,int original)
        {
            red=dice.red;
            ivory=dice.ivory;
            baseCost=original;
            opal=baseCost>mana;
        }

        internal void Dagger(int now,bool canFlip)
        {
            face=now;
            flipped=now!=3 && !canFlip;
        }
        internal void Stones(string[] results,string[] changes)
        {
            stoneValues=results;
            stoneStagger=changes;
        }
        internal void SpentStone()=>stoneValues=Array.Empty<string>();
        internal void Charge(int mp)=>energy=mp;
        internal void Meal(ItemCategory? kind,bool first)=>meal=first?MealIndex(kind):-2;
        static int MealIndex(ItemCategory? kind)=>kind switch
        {
            null=>0, ItemCategory.Weapon=>1, ItemCategory.Armor=>2, ItemCategory.Gem=>3, _=>4
        };

        void Eye(int side,int number)
        {
            if(!entry.faces || !rolled)return;
            if(tiles==faces.Count)
            {
                var picture=Instantiate(rolled,rectTransform,false);
                picture.name="Die "+tiles;
                picture.raycastTarget=false;
                faces.Add(picture);
            }
            var die=faces[tiles++];
            die.enabled=true;
            die.texture=entry.faces.texture;
            var uv=UnityEngine.Sprites.DataUtility.GetOuterUV(entry.faces);
            float w=(uv.z-uv.x)/8,h=(uv.w-uv.y)/2;
            die.uvRect=new Rect(uv.x+(number-1)*w,uv.y+(1-side)*h,w,h);
            UiWidget.Place(die.rectTransform,new Rect(Left,y+4,19,19));
        }

        // 송곳은 결과까지 한 칸에 적으므로 짧은 '무기' 열의 남는 폭을 '소모품·보조' 열로 옮긴다.
        static readonly float[] MealColumns={0,70,134,214,294,392};

        void Table(string label,string[] keys,string first,string[] values,int selected=-1,
            string second=null,string[] more=null,int side=-1)
        {
            const float row=26;
            float h=more==null?2*row:3*row;
            bool hasEye=side>=0 && entry.faces;
            float firstColumn=label==null?0:hasEye?139:119;
            float left=Left+firstColumn,width=(Width-firstColumn)/keys.Length;
            y+=4;
            marks.Line(Left,y-4,Width);
            marks.Fill(left,y,width*keys.Length,row,new Color32(178,132,79,24));
            if(hasEye)Eye(side,side==0?red>0?red:5:ivory>0?ivory:2);
            if(label!=null)
            {
                float offset=hasEye?24:0;
                Text(label,Left+offset,y,firstColumn-offset-5,row,Quiet,15.5f);
                Text(first,Left,y+row,firstColumn-4,row,Quiet,15.5f);
                if(more!=null)Text(second,Left,y+row*2,firstColumn-4,row,Quiet,15.5f);
            }
            for(int i=0;i<keys.Length;i++)
            {
                float unit=Width/MealColumns[^1];
                float x=left+(label==null?MealColumns[i]*unit:i*width);
                float cellWidth=label==null?(MealColumns[i+1]-MealColumns[i])*unit:width;
                bool pick=selected==i;
                if(pick)
                {
                    marks.Fill(x,y,cellWidth,h,new Color32(218,169,90,39));
                    marks.Border(x,y,cellWidth,h,true);
                }
                else if(i>0 && i-1!=selected)marks.Bar(x,y+6,row-12);
                void Cell(string text,int n,float size,bool bold)
                {
                    Text(text,x+2,y+row*n,cellWidth-4,row,n>0||pick?Cream:Quiet,size,TextAlignmentOptions.Midline,bold);
                }
                Cell(keys[i],0,15.5f,pick);
                Cell(values[i],1,label==null?15.5f:18,true);
                if(more!=null)Cell(more[i],2,16.5f,true);
            }
            y+=h+6;
        }

        void Special()
        {
            var d=subject.Record;
            int rank=subject.Enhancement;
            // 다른 무기로 눈을 뒤집을 때 첫 타 보석까지 먼저 쓸 수 있다. 아직 뒤집기 전인 전투 표에는 기본값을 쓴다.
            int bonus=d.id==11018 && !before && !flipped?0:tableBonus;
            string Damage(int value)=>(value+rank+bonus).ToString();
            string heading=bonus>0?"피해 합계":"기본 피해";
            if(d.id==11034)
            {
                if(!expanded && red>0)return;
                var powers=new string[6];
                for(int i=0;i<6;i++)powers[i]=Damage(new BattlePack.Dice(i+1,0).Power);
                Table("빨간 주사위 눈",new[]{"1","2","3","4","5","6"},heading,powers,red-1,side:0);
                string Mana(int cost)=>Mathf.Max(1,cost-(opal?1:0)).ToString();
                Table("상아 주사위 눈",new[]{"1~2","3~5","6"},"마나 소모",new[]{Mana(3),Mana(2),Mana(1)},
                    ivory<1?-1:ivory<3?0:ivory<6?1:2,side:1);
            }
            else if(d.id==11018)
            {
                if(!expanded && face>0)return;
                Table(flipped?"뒤집힌 눈":"단검의 눈",new[]{"2","4","6","8"},bonus>0?"첫 타 합계":"첫 타 기본 피해",
                    new[]{Damage(2),Damage(4),Damage(6),Damage(8)},face>0 && face!=3?face/2-1:-1,
                    bonus>0?"뒤집은 뒤 합계":"뒤집은 뒤 피해",flipped?null:new[]{Damage(8),Damage(6),Damage(4),Damage(2)});
            }
            else if(d.id==11024)
            {
                if(!expanded && stoneValues is {Length:0})return;
                bool known=stoneValues is {Length:3};
                var powers=known?stoneValues:new string[3];
                var stagger=known?stoneStagger:new string[3];
                for(int i=0;i<3;i++)
                {
                    var stone=BattlePack.Stone(i+1);
                    if(!known)powers[i]=Damage(stone.power);
                    if(!known)stagger[i]="+"+stone.stagger;
                }
                Table("첫 타 · 각 1/3",new[]{"파랑","금빛","빨강"},known?"체력 감소":heading,powers,-1,known?"그로기 변화":"기본 그로기",stagger);
            }
            else if(d.id==11025)
            {
                if(!expanded && meal!=-1)return;
                Table(null,new[]{"먹이 없음","무기","방어구","보석","소모품·보조"},null,
                    new[]{"피해 +1","피해 +3","방어도 +3","그로기 +2","약화 2 · 1턴"},meal);
            }
            else if(subject.Awakened)
            {
                if(!expanded && energy>0)return;
                int slots=Mathf.Clamp(energy,3,6);
                var mp=new string[slots];
                var hits=new string[slots];
                for(int i=0;i<slots;i++)
                {
                    int value=i==slots-1?Mathf.Max(slots,energy):i+1;
                    mp[i]=value.ToString();
                    hits[i]=(InventoryActions.AttackPower(subject,value)+bonus).ToString();
                }
                Table("남은 마나",mp,heading,hits,energy>0?slots-1<energy?slots-1:energy-1:-1);
            }
        }
    }
}
