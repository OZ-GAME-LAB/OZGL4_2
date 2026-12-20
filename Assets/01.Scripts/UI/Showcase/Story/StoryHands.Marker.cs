using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class BagStoryView
    {
        void ShowFlag(ref StoryHands h)
        {
            h.PullKnot();
            foreground.Perform(h,StoryForeground.Layer.Flag,Texture2D.whiteTexture);
            if(h.t<1.64f)clasp.Perform(h,StoryForeground.Layer.Forearm,Glove("longPinch"));
        }
    }

    internal partial struct StoryHands
    {
        internal void PullKnot()
        {
            float tug=Ease(t,.077f,.38f),release=Ease(t,.61f,1.5f);
            float along=.118f+.059f*tug;
            var grip=Stream(along)+new Vector2(21+756*release,13+874*release-46*Sin(PI*release));
            turn=46-8*tug+16*release;
            Pin(1751-83*tug+44*release,69,484,grip);
        }

        // 매듭에서 끝으로 움찔한 힘이 전해진 뒤 바람이 천을 편다.
        internal Vector2 Stream(float u)
        {
            float pull=Ease(t-.343f*u,.083f,.384f);
            float slack=Ease(t-.418f*u,.61f,1.17f);
            float a=2.97f*t-9.51f*u;
            float wind=.71f+.28f*Sin(2.6f*t+u);
            float run=pull-slack;
            float x=620+(757-147*(1-pull)+12*Sin(a*.47f))*u;
            float y=424+(338*(1-pull)+20+16*Sin(t*2.41f))*u*u+u*(34*run-63*slack);
            y+=(1-.64f*run)*Min(1,5*u)*wind*(48*Sin(a)+11*Sin(1.5f*a+.64f));
            return new Vector2(x,y);
        }
    }

    public sealed partial class StoryForeground
    {
        // 가느다란 단과 해진 끝이 같이 접히도록 한 장으로 잇는다.
        static readonly float[] flagRow={-1,-.936f,-.871f,-.478f,-.407f,.532f,.829f,.936f,1};
        static readonly Color32[] flagColor={
            new(48,24,16,255),new(241,159,91,255),new(255,216,151,255),
            new(252,208,147,255),new(239,186,126,255),new(238,187,129,255),
            new(210,153,101,255),new(167,109,69,255),new(55,25,18,255)
        };
        void Marker(VertexHelper v)
        {
            const int n=64;
            float t=hand.t;
            int start=v.currentVertCount;
            int stride=flagRow.Length;
            for(int i=0;i<=n;i++){
                float a=i/(float)n;
                float phase=9.51f*a-2.97f*t;
                float dim=.75f+.162f*Cos(phase-.38f)+.095f*Sin(.61f*phase+.241f);
                float span=(26+14*Sin(PI*Clamp01(a/.76f)))*(1-.46f*Sin(phase+.87f)*Sin(phase+.87f));
                span*=.87f+.13f*Ease(a,0,.12f);
                var middle=hand.Stream(a);
                var track=(hand.Stream(a+.008f)-hand.Stream(a-.008f)).normalized;
                var normal=new Vector2(-track.y,track.x);
                float taper=Ease(a,.81f,.984f);
                for(int row=0;row<stride;row++){
                    float q=flagRow[row];
                    var p=middle+normal*(span*q);
                    p-=track*(taper*(32+68*q+19*Sin(row*2.31f)));
                    Color c=flagColor[row];
                    float brightness=dim+.12f*Sin(phase*1.28f-q*1.47f);
                    c.r*=brightness;c.g*=brightness;c.b*=brightness;
                    v.AddVert(new Vector3(p.x-960,540-p.y),c,Vector2.zero);
                    if(i==0||row==0)continue;
                    int k=start+i*stride+row;
                    v.AddTriangle(k-stride-1,k-stride,k-1);
                    v.AddTriangle(k-1,k-stride,k);
                }
            }
        }
    }
}
