using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class RunMap
    {
        internal Vector2 NextMark(RectTransform page)
        {
            Vector3 p=page.InverseTransformPoint(rectTransform.TransformPoint(Point(selected)));
            return new Vector2(960+p.x,540-p.y);
        }
    }

    public sealed partial class RunSession
    {
        StoryAir bloodPrint;
        StoryForeground pointing;
        int bloodFloor,seenBlood;
        float bloodTime;
        Vector2 bloodAt;

        void ClearPrint()
        {
            bloodFloor=0;
            if(bloodPrint)bloodPrint.gameObject.SetActive(false);
            if(pointing)pointing.gameObject.SetActive(false);
        }

        // 11층에선 지도에 한 방울이 떨어진다. 15층을 고를 때는 손이 먼저 움직인다.
        // 기존 핀의 월드 좌표를 따른다. 지도를 만지거나 다음 방으로 넘어가면 즉시 비켜 준다.
        void BloodOnRoad()
        {
            var next=routes?routes.Selected:null;
            if(Route!="map" || !dialogue || Reading || !story.Hunt || Root.reduceMotion ||
               next==null || next.Floor is not (11 or 15) || !routes.ReadingPath || !map.CanSelect(next) ||
               Root.CapturesGameInput || Root.Dragging || ui.tooltip && ui.tooltip.panel.gameObject.activeInHierarchy){
                if(bloodFloor!=0)ClearPrint();
                return;
            }
            int floor=next.Floor;
            if(bloodFloor!=0 && bloodFloor!=floor)ClearPrint();
            if(bloodFloor==0){
                if(seenBlood>=floor || !story.Read(floor==11?10:14))return;
                if(!bloodPrint){
                    bloodPrint=Instantiate(dialogue.air,Page.transform,false);
                    bloodPrint.name="Speck on parchment";
                    bloodPrint.raycastTarget=false;
                    UiWidget.Place(bloodPrint.rectTransform,new Rect(0,0,1920,1080));
                }
                bloodPrint.gameObject.SetActive(true);
                bloodPrint.transform.SetAsLastSibling();
                bloodAt=routes.NextMark(bloodPrint.rectTransform);
                if(floor==11){
                    bloodAt+=new Vector2(bloodAt.x>665?-86:86,-97);
                }else{
                    if(!pointing){
                        pointing=Instantiate(dialogue.jaws,Page.transform,false);
                        pointing.name="Involuntary gesture";
                        pointing.raycastTarget=false;
                        UiWidget.Place(pointing.rectTransform,new Rect(0,0,1920,1080));
                    }
                    pointing.gameObject.SetActive(true);
                    pointing.transform.SetAsLastSibling();
                }
                seenBlood=bloodFloor=floor;
                bloodTime=0;
            }
            float before=bloodTime;
            bloodTime+=Min(.075f,Time.unscaledDeltaTime);
            bool last=floor==15,grip=story.Gripped;
            bloodPrint.Fingerprint(bloodAt,bloodTime,last,grip);
            if(last){
                if(bloodTime<2.42f)pointing.PointAhead(bloodAt,bloodTime,grip);
                else if(pointing.gameObject.activeSelf)pointing.gameObject.SetActive(false);
                Brush(.193f,"Leaf",.18f);
                if(!grip){
                    Brush(.79f,"Tap0",.34f);
                    Brush(1.09f,"Tap1",.38f);
                }
                Brush(grip?.79f:1.415f,grip?"HuntSet":"Tap2",.42f);
                Brush(grip?1.08f:1.52f,"HuntDrop",.36f);
            }else{
                Brush(.43f,"HuntDrop",.52f);
                Brush(.732f,"HuntDrop",.23f);
            }
            if(bloodTime>=(last?4.43f:2.95f))ClearPrint();

            void Brush(float at,string clip,float level)
            {
                if(before<at && bloodTime>=at)Root.PlayAccent(Resources.Load<AudioClip>("GameLab/StoryMix/"+clip),level);
            }
        }
    }

    public sealed partial class StoryForeground
    {
        Vector2 pin;
        bool onePress;
        internal void PointAhead(Vector2 dot,float t,bool grip)
        {
            pin=dot;
            onePress=grip;
            Show("predMapPoint",t,false);
        }

        void FingerOnMap(VertexHelper v,Rect uv,float t)
        {
            float enter=1-Ease(t,.08f,.747f),pull=Ease(t,1.911f,2.414f);
            float hold=onePress?Ease(t,.712f,.79f):0;
            float rap=onePress?0:Pulse(t,.79f,.073f)+Pulse(t,1.09f,.074f)+Ease(t,1.323f,1.415f);
            float touch=(hold+rap)*(1-Ease(t,1.876f,1.99f));
            float drag=StoryAir.InkDrag(t,onePress);
            float lift=1-touch;
            float twitch=Sin(t*32)*Sin(t*17)*(1.6f+3*lift);
            var p=pin+new Vector2(262-201*drag+445*enter+268*pull+twitch,-112+86*drag+682*enter+633*pull-35*lift+.43f*twitch);
            float width=1210+lift*38+66*pull;
            Joint(v,uv,p.x,p.y,width,941f/1672,.179f,.162f,
                28+4*lift+2.8f*drag+7*pull+5*enter,new Color(.88f,.84f,.81f,1),lift*33);
        }
    }

    public sealed partial class StoryAir
    {
        Vector2 paper;
        bool pathEnd,gripMark;

        internal void Fingerprint(Vector2 p,float t,bool last,bool grip)
        {
            paper=p;
            pathEnd=last;
            gripMark=grip;
            key="predMapInk";
            time=t;
            reduced=false;
            SetVerticesDirty();
        }

        internal static float InkDrag(float t,bool grip)=>Ease((t-(grip?.97f:1.43f))/(grip?.89f:.424f));

        void BloodyRoad(VertexHelper v)
        {
            float fade=1-Ease((time-(pathEnd?3.46f:2.13f))/.80f);
            if(fade<=0)return;
            Color venous=new(.285f,.004f,.016f,.97f*fade);
            Color edge=new(.56f,.021f,.026f,.86f*fade);
            float dt=time-(pathEnd?.79f:.43f);
            Vector2 a=paper+(pathEnd?new Vector2(262,-112):Vector2.zero);
            if(dt<0){
                if(pathEnd || dt<-.19f)return;
                float u=1+dt/.19f;
                var mid=a+new Vector2(27,-213)*(1-u*u);
                var tail=mid+new Vector2(4,-37)*u;
                Segment(v,mid,tail,7,.2f,venous,edge);
                InkSpot(v,mid,8.4f,9+u*4,venous);
                InkSpot(v,mid+new Vector2(-3,-4),1.55f,3,new Color(1,.7f,.49f,.88f));
                return;
            }
            // 젖은 부분이 먼저 빛나고 종이가 먹은 둘레부터 어두워진다.
            float expand=Ease(dt/.067f);
            float soak=Ease(dt/1.33f);
            float r=pathEnd?14.6f:16.7f;
            r*=(.45f+.55f*expand)*(1+.18f*soak);
            Color wash=new(.50f,.037f,.014f,.25f*fade);
            InkSpot(v,a,r*(1.08f+soak*.12f),r*(.94f+.09f*soak),wash);
            for(int i=0;i<27;i++){
                float theta=6.28f*Seed(i+26);
                Vector2 d=new Vector2(Cos(theta),.86f*Sin(theta));
                float drop=Seed(i+112);
                float magnitude=(2.7f*(1-drop)+1.3f)*expand;
                var b=a+d*(r*(.94f+.16f*soak)+drop*drop*31*Ease(dt*7.5f));
                InkSpot(v,b,magnitude*1.39f,magnitude*1.23f,wash);
                InkSpot(v,b,magnitude,magnitude*.91f,i%3==0?edge:venous);
            }
            InkSpot(v,a,r,r*(.86f+.66f*(1-expand)),venous);
            InkSpot(v,a+new Vector2(1,-1),r*.83f,r*.72f,edge);
            InkSpot(v,a+new Vector2(2,-1),r*.70f,r*.58f,venous);
            Color shine=new(1,.82f,.65f,(.92f-.69f*soak)*fade);
            if(dt>.03f){
                var glint=a+new Vector2(-.38f*r,-.39f*r);
                InkSpot(v,glint,3.3f,1.62f,shine);
                InkSpot(v,glint+new Vector2(-3.61f,2.23f),1.04f,1.46f,shine);
            }
            if(!pathEnd){
                if(dt>.302f){
                    var after=a+new Vector2(-41,27);
                    float bead=6.7f*Ease((dt-.302f)/.09f);
                    InkSpot(v,after,bead*1.15f,bead,wash);
                    InkSpot(v,after,bead,bead*.87f,venous);
                    InkSpot(v,after+new Vector2(-2,-2),bead*.22f,bead*.15f,shine);
                }
                return;
            }
            float drag=InkDrag(time,gripMark);
            if(drag<=0)return;
            Vector2 along=new(-201,86),across=new(-.38f,-.92f);
            // 장갑의 거친 결을 따라 자국 끝이 갈라진다.
            for(int n=0;n<15;n++){
                float m=(n-7)/7f;
                float radius=(1-Abs(m))*.61f+.52f;
                Color start=n%3==0?edge:venous;
                Color end=start;
                end.a*=.55f+Seed(72+n)*.3f;
                var first=a+across*(m*13);
                float fraction=Min(drag,.70f+.31f*Seed(59+n)+radius*.061f);
                var tip=first+along*fraction+across*(Seed(n+43)*4-1);
                Segment(v,first,tip,radius*1.45f,radius*.75f,start,end);
            }
            InkSpot(v,a+along*drag,10,7,edge);
        }
    }
}
