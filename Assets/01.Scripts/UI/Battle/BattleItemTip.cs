using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using OZGL4.BattleCore;

namespace GameLab.UI
{
    public sealed partial class BattleItemTip : UnityEngine.UI.MaskableGraphic
    {
        [SerializeField] BattleItemMarks marks;
        [SerializeField] UnityEngine.UI.Image itemIcon, crystal;
        [SerializeField] UnityEngine.UI.RawImage rolled;
        [SerializeField] Sprite coin;
        [SerializeField] TMP_FontAsset bookFace;
        [SerializeField] TMP_Text title, rule, cost, caption;
        [SerializeField] RectTransform divider;
        [SerializeField] TMP_Text[] firstPair;

        static readonly Color32 Cream=new(252,236,210,255), Mint=new(129,214,197,255),
            Quiet=new(219,194,164,255), Loss=new(255,169,134,255);
        readonly List<TMP_Text> labels=new();
        readonly List<UnityEngine.UI.Image> badges=new();
        readonly List<UnityEngine.UI.RawImage> faces=new();
        int used,icons,tiles;
        float y;
        const float Left=28;
        float Right=>rectTransform.rect.width-Left;
        float Width=>Right-Left;
        float Pitch=>lines.Count>20?25:lines.Count>12?27:30;
        internal TMP_Text Caption=>caption;
        internal TMP_Text Title=>title;
        internal TMP_Text Rule=>rule;
        internal UnityEngine.UI.Image Icon=>itemIcon;

        // 원본 주사위의 현재 두 눈을 표시한다. 가방이 회전해도 빨간 눈은 왼쪽이다.
        internal void ShowDice(Texture pair)
        {
            if(!rolled)return;
            if(rolled.texture!=pair)rolled.texture=pair;
            rolled.enabled=pair;
            itemIcon.enabled=!pair;
        }

        // 포인터가 없는 키보드 탐색은 선택 항목 중심에서 시작.
        internal static void PlaceByPointer(RectTransform panel, Canvas surface, RectTransform anchor)
        {
            var area = (RectTransform)panel.parent;
            var camera = surface && surface.renderMode != RenderMode.ScreenSpaceOverlay ? surface.worldCamera : null;
            var pointer = UnityEngine.InputSystem.Pointer.current;
            Vector2 screen = pointer?.position.ReadValue() ?? Vector2.zero;
            if (pointer == null || !RectTransformUtility.RectangleContainsScreenPoint(anchor,screen,camera) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(area,screen,camera,out var point))
                point = area.InverseTransformPoint(anchor.TransformPoint(anchor.rect.center));
            var half=Vector2.Scale(panel.rect.size,panel.localScale)*.5f;
            panel.localPosition=CursorPosition(area.rect,point,half);
        }

        internal void PlaceNearItem(RectTransform anchor)
        {
            RefreshDetails();
            var panel=rectTransform;
            var room=((RectTransform)panel.parent).rect.size-Vector2.one*24;
            var size=panel.rect.size;
            float fit=Mathf.Min(1,Mathf.Min(room.x/size.x,room.y/size.y));
            panel.localScale=new Vector3(fit,fit,1);
            PlaceByPointer(panel,canvas,anchor);
        }

        // 고정 위치는 기존 가방 옆 공간과 보스 패턴의 예외 처리를 유지한다.
        internal void PlaceBesideBag(RectTransform grid, RectTransform speech, RectTransform reward = null,
            RectTransform mana = null)
        {
            RefreshDetails();
            const float inset=12, rim=40, offset=72;
            var panel=rectTransform;
            var area=(RectTransform)panel.parent;
            var rect=grid.rect;
            Vector2 top=area.InverseTransformPoint(grid.TransformPoint(rect.max));
            Vector2 bottom=area.InverseTransformPoint(grid.TransformPoint(new Vector2(rect.xMax,rect.yMin)));
            float edge=Mathf.Max(top.x,bottom.x);
            var bounds=area.rect;
            var size=panel.rect.size;
            float available=bounds.xMax-edge-2*inset;
            float scale=Mathf.Clamp01(Mathf.Min(available/size.x,(bounds.height-2*inset)/size.y));
            panel.localScale=new Vector3(scale,scale,1);
            var half=size*(.5f*scale);
            var position=new Vector2(
                Mathf.Min(edge+rim+half.x,bounds.xMax-inset-half.x),
                Mathf.Clamp(top.y-offset+half.y,bounds.yMin+inset+half.y,bounds.yMax-inset-half.y));
            if(speech && speech.gameObject.activeInHierarchy){
                const float gap=18;
                var lower=(Vector2)area.InverseTransformPoint(speech.TransformPoint(speech.rect.min));
                var upper=(Vector2)area.InverseTransformPoint(speech.TransformPoint(speech.rect.max));
                if(position.x+half.x>lower.x-gap && position.x-half.x<upper.x+gap &&
                   position.y+half.y>lower.y-gap && position.y-half.y<upper.y+gap)
                    position.y=Mathf.Max(bounds.yMin+inset+half.y,lower.y-gap-half.y);
            }
            if (reward && reward.gameObject.activeInHierarchy)
            {
                Vector2 lower = area.InverseTransformPoint(reward.TransformPoint(reward.rect.min));
                Vector2 upper = area.InverseTransformPoint(reward.TransformPoint(reward.rect.max));
                // Use the space on the flap when a normal tooltip would cover
                // a target. Keep the mana strip and the floor heading clear.
                if (mana && mana.gameObject.activeInHierarchy && position.x + half.x > lower.x - inset)
                {
                    Vector2 strip = area.InverseTransformPoint(mana.TransformPoint(
                        new Vector2(mana.rect.center.x, mana.rect.yMax)));
                    float baseY = strip.y + inset;
                    float room = bounds.yMax - bounds.height * .148f - baseY;
                    float fit = Mathf.Min(scale, room / size.y);
                    if (fit >= .79f && strip.x - size.x * fit * .5f >= bounds.xMin + inset &&
                        strip.x + size.x * fit * .5f <= edge + rim)
                    {
                        panel.localScale = new Vector3(fit, fit, 1);
                        panel.localPosition = new Vector2(strip.x, baseY + size.y * fit * .5f);
                        return;
                    }
                }
                float below = lower.y - 22 - half.y;
                if (position.x + half.x > lower.x - inset && position.x - half.x < upper.x + inset &&
                    position.y - half.y < upper.y + 38 && position.y > below &&
                    below - half.y >= bounds.yMin + inset)
                    position.y = below;
            }
            panel.localPosition=position;
        }

        internal static Vector2 CursorPosition(Rect bounds, Vector2 point, Vector2 half)
        {
            const float dx=20, dy=16, inset=12;
            float x=point.x+dx+half.x;
            float y=point.y+dy+half.y;
            if (x+half.x>bounds.xMax-inset) x=point.x-dx-half.x;
            if (y+half.y>bounds.yMax-inset) y=point.y-dy-half.y;
            x=Mathf.Clamp(x,bounds.xMin+half.x+inset,bounds.xMax-half.x-inset);
            y=Mathf.Clamp(y,bounds.yMin+half.y+inset,bounds.yMax-half.y-inset);
            return new Vector2(x,y);
        }

        internal static BagItem Resolve(BagEntry entry)
        {
            if (entry.source != null) return entry.source;
            var definition = entry.definition ? entry.definition : entry.appearance?.item;
            return definition ? new BagItem(0, definition, Vector2Int.zero) : null;
        }


        enum Group { Damage, Stagger, Total, Cost, Spent, Other, Note, Warning }
        struct Line
        {
            public string label,value;
            public Group group;
            public Sprite icon;
            public bool highlight,nested;
        }

        readonly List<Line> lines=new();
        BagEntry entry;
        BagItem subject;
        int mana,baseCost,price,red,ivory,face,energy;
        bool before,required,expanded,hasTable,locked;
        string statLabel,statValue,baseName,startValue,bonusName,bonusValue,balance;
        bool selling;
        bool Detail => Application.isPlaying && UnityEngine.InputSystem.Keyboard.current?.shiftKey.isPressed==true;

        internal void Begin(BagEntry item,BagItem instance,int mana=-1,bool limit=false,bool beforeBattle=false,
            ItemTipStyle choice=ItemTipStyle.C)
        {
            if(labels.Count==0 && firstPair!=null)labels.AddRange(firstPair);
            if(style!=choice){style=choice;SetMaterialDirty();}
            entry=item;
            subject=instance;
            this.mana=mana;
            baseCost=mana;
            required=limit;
            before=beforeBattle;
            price=red=ivory=face=energy=-1;
            forge=false;
            meal=-1;
            tableBonus=explained=0;
            opal=false;
            stoneValues=stoneStagger=null;
            flipped=false;
            locked=selling=false;
            balance=null;
            statLabel=statValue=baseName=startValue=bonusName=bonusValue=null;
            lines.Clear();
            if(beforeBattle || instance.Record.id!=11034)ShowDice(null);
            itemIcon.sprite=item.icon;
            itemIcon.preserveAspect=true;
            itemIcon.material=item.effect;
            var data=instance.Record;
            // 방향이 효과에 영향을 주는 물건은 가방에 놓인 방향을 따른다. 두 주사위는 항상 빨간 눈부터 읽는다.
            bool rotate=ItemLinks.IsPipe(data.Effect) || data.Effect is EffectKey.PulseCore or EffectKey.WindBow or EffectKey.SteelCrossbow ||
                data.id is ItemLinks.PrismId or 11019 or 11027 || data.FamilyId==11009;
            itemIcon.rectTransform.localRotation=rotate?Quaternion.Euler(0,0,-90*instance.QuarterTurns):Quaternion.identity;
            title.text=data.displayName+(instance.Enhancement>0?$" +{instance.Enhancement}":"");
            rule.text=ItemText.Describe(instance,true);
            PrepareWidth(data);
            if(data.Effect==EffectKey.ValvePipe)
            {
                int direction=(instance.QuarterTurns+(instance.ValveTurn==0?0:2))%4;
                Row("열린 갈래",direction switch {0=>"위쪽",1=>"오른쪽",2=>"아래쪽",_=>"왼쪽"});
            }
            if(data.id==13017)Note("잔열을 모으는 장비","화덕 갈퀴 · 대장장이 앞치마");
            hasTable=data.id is 11018 or 11024 or 11025 or 11034 || instance.Awakened;
        }

        internal void Row(string name,string value="",Sprite badge=null,bool linked=false,bool nested=false) =>
            Add(Group.Other,name,value,badge,linked,nested);
        internal void Warning(string text) => Add(Group.Warning,text,"");
        internal void Note(string label,string value="")=>Add(Group.Note,label,value);
        void Add(Group group,string label,string value,Sprite icon=null,bool highlighted=false,bool nested=false)
        {
            if(string.IsNullOrEmpty(label) && string.IsNullOrEmpty(value))return;
            lines.Add(new Line{group=group,label=label,value=value,icon=icon,highlight=highlighted,nested=nested});
        }

        internal void Metric(string label,string value)
        {
            statLabel=label;
            statValue=value;
        }

        internal void Sum(string label,int value,int total,string origin="기본")
        {
            if(total==value){Metric(origin=="기본"?"기본 "+label:origin+" · "+label,total.ToString());return;}
            Metric(label=="피해"?"총 피해":label,total.ToString());
            baseName=origin;
            startValue=value.ToString();
            bonusName=total<value?"감소량":"추가 피해";
            bonusValue=Delta(total-value);
        }

        internal void Recovery(string label,int current,int next,int amount)
        {
            if(current<next)
            {
                Metric(label,next.ToString());
                baseName="현재";
                startValue=current.ToString();
                bonusName="회복량";
                bonusValue=Delta(next-current);
                if(next-current<amount)Warning($"초과 회복 {amount-(next-current)} 소멸");
            }
            FinishBody();
        }

        void RollRange(int bonus)
        {
            var d=subject.Record;
            int rank=subject.Enhancement;
            bool first=d.id is 11018 or 11024;
            Metric(first?"첫 타 피해":"총 피해",ItemText.DamageRange(d,rank+bonus));
            baseName=first?"첫 타 기본":"기본";
            startValue=ItemText.DamageRange(d,rank);
            bonusName="추가 피해";
            bonusValue=Delta(bonus);
        }

        static string Delta(int delta)=>delta<0?"−"+(-delta):"+"+delta;
        internal void PassageRules(string[] weapons=null)
        {
            void Passage(int index,string value)
            {
                string weapon=weapons?[index];
                string dest=index==2?"3칸 이상":(index+1)+"칸 앞";
                Row(weapon==null?dest:dest+" · "+weapon,value,null,weapon!=null);
            }
            Passage(0,"화상 2 × 2턴");
            Passage(1,"그로기 +2");
            Passage(2,"적 공격력 −3 · 1턴");
        }

        internal void End(string label,string value="",bool warning=false,bool note=false)
        {
            if(warning)Add(Group.Warning,label,value);
            else if(note)Note(label,value);
            else Row(label,value);
            FinishBody();
        }

        internal void FinishBody()
        {
            expanded=Detail;
            Draw();
        }

        void LateUpdate()=>RefreshDetails();

        // 전투는 위치를 잡기 직전, 일반 카드는 ItemTooltip의 LateUpdate 전에 같은 프레임에서 크기를 맞춘다.
        void RefreshDetails()
        {
            if(subject==null || !Application.isPlaying)return;
            bool next=Detail;
            if(next==expanded)return;
            expanded=next;
            Draw();
        }

        void Draw()
        {
            used=icons=tiles=0;
            Header();
            bodyStart=y;
            if(statLabel!=null)Readout();
            bool haveIcon=lines.Exists(line=>line.group<=Group.Spent && line.icon);
            for(Group g=Group.Damage;g<=Group.Spent;g++)
                foreach(var line in lines)if(line.group==g)WriteRow(line,haveIcon);
            if(hasTable && !locked)Special();
            foreach(var line in lines)if(line.group>=Group.Other)WriteRow(line,false);
            if(expanded && !locked)Extra();
            Footer();
            for(int i=used;i<labels.Count;i++)labels[i].enabled=false;
            for(int i=icons;i<badges.Count;i++)badges[i].enabled=false;
            for(int i=tiles;i<faces.Count;i++)faces[i].enabled=false;
            float h=Mathf.Ceil(y);
            marks.Fit(rectTransform.rect.width,h);
            rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,h);
            SetVerticesDirty();
        }

        static void Face(TMP_Text t,Color32 color,float size,TextAlignmentOptions alignment,bool bold=false)
        {
            t.enabled=true;
            t.raycastTarget=false;
            t.enableAutoSizing=false;
            t.fontStyle=bold?FontStyles.Bold:FontStyles.Normal;
            t.fontSize=size;
            t.color=color;
            t.alignment=alignment;
            t.margin=Vector4.zero;
            t.characterSpacing=0;
            t.lineSpacing=0;
            t.textWrappingMode=TextWrappingModes.NoWrap;
            t.overflowMode=TextOverflowModes.Overflow;
        }

        // D의 이름 시작점과 마나 한 자리, 아이콘, 이름 뒤 여백.
        const float BookLeft=124, ManaSpace=49;
        string widthTitle,widthCopy,standardLines;
        int widthId;
        float preparedWidth;

        // 설명과 이름이 같으면 보석, 할인, 전투 예측, Shift 상세를 바꿔도 같은 폭을 쓴다.
        void PrepareWidth(ItemRecord data)
        {
            if(widthId!=data.id || widthTitle!=title.text || widthCopy!=rule.text)
            {
                widthId=data.id;
                widthTitle=title.text;
                widthCopy=rule.text;
                Face(rule,Cream,18,TextAlignmentOptions.MidlineLeft);
                standardLines=WrapDescription(widthCopy,FullWidth-2*Left);
                float needed=rule.GetPreferredValues(standardLines).x+2*Left+2;
                // B의 메달 옆 분류와 D의 책갈피 옆 이름을 기준으로 네 양식의 폭을 통일한다.
                title.font=bookFace?bookFace:caption.font;
                Face(title,Cream,25,TextAlignmentOptions.MidlineLeft);
                needed=Mathf.Max(needed,BookLeft+title.GetPreferredValues(widthTitle).x+ManaSpace+Left);
                // 진화 단계 안내와 연계 목록, 전용 표는 설명보다 넓은 공간이 필요하다.
                if(data.category is ItemCategory.Armor or ItemCategory.Consumable ||
                    ItemText.ShowTier(data) && data.width>=3 ||
                    data.id is Gauntlet.Id or 11024 or 15001 or 15010)
                    needed=Mathf.Max(needed,416);
                if(data.id is 11018 or 11025 or 11034)needed=FullWidth;
                preparedWidth=needed<=368?368:needed<=416?416:FullWidth;
            }
            if(rectTransform.rect.width!=preparedWidth)
                rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,preparedWidth);
        }

        string lastCopy,wrapped;
        float lastWidth;

        // 한글 기본 줄바꿈은 음절 중간도 자른다. 이 카드에서만 어절을 지키고 같은 줄 수 안에서 길이를 맞춘다.
        string WrapDescription(string copy,float width)
        {
            if(string.IsNullOrEmpty(copy))return string.Empty;
            if(lastWidth==width && (copy==lastCopy || copy==wrapped))return wrapped;
            lastWidth=width;
            lastCopy=copy.Replace('\n',' ');
            wrapped=lastCopy;
            if(rule.GetPreferredValues(lastCopy).x<=width-2)return wrapped;
            var words=lastCopy.Split(' ',System.StringSplitOptions.RemoveEmptyEntries);
            int n=words.Length;
            var lengths=new float[n];
            for(int i=0;i<n;i++)lengths[i]=rule.GetPreferredValues(words[i]).x;
            var score=new float[n+1];
            var next=new int[n];
            float space=rule.GetPreferredValues("가 가").x-rule.GetPreferredValues("가가").x;
            for(int i=n-1;i>=0;i--)
            {
                score[i]=float.MaxValue;
                next[i]=i+1;
                float length=0;
                for(int j=i;j<n;j++)
                {
                    length+=lengths[j]+(j>i?space:0);
                    float slack=width-3-length;
                    if(slack<0 && j>i)break;
                    float cost=5*width*width+slack*slack+score[j+1];
                    if(j+1<n)
                    {
                        string end=words[j];
                        if(end.EndsWith("."))cost-=7000;
                        else if(end.EndsWith("면") || end.EndsWith(","))cost-=2400;
                        else if(end is "첫" or "두" or "한" or "최대" or "최소" or "매" or "같은" or "다음" ||
                            char.IsDigit(end[^1]) || words[j+1] is "더" or "때" or "때마다" or "수")cost+=9200;
                    }
                    if(cost>=score[i])continue;
                    score[i]=cost;
                    next[i]=j+1;
                }
            }
            var lines=new List<string>();
            for(int i=0;i<n;i=next[i])lines.Add(string.Join(" ",words,i,next[i]-i));
            return wrapped=string.Join("\n",lines);
        }

        void Header()
        {
            var d=subject.Record;
            float w=rectTransform.rect.width;
            bool medal=style==ItemTipStyle.B,book=style==ItemTipStyle.D;
            float header=medal?57:book?33:style==ItemTipStyle.A?28:24;
            float x=medal?Left:book?BookLeft:style==ItemTipStyle.A?112:104;
            var center=Sockets[(int)style];center.x=medal?w*.5f:center.x*ArtScale;
            float size=book?50:medal?56:54;
            UiWidget.Place(itemIcon.rectTransform,new Rect(center.x-size/2,center.y-size/2,size,size));
            if(rolled)UiWidget.Place(rolled.rectTransform,new Rect(center.x-size/2,center.y-size/4,size,size/2));
            bool reach=d.category==ItemCategory.Gem && d.id is not (Gauntlet.FadedShard or 13021);
            title.font=(medal||book) && bookFace?bookFace:caption.font;
            Face(title,Cream,medal?27:25,medal?TextAlignmentOptions.Midline:TextAlignmentOptions.MidlineLeft,!medal&&!book);
            bool tight=!medal && baseCost>mana && Right-x-title.GetPreferredValues(title.text).x<92;
            float costWidth=Cost(medal?57:header+16,tight)+(reach?46:0);
            float titleWidth=medal?Width:Right-x-costWidth;
            FitOne(title,titleWidth);
            // 한글과 숫자가 서로 다른 글꼴을 쓸 때도 기준선은 유지하고 위아래 글꼴 영역은 확보한다.
            float titleHeight=Mathf.Max(42,Mathf.Ceil(title.GetPreferredValues(title.text).y)+4);
            float middle=(medal?80:header)+16.5f;
            UiWidget.Place(title.rectTransform,new Rect(x,middle-titleHeight*.5f,titleWidth,titleHeight));
            marks.Begin(subject,medal?Left:x,medal?46:header+34,medal?w*.5f-72:Right-x,medal);
            if(reach)marks.Reach(d,Right-18,medal?61:header+26);
            float left=book?x:Left;
            float max=Right-left;
            Face(rule,new Color32(239,220,194,255),18,medal?TextAlignmentOptions.Midline:TextAlignmentOptions.MidlineLeft);
            rule.text=!book && (rule.text==widthCopy || rule.text==standardLines)
                ? standardLines : WrapDescription(rule.text,max);
            rule.textWrappingMode=TextWrappingModes.Normal;
            rule.lineSpacing=4;
            float height=Mathf.Ceil(rule.GetPreferredValues(rule.text,max,Mathf.Infinity).y)+3;
            y=medal?119:header+66;
            UiWidget.Place(rule.rectTransform,new Rect(left,y,max,height));
            y+=height+13;
            if(book)y=Mathf.Max(y,134);
            divider.gameObject.SetActive(false);
        }

        float Cost(float center,bool tight)
        {
            bool shown=mana>=0;
            bool range=before && subject.Record.id==11034;
            bool all=before && (subject.Awakened || subject.Record.Effect==EffectKey.PulseCore);
            bool gem=shown && (mana>0||range||all);
            cost.gameObject.SetActive(shown);
            crystal.gameObject.SetActive(gem);
            if(!shown)return 0;
            bool reduced=baseCost>mana;
            Face(cost,reduced?Mint:Cream,tight?19:21,TextAlignmentOptions.MidlineRight,true);
            cost.text=range?"1~3":all?"전부":reduced?$"<size=82%><color=#DDC5A6>{baseCost}{(tight?"→":" → ")}</color></size>{mana}":mana==0?"무료":mana.ToString();
            float length=Mathf.Ceil(cost.GetPreferredValues(cost.text).x)+4;
            UiWidget.Place(cost.rectTransform,new Rect(Right-length,center-16,length,32));
            UiWidget.Place(crystal.rectTransform,new Rect(Right-length-21,center-10,18,20));
            crystal.preserveAspect=true;
            // 주사위 눈과 마나 비용 사이에 마나 아이콘을 둬 두 수치가 붙어 보이지 않게 한다.
            float width=length+(gem?28:10);
            if(ivory>0 || required)
            {
                string prefix=ivory>0?$"상아 눈 {ivory}":"필요";
                float textWidth=Measure(prefix,16)+3;
                Text(prefix,Right-width-textWidth,center-15,textWidth,30,Quiet,16,TextAlignmentOptions.MidlineRight);
                width+=textWidth+12;
            }
            return width+4;
        }

        static void FitOne(TMP_Text t,float w)
        {
            float desired=t.GetPreferredValues(t.text).x;
            if(desired>w)t.fontSize=Mathf.Max(14,t.fontSize*(w-.5f)/desired);
        }

        void Text(string value,float x,float top,float width,float height,Color32 color,float size,
            TextAlignmentOptions align=TextAlignmentOptions.MidlineLeft,bool bold=false,bool wrap=false)
        {
            if(string.IsNullOrEmpty(value))return;
            if(used==labels.Count)
            {
                var copy=Instantiate(caption,rectTransform,false);
                copy.name="Value "+used;
                copy.gameObject.SetActive(true);
                labels.Add(copy);
            }
            var t=labels[used++];
            t.text=value;
            Face(t,color,size,align,bold);
            if(wrap)t.textWrappingMode=TextWrappingModes.Normal;else FitOne(t,width);
            UiWidget.Place(t.rectTransform,new Rect(x,top,width,height));
        }

        void Badge(Sprite source,float x,float center,float size,bool dim=false)
        {
            if(icons==badges.Count)
            {
                var copy=Instantiate(itemIcon,rectTransform,false);
                copy.name="Link "+icons;
                copy.raycastTarget=false;
                copy.material=null;
                copy.rectTransform.localRotation=Quaternion.identity;
                badges.Add(copy);
            }
            var badge=badges[icons++];
            badge.enabled=true;
            badge.sprite=source;
            badge.preserveAspect=true;
            badge.color=dim?new Color(1,1,1,.55f):Color.white;
            UiWidget.Place(badge.rectTransform,new Rect(x,center-size*.5f,size,size));
        }

        void Readout()
        {
            bool sum=bonusValue!=null;
            float h=sum?64:45;
            if(style==ItemTipStyle.C && sum)
            {
                marks.Fill(Left-4,y+1,Width+8,h-2,new Color32(22,11,8,168));
                marks.Fill(Right-Width/3,y+1,Width/3+4,h-2,new Color32(137,97,51,46));
                marks.Border(Left-5,y,Width+10,h);
            }
            else
            {
                marks.Line(Left,y,Width);
                marks.Line(Left,y+h,Width);
            }
            if(sum)
            {
                float third=Width/3;
                void Column(int column,string label,string value,Color32 tone)
                {
                    float x=Left+column*third;
                    if(column>0)marks.Bar(x,y+8,h-16);
                    Text(label,x+2,y+5,third-4,22,Quiet,15,TextAlignmentOptions.Midline);
                    Text(value,x+2,y+26,third-4,33,tone,26,TextAlignmentOptions.Midline,true);
                }
                Column(0,baseName,startValue,Cream);
                Column(1,bonusName,bonusValue,bonusValue.StartsWith("−")?Loss:Cream);
                Column(2,statLabel,statValue,bonusValue.StartsWith("−")?Loss:Mint);
            }
            else
            {
                Text(statLabel,Left,y,Width*.55f,h,Cream,18,TextAlignmentOptions.MidlineLeft,true);
                Text(statValue,Left+Width*.55f,y,Width*.45f,h,Cream,24,TextAlignmentOptions.MidlineRight,true);
            }
            y+=h+5;
            bodyStart=y;
        }

        float Measure(string value,float size,float width=Mathf.Infinity)
        {
            caption.enableAutoSizing=false;
            caption.fontSize=size;
            caption.margin=Vector4.zero;
            caption.textWrappingMode=TextWrappingModes.Normal;
            var actual=caption.GetPreferredValues(value,width,Mathf.Infinity);
            return Mathf.Ceil(float.IsInfinity(width)?actual.x:actual.y);
        }

        void WriteRow(Line line,bool indent)
        {
            bool spent=line.group==Group.Spent,alert=line.group==Group.Warning;
            bool solo=string.IsNullOrEmpty(line.value);
            bool note=line.group==Group.Note || line.nested;
            float size=note?15.5f:16.5f;
            float edge=Left+(line.nested?26:0);
            float icon=line.nested?18:20;
            float x=edge+(line.icon || indent?icon+6:0);
            float available=Right-x;
            float labelNeed=Measure(line.label,size);
            float valueNeed=solo?0:Measure(line.value,size+1);
            // 왼쪽 문구가 짧으면 빈 폭을 오른쪽 값에 먼저 배정한다.
            float limit=Mathf.Max(available*.67f,available-labelNeed-12);
            float rightWidth=solo?0:Mathf.Min(limit,valueNeed+6);
            float labelWidth=available-(solo?0:rightWidth+12);
            float h=Pitch;
            bool multiline=labelNeed>labelWidth+1;
            bool wrapValue=valueNeed>rightWidth+1;
            bool split=multiline && wrapValue;
            float firstHeight=0;
            if(split)
            {
                labelWidth=rightWidth=available;
                firstHeight=Measure(line.label,size,available)+4;
                h=firstHeight+Measure(line.value,size+1,available)+4;
            }
            else
            {
                if(multiline)h=Mathf.Max(h,Measure(line.label,size,labelWidth)+5);
                if(wrapValue)h=Mathf.Max(h,Measure(line.value,size+1,rightWidth)+5);
            }
            if(line.icon)Badge(line.icon,edge,y+h*.5f,icon,spent);
            if(y>bodyStart+6)marks.Line(edge,y,Right-edge,line.group!=Group.Note && !alert);
            var labelColor=alert?Loss:spent||note||line.group==Group.Total?Quiet:Cream;
            Text(line.label,x,y,labelWidth,split?firstHeight:h,labelColor,size,wrap:multiline);
            bool amount=false;
            if(!solo && !wrapValue && line.group is Group.Damage or Group.Stagger or Group.Cost)
            {
                // 단위와 수치의 높이는 같게 두고, 부호와 숫자에만 굵기를 준다.
                int gap=line.value.LastIndexOf(' ');
                if(gap>0 && gap+1<line.value.Length && line.value[gap+1] is '+' or '−')
                {
                    line.value=$"<color=#DBC2A4><size=92%>{line.value[..gap]}</size></color>  <b>{line.value[(gap+1)..]}</b>";
                    amount=true;
                }
            }
            if(!solo)Text(line.value,Right-rightWidth,y+firstHeight,rightWidth,h-firstHeight,
                alert?Loss:line.highlight?Mint:spent?Quiet:Cream,size+1,TextAlignmentOptions.MidlineRight,!note&&!spent&&!amount,wrapValue);
            y+=h;
        }

        float bodyStart;
        void Footer()
        {
            bool sale=subject.Record.category!=ItemCategory.Event && (subject.CanRemove || subject.Bottles>0);
            int amount=price>=0?price:Mathf.Max(1,ItemSupplyTable.DefaultPrice(subject.Data)/2);
            string value=sale?amount+" G":"판매 불가";
            if(y==bodyStart && statLabel!=null)y-=5;
            else {y+=3;marks.Line(Left,y,Width);}
            y+=4;
            Text("판매가",Left,y,88,31,Quiet,16);
            Text(value,Left+90,y,Width-90,31,sale?Cream:Quiet,sale?18:16,TextAlignmentOptions.MidlineRight,sale);
            if(sale)
            {
                float x=Right-Measure(value,18)-24;
                if(coin)Badge(coin,x,y+15.5f,17);
                if(subject.Bottles>0)Text("회복약을 비운 뒤",Left+90,y,x-Left-98,31,Quiet,15.5f,TextAlignmentOptions.MidlineRight);
            }
            y+=31+(style==ItemTipStyle.D?18:15);
        }

        void Extra()
        {
            var d=subject.Record;
            if(before && ItemLinks.CanEnhance(d) && subject.Enhancement<InventoryActions.MaxEnhancement && !forge && !selling)
            {
                var next=ItemText.Forge(subject,subject.Enhancement,0);
                string label=$"+{subject.Enhancement+1} 강화";
                if(d.Effect==EffectKey.WindBow && subject.Enhancement==0)label+=" · 빈칸 2개 이상";
                WriteRow(new Line {group=Group.Note,label=label,value=next.after},false);
            }
            if(d.Effect==EffectKey.WindBow)
                WriteRow(new Line {group=Group.Note,label="빈칸에서 제외",value="변환문 · 굴절 프리즘"},false);
            if(d.Effect==EffectKey.BladeWheel)
            {
                WriteRow(new Line {group=Group.Note,label="필요 마나",value="후보 중 가장 높은 비용"},false);
                WriteRow(new Line {group=Group.Note,label="실제 소모",value="뽑힌 무기의 마나만 사용"},false);
            }
            if(d.Effect==EffectKey.PulseCore)
                WriteRow(new Line {group=Group.Note,label="장비별 전류 소모",value="해당 장비의 마나 비용"},false);
            if(d.id==13015)WriteRow(new Line {group=Group.Note,label="할인 제외",value="코어 발동 · 각성 장갑"},false);
            if(d.id==11016)WriteRow(new Line {group=Group.Note,label="힘 증가에서 제외",value="빛바랜 조각"},false);
            if(d.id==11017 && !subject.Awakened && subject.Kills<Gauntlet.MaxKills)
                WriteRow(new Line {group=Group.Note,label="직접 처치로 진화",value="2회 철제 권갑 · 6회 기사의 맹세"},false);
            if(!string.IsNullOrEmpty(balance))WriteRow(new Line {group=Group.Note,label="거래 후 잔액",value=balance},false);
        }
    }
}
