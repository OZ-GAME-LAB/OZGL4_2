using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    // 손목 원화 왼쪽의 가죽띠를 따라 바느질을 이어 붙인다. 양 끝은 가방 뒤와 소매 아래에 놓인다.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class StoryStrap : MaskableGraphic
    {
        public Texture2D belt;
        Texture2D stitching;
        StoryHands hand;
        public override Texture mainTexture=>stitching ? stitching : belt;
        bool wagon;
        Vector2 start,end,control1,control2;
        float tension;

        internal void Stretch(string shot,float t,float pull,float x,float y,bool still)
        {
            wagon=shot is "wheel" or "freed" or "again";
            if(stitching){stitching=null;SetMaterialDirty();}
            bool show=wagon || shot is "rain" or "outpost";
            if(enabled!=show)enabled=show;
            if(!show)return;
            if(wagon){
                float wind=shot=="freed"?SmoothStep(0,1,still?1:InverseLerp(.23f,.59f,t)):0;
                if(shot=="again" && !still)wind=1-SmoothStep(0,1,InverseLerp(.23f,1.24f,t));
                start=new Vector2(x+151,y-176);
                end=Vector2.Lerp(new Vector2(1261,764),new Vector2(x+39,y-2),wind);
                control1=start+new Vector2(144+15*Sin(8*t),56);
                control2=Vector2.Lerp(new Vector2(1052,806),new Vector2(x+345,y+58),wind);
                if(shot=="freed" && !still){
                    float snap=Sin(wind*PI);
                    end.y-=114*snap;
                    control1.y-=76*snap;
                    control2.y-=162*snap;
                }
                tension=0;
            }else{
                start=new Vector2(x-162,y-253);
                end=new Vector2(74,843);
                float soften=1-pull;
                control1=Vector2.Lerp(start,end,.34f)+new Vector2(-27,247)*soften;
                control2=Vector2.Lerp(start,end,.78f)+new Vector2(35,-57)*soften;
                tension=pull;
            }
            SetVerticesDirty();
        }

        internal void Behind(in StoryHands h,Texture2D art)
        {
            hand=h;
            if(stitching!=art){stitching=art;SetMaterialDirty();}
            enabled=art && h.reach>.002f;
            if(enabled)SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if(stitching && hand.key=="bridgeStrap"){
                hand.loop.Strap(vh,20,18,true,.87f);
                return;
            }
            if(stitching && hand.key=="spool"){StoryForeground.Spool(vh,hand);return;}
            if(stitching && StoryHands.Pocket(hand.key)){hand.Threshold(vh);return;}
            if(stitching){hand.Back(vh);return;}
            if(!belt)return;
            int repeats=wagon?3:7;
            for(int layer=0;layer<2;layer++){
                bool shadow=layer==0;
                for(int i=0;i<=repeats*12;i++){
                    float t=(float)i/(repeats*12),s=1-t;
                    Vector2 p=start*(s*s*s)+3*s*s*t*control1+3*s*t*t*control2+t*t*t*end;
                    Vector2 dir=(s*s*(control1-start)+2*s*t*(control2-control1)+t*t*(end-control2)).normalized;
                    Vector2 normal=new Vector2(-dir.y,dir.x);
                    float width=wagon?Lerp(18,7,t):Lerp(13,26,t);
                    if(shadow){p.y+=9+16*tension*Sin(PI*t);width+=4;}
                    float sample=16+278*PingPong(t*repeats,1);
                    float light=(wagon?.77f:.68f)+.16f*Sin(11*t+.7f);
                    var tint=shadow?new Color(.012f,.009f,.024f,.5f):new Color(light*.67f,light,light);
                    int j=vh.currentVertCount;
                    for(int k=0;k<2;k++){
                        Vector2 a=p+(2*k-1)*width*normal;
                        var uv=new Vector2(sample/1672,1-(640-.041f*sample+103*k)/941f);
                        vh.AddVert(new Vector3(a.x-960,540-a.y),tint,uv);
                    }
                    if(i>0){vh.AddTriangle(j-2,j-1,j);vh.AddTriangle(j,j-1,j+1);}
                }
            }
        }
    }
}
