using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Mark = GameLab.UI.BagEngraving.Mark;

namespace GameLab.UI
{
    internal sealed partial class BagRoom
    {
        const int Upcoming=4, CharmColumns=4, BagColumns=3;
        const float ShelfX=87, ShelfWidth=621, ShelfHeight=570, BagRow=190, Gap=12;
        int Columns=>jewelry?CharmColumns:BagColumns;
        float Row=>jewelry?446f/3:BagRow;
        int BagRows=>(BagLook.All.Length+BagColumns-1)/BagColumns;
        Texture2D borders;
        float scrollTime,scrollStart,scrollTarget,lastScroll;
        internal bool Still=>!root||root.reduceMotion;

        [SerializeField] RectTransform bagList,charmList,trackLine;
        [SerializeField] Texture2D thumbs,compass;
        // The same folded and unfolded silhouettes drive the thumbnail and the camera
        // framing. All measurements are in prefab units. The live bag never stretches.
        readonly struct FitInfo
        {
            internal readonly int tile;
            internal readonly float hem,width,folded,opened,badgeX,badgeY,badgeSize;
            internal FitInfo(int tile,float hem,float width,float folded,float opened,float x,float y,float d)
            {
                this.tile=tile;this.hem=hem;this.width=width;this.folded=folded;this.opened=opened;
                badgeX=x;badgeY=y;badgeSize=d;
            }
            internal static FitInfo For(string key)=>key switch {
                "base"=>new FitInfo(0,345,476,349,690,60.2f,77.9f,11.8f),
                "bread"=>new FitInfo(1,336,460,336,680,61.1f,79.7f,12.1f),
                "release"=>new FitInfo(2,339,458,345,686,60.9f,78.9f,12.2f),
                "hunger"=>new FitInfo(3,337,464,344,684,59.1f,79.6f,12.0f),
                "survivor"=>new FitInfo(4,341,488,344,687,60.8f,79.3f,11.4f),
                "void"=>new FitInfo(5,350,504,353,692,60.4f,77.5f,11.0f),
                "bin"=>new FitInfo(6,367,476,380,721,60.7f,72.9f,11.6f),
                "dragon"=>new FitInfo(7,358,467,359,703,60.3f,74.5f,11.9f),
                "wood"=>new FitInfo(8,352,464,358,701,60.2f,75.8f,12.0f),
                "stars"=>new FitInfo(9,342,464,354,695,60.5f,78.4f,12.0f),
                "shroom"=>new FitInfo(10,349,461,354,700,60.6f,76.4f,12.1f),
                "oven"=>new FitInfo(11,350,465,353,695,60.4f,76.2f,12.0f),
                "loom"=>new FitInfo(12,385,487,388,729,60.5f,69.1f,11.3f),
                "bell"=>new FitInfo(13,350,476,382,725,60.5f,77.0f,11.4f),
                "left"=>new FitInfo(14,345,465,354,697,60.8f,77.5f,11.9f),
                "oak"=>new FitInfo(15,337,464,344,683,60.4f,79.5f,12.1f),
                "moon"=>new FitInfo(16,346,459,357,699,60.5f,77.0f,12.1f),
                "scale"=>new FitInfo(17,347,461,351,698,60.4f,76.8f,12.1f),
                "sun"=>new FitInfo(18,344,465,353,691,60.5f,77.9f,12.0f),
                "letter"=>new FitInfo(19,337,464,340,683,60.8f,79.6f,12.0f),
                "watch"=>new FitInfo(20,348,482,361,703,60.7f,77.3f,11.5f),
                "eclipse"=>new FitInfo(21,345,491,383,726,60.5f,78.3f,11.3f),
                "light"=>new FitInfo(22,380,537,434,861,60.8f,72.6f,10.1f),
                "dark"=>new FitInfo(23,378,536,434,851,60.4f,73.1f,10.0f),
                "myth"=>new FitInfo(24,415,624,509,911,60.7f,69.6f,8.5f),
                "cosmos"=>new FitInfo(25,405,560,507,847,60.7f,70.8f,8.7f),
                "witch"=>new FitInfo(26,381,667,560,903,61.4f,77.4f,7.8f),
                "hero"=>new FitInfo(27,379.8925f,529.5848f,461.6207f,801.2207f,61f,76.59747f,9.247f),
                "clock"=>new FitInfo(28,368.7911f,470.3464f,372.0586f,711.6586f,61f,75.44806f,11.456f),
                "spell"=>new FitInfo(29,371.84f,475.5901f,388.7682f,728.3682f,61f,75.56704f,10.91048f),
                "lucia"=>new FitInfo(30,382.2749f,499.1706f,411.1212f,750.7212f,61f,74.16526f,10.36221f),
                "fury"=>new FitInfo(31,387.3069f,507.8223f,419.1286f,758.7286f,61f,73.3674f,10.20832f),
                "shade"=>new FitInfo(32,372.7639f,500.1375f,410.6062f,750.2062f,61f,76.19118f,10.3796f),
                "hour"=>new FitInfo(33,404,562,468,810,61,69.3392f,9.72679f),
                "theatre"=>new FitInfo(34,433,598,516,856,61,67.77108f,8.32806f),
                "bern"=>new FitInfo(35,347.8818f,500.04f,392.3934f,731.9934f,61,76.4990f,10.84711f),
                _=>new FitInfo(-1,346,480,353,698,61,78,10)
            };
        }

        sealed class Cell
        {
            internal Image face;
            internal TMP_Text name,number;
            internal BagShelfFocus focus;
            internal RawImage frame;
            internal BagTrim divider;
            internal RectTransform selected;
            internal Image[] pendants;
            internal int state=-1;
            internal bool locked,secret;
        }
        Cell[] looks,gems;
        void CenterBag(int index)
        {
            scroll.StopMovement();scrollTime=0;
            float top=(index/BagColumns-1)*BagRow;
            cards.anchoredPosition=new Vector2(0,Mathf.Clamp(top,0,Mathf.Max(0,BagRows*BagRow-ShelfHeight)));
            Locator();
        }
        internal void Wheel(PointerEventData e)
        {
            if(jewelry||Mathf.Abs(e.scrollDelta.y)<.05f){
                scrollTime=0;scroll.OnScroll(e);return;
            }
            scroll.StopMovement();
            float y=scrollTime>0?scrollTarget:cards.anchoredPosition.y;
            scrollTarget=Mathf.Clamp((Mathf.Round(y/Row)-Mathf.Sign(e.scrollDelta.y))*Row,
                0,Mathf.Max(0,cards.sizeDelta.y-ShelfHeight));
            lastScroll=scrollStart=cards.anchoredPosition.y;
            scrollTime=.19f;
            if(Still)ScrollShelf(scrollTime);
        }
        void ScrollShelf(float dt)
        {
            if(scrollTime<=0)return;
            // A drag or a press on the scrollbar takes over immediately.
            if(jewelry||Mathf.Abs(lastScroll-cards.anchoredPosition.y)>.5f){scrollTime=0;return;}
            scrollTime=Still?0:Mathf.Max(0,scrollTime-dt);
            float t=scrollTime/.19f;
            lastScroll=Mathf.Lerp(scrollTarget,scrollStart,t*t*t);
            cards.anchoredPosition=new Vector2(0,lastScroll);
            Locator();
        }
        internal void BringIntoView(int row)
        {
            if(!cards)return;
            scrollTime=0;
            float extent=Mathf.Max(0,cards.sizeDelta.y-scroll.viewport.rect.height);
            float top=Mathf.Clamp(row*Row,0,cards.sizeDelta.y);
            float low=Mathf.Clamp(top+Row-scroll.viewport.rect.height,0,extent);
            scroll.StopMovement();
            cards.anchoredPosition=new Vector2(0,Mathf.Clamp(cards.anchoredPosition.y,low,Mathf.Min(top,extent)));
            Locator();
        }
        void Reveal(int index)
        {
            int item=jewelry?draft.Slots[pin]:index;
            if(item>=0)BringIntoView(item/Columns);
        }
        void Locator()
        {
            if(draft==null||!cards)return;
            float y=(Array.IndexOf(BagLook.All,Current)/BagColumns)*BagRow-cards.anchoredPosition.y;
            home.gameObject.SetActive(!jewelry&&(y< -2||y+BagRow>ShelfHeight+2));
        }
        void DrawShelf()
        {
            var sheet=jewelry?charmList:bagList;
            int count=jewelry?charms.Length:BagLook.All.Length;
            int total=jewelry?count:count+Upcoming;
            float height=(jewelry?(count+CharmColumns-1)/CharmColumns:BagRows+1)*Row;
            scrollTime=0;
            if(!borders)borders=Resources.Load<Texture2D>(BagLook.Path+"wardrobeFrames");
            float view=jewelry?446:ShelfHeight,mid=jewelry?618:553;
            scroll.StopMovement();
            if(sheet!=cards){
                cards.gameObject.SetActive(false);
                cards=sheet;
                scroll.content=cards;
                cards.gameObject.SetActive(true);
            }
            Place(scroll.viewport,ShelfX+ShelfWidth*.5f,mid,ShelfWidth,view);
            Place((RectTransform)rail.transform,729,mid,28,view-6);
            Place(trackLine,14,(view-6)*.5f,1.5f,view-17);
            rail.gameObject.SetActive(height>view);scroll.vertical=height>view;scroll.scrollSensitivity=Row*.66f;
            cards.sizeDelta=new Vector2(ShelfWidth,height);
            cards.anchoredPosition=new Vector2(0,Mathf.Clamp(cards.anchoredPosition.y,0,Mathf.Max(0,height-view)));
            var cells=jewelry?(gems??=new Cell[total]):(looks??=new Cell[total]);
            var slots=draft.Slots;
            for(int i=0;i<total;i++){
                bool locked=i<count && !(jewelry?run.CanUseCharm(i):run.CanUseBag(BagLook.All[i].id));
                bool secret=locked && (jewelry?run.SecretCharm(i):run.SecretBag(BagLook.All[i].id));
                var row=cells[i];
                if(row==null||row.locked!=locked||row.secret!=secret){
                    if(row!=null){
                        row.face.gameObject.SetActive(false);
                        Destroy(row.face.gameObject);
                    }
                    row=cells[i]=Card(i,i>=count,secret);
                    row.locked=locked;
                    row.secret=secret;
                    if(locked&&!secret){
                        var p=row.face.rectTransform;
                        var shade=Ink(p,p.rect.width*.5f,22,62,27,"231E27F0");
                        Label(shade.transform,"잠김",31,13,60,25,16,"F4D092");
                    }
                }
                if(i>=count||secret)continue;
                if(jewelry){
                    int site=Array.IndexOf(slots,i);
                    bool active=site>=0&&site==pin;
                    int mark=(site+1)*2+(active?1:0);
                    if(row.state==mark)continue;
                    row.state=mark;
                    bool equipped=site>=0;
                    row.frame.uvRect = equipped ? new Rect(441f/1024,386f/768,412f/1024,378f/768)
                                                : new Rect(9f/1024,386f/768,412f/1024,378f/768);
                    // 남색 가방 카드의 아치와 별은 살리고 장식 바탕만 무채색에 가깝게 맞춘다.
                    row.frame.color=equipped?Color.white:C("FFDF91");
                    row.divider.enabled=!equipped;
                    row.name.color=C(equipped?"FFECC4":"F8E8CE");
                    row.selected.gameObject.SetActive(active);
                    row.number.transform.parent.gameObject.SetActive(site>=0);
                    if(site>=0)row.number.text=(site+1).ToString();
                }else{
                    var entry=BagLook.All[i];
                    bool chosen=entry==Current,worn=entry.id==wearing;
                    int mark=(chosen?1:0)+(worn?2:0);
                    if(row.state!=mark){
                        row.name.color=C(chosen?"FFE4A3":"F2E2CA");
                        row.focus.Highlight(chosen,worn,row.state>=0);
                        row.state=mark;
                    }
                    var items=draft.sets[i].charms;
                    for(int k=0;k<items.Length;k++){
                        var image=row.pendants[k];
                        int item=items[k];
                        var sprite=item<0?null:charms[item];
                        if(image.sprite==sprite)continue;
                        image.sprite=sprite;image.enabled=sprite;
                        if(!sprite)continue;
                        var t=image.rectTransform;
                        t.pivot=sprite.pivot/sprite.rect.size;
                        float size=BagAdornment.CharmHeight(k,item);
                        t.sizeDelta=new Vector2(size*sprite.rect.width/sprite.rect.height,size);
                    }
                }
            }
            Locator();
        }
        Cell Card(int index,bool future,bool secret)
        {
            if(!jewelry)return Portrait(index,future,secret);
            float step=ShelfWidth/CharmColumns,w=step-9,h=Row-8;
            var row=new Cell();
            var cell=row.face=Ink(cards,step*(.5f+index%CharmColumns),Row*(.5f+index/CharmColumns),w,h,"00000000");
            var p=cell.transform;
            float half=w*.5f;
            var button=Click(cell,()=>Pick(index));
            var focus=cell.gameObject.AddComponent<BagShelfFocus>();
            focus.room=this;focus.row=index/CharmColumns;
            if(secret){
                cell.name="숨겨진 장식";
                Border(p,half,h*.5f,220,198,w,h);
                Engrave(p,Mark.Star,half,55,32,"98805ACC");
                Label(p,"잠김",half,119,w-18,26,16,"D7BA99");
                return row;
            }
            cell.name=BagLook.Trinkets[index];
            row.frame=Texture(p,borders,half,h*.5f,w,h);
            Trim(p,BagTrim.Style.Pool,half,56,122,112,"DDA8621E");
            var art=Ink(p,half,51,60,80,"FFFFFF");art.preserveAspect=true;art.sprite=charms[index];art.name="Pendant";
            // 착용 테두리에 그려진 장식선 아래로 모든 이름의 기준선을 맞춘다.
            row.divider=Trim(p,BagTrim.Style.Rule,half,105,115,1.5f,"E6AF6B85");
            row.name=Label(p,cell.name,half,120,w-18,26,16,"F8E8CE");
            row.name.enableAutoSizing=true;
            var tag=Trim(p,BagTrim.Style.Ribbon,26,31,22,32,"683219").transform;
            row.number=Label(tag,"",11,13,21,23,15,"FFE7B6");
            row.selected=Area(p,"Selected",w-22,25,16,16);
            Engrave(row.selected,Mark.Star,8,8,13,"FFE09B");
            var drag=cell.gameObject.AddComponent<CharmDrag>();drag.room=this;drag.charm=index;
            Hover(button,Trim(p,BagTrim.Style.Pool,half,h*.5f,w*1.25f,h*1.4f,"FFCF86"));
            return row;
        }

        // The atlas uses the same 512 x 384 design units as the observatory artwork.
        RawImage Border(Transform p,float x,float y,float u,float v,float w,float h)
        {
            var layer=Texture(p,borders,x,y,w,h);
            layer.uvRect=new Rect(u/512,1-(v+h)/384,w/512,h/384);
            return layer;
        }
        Cell Portrait(int index,bool future,bool secret)
        {
            int column=future?index-BagLook.All.Length:index%BagColumns;
            int line=future?BagRows:index/BagColumns;
            float step=(ShelfWidth+Gap)/(future?Upcoming:BagColumns),width=step-Gap,half=width*.5f;
            var row=new Cell();
            var cell=row.face=Ink(cards,column*step+half,(line+.5f)*BagRow,width,180,"00000000");
            var p=cell.transform;
            if(future||secret){
                cell.name=secret?"잠김":"미공개";
                if(secret){
                    Click(cell,()=>Pick(index));
                    var hint=cell.gameObject.AddComponent<BagShelfFocus>();
                    hint.room=this;hint.row=line;
                }
                Border(p,half,90,220,198,width,180);
                Engrave(p,Mark.Pack,half,84,57,"98805ACC");
                Label(p,cell.name,half,156,width-8,33,21,"B6ADA0");
                return row;
            }
            var look=BagLook.All[index];
            cell.name=look.title;
            Border(p,half,90,7,6,width,180);
            var hover=Border(p,half,90,7,198,width,180);
            var gilt=Border(p,half,90,216,2,width+8,188);
            var button=Click(cell,()=>Pick(index));
            button.transition=Selectable.Transition.None;
            var focus=row.focus=cell.gameObject.AddComponent<BagShelfFocus>();
            focus.room=this;focus.row=line;

            var info=FitInfo.For(look.id);
            float zoom=Mathf.Min(160/info.width,112/info.folded);
            var bust=Area(p,"Portrait",half,130,0,0);
            bust.localScale=Vector3.one*zoom;
            // The atlas uses a 48-unit compass. Keep its seam and all pins on one uniform scale.
            if(info.tile>=0){
                float factor=48/info.badgeSize;
                bool single=info.tile==35;
                bool extra=info.tile>=27&&!single;
                int tile=single?0:extra?info.tile-27:info.tile;
                int across=single?1:extra?4:6, down=single?1:extra?2:5;
                var atlas=single?Resources.Load<Texture2D>(BagLook.Path+"bern_portrait"):
                    extra?Resources.Load<Texture2D>(BagLook.Path+"portraitsExtra"):thumbs;
                var picture=Texture(bust,atlas,0,-45*factor,122*factor,96*factor);
                picture.uvRect=new Rect((tile%across)/(float)across,1-(tile/across+1)/(float)down,1f/across,1f/down);
                Texture(bust,compass,(info.badgeX-61)*factor,(info.badgeY-93)*factor,48,48);
            }else Engrave(bust,Mark.Pack,0,-165,190);
            row.pendants=new Image[look.pins.Length];
            for(int k=0;k<look.pins.Length;k++){
                Vector2 home=look.pins[k];
                if(home.y>585)home.y-=TalkingBag.FoldTravel;
                float dx=0,dy=0;
                if(info.tile>=27){
                    float factor=48/info.badgeSize;
                    dx=(info.badgeX-61)*factor-2;
                    dy=(info.badgeY-93)*factor-.4f;
                }
                var charm=row.pendants[k]=Ink(bust,home.x-238+dx,home.y-290+dy,0,0,"FFFFFF");
                charm.name="Pendant";charm.enabled=false;
            }
            row.name=Label(p,look.title,half,156,width-17,34,22,"F2E2CA",true);
            row.name.enableAutoSizing=true;
            var badge=Border(p,width-22.5f,27,462,12,27,34);
            var ray=Trim(p,BagTrim.Style.Flare,half,2,50,13,"FFDA87");
            var point=Engrave(p,Mark.Star,half,2,13,"FFF0B8");
            focus.Bind(hover,gilt,bust,badge,ray,point);
            return row;
        }
    }
}
