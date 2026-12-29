using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 원형 장식과 네 귀퉁이 고정. 연계 수에 따라 본문만 확장.
    public sealed class BattleItemTip : MaskableGraphic
    {
        const float BodyTop=158f;
        [SerializeField] Texture2D leather;
        [SerializeField] BattleItemMarks marks;
        [SerializeField] Image itemIcon, crystal;
        [SerializeField] TMP_Text title, rule, cost, caption;
        [SerializeField] RectTransform divider;
        [SerializeField] TMP_Text[] firstPair;
        public override Texture mainTexture => leather ? leather : Texture2D.whiteTexture;

        static readonly Color32 Cream=new(255,239,211,255), Gold=new(238,195,122,255),
            Mint=new(134,218,209,255), Quiet=new(215,201,183,255), Loss=new(255,169,134,255);
        readonly List<TMP_Text> labels=new();
        readonly List<Image> badges=new();
        readonly List<float> highlights=new();
        int used, icons;
        float y;

        internal TMP_Text Caption=>caption;
        internal TMP_Text Title => title;
        internal TMP_Text Rule => rule;
        internal Image Icon => itemIcon;

        RawImage rolled;
        // 가방에서 그린 두 눈을 그대로 쓴다. 회전한 배치도 설명창에서는 빨강을 왼쪽에 둔다.
        internal void ShowDice(Texture pair)
        {
            if(!pair){
                if(rolled){
                    rolled.enabled=false;
                    rolled.texture=null;
                    itemIcon.enabled=true;
                }
                return;
            }
            if(!rolled){
                var obj=new GameObject("주사위 눈",typeof(RectTransform),typeof(CanvasRenderer),typeof(RawImage));
                rolled=obj.GetComponent<RawImage>();
                rolled.raycastTarget=false;
                var tr=rolled.rectTransform;
                var src=itemIcon.rectTransform;
                tr.SetParent(src.parent,false);
                tr.SetSiblingIndex(src.GetSiblingIndex()+1);
                tr.anchorMin=tr.anchorMax=src.anchorMin;
                tr.pivot=Vector2.one*.5f;
                float w=Mathf.Min(src.rect.width,2*src.rect.height);
                tr.sizeDelta=new Vector2(w,w*.5f);
                tr.position=src.TransformPoint(src.rect.center);
            }
            itemIcon.enabled=false;
            rolled.texture=pair;
            rolled.enabled=true;
        }

        internal void PassageRules(string[] weapons = null)
        {
            Distance("1칸 앞","2턴 동안 화상 피해 2씩",weapons?[0]);
            Distance("2칸 앞","그로기 +2",weapons?[1]);
            Distance("3칸 이상 앞","1턴 동안 적 공격력 -3",weapons?[2]);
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
            var half=panel.rect.size*.5f;
            panel.localPosition=CursorPosition(area.rect,point,half);
        }

        // 전투 중에는 가방 칸과 화살 경로를 비워 둔다. 마우스와 키보드 모두 같은 위치를 쓴다.
        internal void PlaceBesideBag(RectTransform grid, RectTransform speech, RectTransform reward = null,
            RectTransform mana = null)
        {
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


        internal void Begin(BagEntry item,BagItem instance,int mana=-1,bool limit=false,bool beforeBattle=false)
        {
            if (labels.Count==0 && firstPair!=null) labels.AddRange(firstPair);
            used=icons=0;
            highlights.Clear();
            y=BodyTop;
            var data=instance.Record;
            marks.Show(data);
            if(rolled && (beforeBattle || data.id!=11034))ShowDice(null);
            itemIcon.sprite=item.icon;
            itemIcon.preserveAspect=true;
            itemIcon.material=item.effect;
            title.text=data.displayName+(instance.Enhancement>0?$"  +{instance.Enhancement}":"");
            float titleWidth=data.category==ItemCategory.Gem?141:mana<0?272:184;
            UiWidget.Place(title.rectTransform,new Rect(145,20,titleWidth,36));
            rule.text=ItemText.Rule(instance);
            cost.gameObject.SetActive(mana>=0);
            crystal.gameObject.SetActive(mana>0);
            cost.text=beforeBattle && data.id==11034 ? "마나 1~3" : limit?$"필요 {mana}":mana>0?$"마나 {mana}":"무료";
            cost.color=Mint;
        }

        void Text(string value,float x,float width,float top,float height,Color color,float size,bool bold,bool right)
        {
            if (string.IsNullOrEmpty(value)) return;
            if (used==labels.Count)
            {
                var copy=Instantiate(caption,rectTransform,false);
                copy.name="Value "+used;
                copy.gameObject.SetActive(true);
                labels.Add(copy);
            }
            var t=labels[used++];
            t.enabled=true;
            t.text=value;
            t.fontStyle=bold?FontStyles.Bold:FontStyles.Normal;
            t.alignment=right?TextAlignmentOptions.MidlineRight:TextAlignmentOptions.MidlineLeft;
            t.fontSizeMax=t.fontSize=size;
            t.color=color;
            UiWidget.Place(t.rectTransform,new Rect(x,top,width,height));
        }

        internal void Row(string name,string value="",Sprite badge=null,bool linked=false)
        {
            float left=32;
            if(badge)
            {
                if(icons==badges.Count)
                {
                    var image=Instantiate(itemIcon,rectTransform,false);
                    image.name="Link "+icons;
                    badges.Add(image);
                }
                var mark=badges[icons++];
                mark.enabled=true;
                mark.material=null;
                mark.sprite=badge;
                UiWidget.Place(mark.rectTransform,new Rect(30,y+3,27,27));
                left=65;
            }
            Text(name,left,(string.IsNullOrEmpty(value)?416:230)-left,y,34,badge?Cream:Quiet,18,false,false);
            Text(value,233,183,y,34,linked?Mint:Quiet,18,false,true);
            y+=34;
        }

        internal void Distance(string label,string value,string weapon)
        {
            bool active=!string.IsNullOrEmpty(weapon);
            if(active)highlights.Add(y);
            Text(label,32,106,y,34,active?Mint:Quiet,18,active,false);
            Text(weapon,142,104,y,34,Cream,16.5f,false,false);
            Text(value,active?249:148,active?167:268,y,34,active?Mint:Cream,18,active,true);
            y+=34;
        }

        void ClearUnused()
        {
            for(int i=used;i<labels.Count;i++)labels[i].enabled=false;
            for(int i=icons;i<badges.Count;i++)badges[i].enabled=false;
        }

        internal void FinishBody()
        {
            ClearUnused();
            divider.gameObject.SetActive(false);
            rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,y+20);
            SetVerticesDirty();
        }

        internal void End(string label,string value="",bool warning=false,bool note=false)
        {
            ClearUnused();
            bool rows=y>BodyTop;
            divider.gameObject.SetActive(rows);
            if(rows)UiWidget.Place(divider,new Rect(29,y+3,390,1));
            y+=rows?7:0;
            Text(label,32,string.IsNullOrEmpty(value)?384:211,y,34,warning?Loss:Gold,note?16.5f:20,!note,false);
            Text(value,245,171,y,34,warning?Loss:Cream,21,true,true);
            rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,y+(note?46:53));
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if(!leather)return;
            var r=rectTransform.rect;
            float w=r.width,h=r.height;
            float tw=leather.width,th=leather.height;
            // ChestnutInset 원화의 픽셀 좌표 기준
            void Slice(float x,float y,float end,float bottom,float u,float v,float u2,float v2,Color32 tint)
            {
                int n=mesh.currentVertCount;
                void Vertex(float a,float b,float s,float t) => mesh.AddVert(
                    new Vector3(r.xMin+a,r.yMax-b),tint,new Vector2(s/tw,1-t/th));
                Vertex(x,y,u,v); Vertex(x,bottom,u,v2);
                Vertex(end,bottom,u2,v2); Vertex(end,y,u2,v);
                mesh.AddTriangle(n,n+1,n+2); mesh.AddTriangle(n,n+2,n+3);
            }
            for(int i=9;i>=0;i--)
                Slice(3-i,6-i,w-3+i,h+i,310,76,312,78,new Color32(0,0,0,(byte)((11-i)*4)));
            Slice(8,8,w-8,h-8,304,55,306,57,new Color32(46,36,41,255));
            void Patch(float x,float top,float end,float bottom,float u,float v,float u2,float v2) =>
                Slice(x,top,end,bottom,u,v,u2,v2,Color.white);
            void Strip(float top,float bottom,float v,float v2)
            {
                Patch(0,top,28,bottom,0,v,132,v2);
                Patch(28,top,w-28,bottom,132,v,1404,v2);
                Patch(w-28,top,w,bottom,1404,v,1536,v2);
            }

            // 왼쪽 원형 틀과 명찰은 각각 고정 폭
            Patch(0,0,24,100,0,0,128,440);
            Patch(24,0,31,100,128,0,248,440);
            Patch(31,0,129,100,248,0,664,440);
            Patch(129,0,w-28,100,664,0,1404,440);
            Patch(w-28,0,w,100,1404,0,1536,440);
            Patch(0,100,24,139,0,440,128,531);
            Patch(24,100,29,139,128,440,270,531);
            Patch(29,100,131,139,270,440,642,531);
            Patch(131,100,w-28,139,642,440,1404,531);
            Patch(w-28,100,w,139,1404,440,1536,531);

            // 구분선과 아래 모서리 사이만 연계 수에 맞춰 확장
            Patch(0,139,28,154,0,531,132,591);
            Patch(28,139,w/2-11,154,132,531,724,591);
            Patch(w/2-11,139,w/2+11,154,724,531,812,591);
            Patch(w/2+11,139,w-28,154,812,531,1404,591);
            Patch(w-28,139,w,154,1404,531,1536,591);
            Strip(154,h-33,591,870);
            Strip(h-33,h,870,1024);
            foreach(float top in highlights)
                Slice(28,top,w-28,top+34,767,560,768,561,new Color32(31,128,138,38));
        }
    }
}
