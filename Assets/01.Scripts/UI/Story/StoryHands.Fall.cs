using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal partial struct StoryHands
    {
        // 시선이 기울며 왼손부터 바닥을 짚으려 한다. 검이 미끄러진 뒤의 자세 전환은 충돌 뒤에만 한다.
        internal const float Impact=.535f;
        internal float cant,sink;
        internal bool bracing;
        internal float jolt;
        internal void Tumble(float age)
        {
            float loss=Clamp01(age/Impact);
            float trip=loss*loss;
            float jerk=Beat(age,.123f,.085f);
            float drop=Ease(age,.12f,.51f);
            cant=3.8f+18*trip-1.4f*jerk;
            sink=.014f+.247f*trip;
            jolt=trip;
            bracing=true;

            // 중심이 무너져 가방을 향해 쏠리는 동안 소매는 입에 계속 고정된다.
            Focus(.23f+.66f*trip,new Vector2(1052,511));
            offset+=new Vector2(72*drop,-507*trip);
            turn=-21.3f+cant-3.8f+13*drop;
            var towards=Screen(new Vector2(1212-142*drop-26*jerk,810+15*drop));
            Pin(2198*zoom,1261,607,towards);
            DressCuff();

            float raise=Ease(age,.012f,.281f);
            float fall=Ease(age,.306f,.524f);
            float size=1.02f+.37f*raise+.061f*trip;
            var point=new Vector2(146+206*raise-54*fall,1348-858*raise+473*fall);
            wrist=12+19*raise-24*fall;
            answerUV=new Rect(0,0,562/1672f,1);
            answerBox=new Rect(0,0,562*size,941*size);
            answerBox.center=point-Spin(new Vector2(-19,-317)*size,wrist);
            arrival=raise;
            touchPressure=fall;
        }

        internal void Recover()
        {
            float arrival=Ease(t,.728f,1.794f);
            float stop=1-arrival;
            float ring=Beat(t,1.21f,.207f)*Sin(t*17f);
            cant=-5.43f*stop+.48f*ring;
            sink=.026f*stop;
            offset+=new Vector2(0,29*stop);
        }
    }

    public sealed partial class StoryAir
    {
        // 가방을 향해 넘어질 때만 시야 가장자리부터 닫는다. 글자와 버튼은 같은 위치에 둔다.
        static void HitGround(VertexHelper v,float age)
        {
            float impact=StoryHands.Impact;
            float lost=Ease((age-impact+.137f)/.131f)*(1-Ease((age-impact-.36f)/.932f));
            float pulse=Ease((age-impact+.227f)/.205f)*(1-Ease((age-impact-.49f)/1.31f));
            float flash=Sin(PI*Ease((age-impact+.064f)/.085f));
            if(pulse<.002f)return;
            var dim=new Color(.015f,.008f,.015f,lost);
            if(lost>0)Band(v,0,-540,0,1080,966,dim,dim);
            if(flash>0)Glow(v,-142,-102,1164,708,new Color(1,.64f,.41f,.17f*flash));
            int index=v.currentVertCount;
            for(int i=0;i<=48;i++){
                float angle=i*PI/24;
                var unit=new Vector2(Cos(angle)*1465,Sin(angle)*967);
                float shape=(1-pulse)*.8f+.095f+.04f*Cos(angle*2+1);
                var center=new Vector2(128,17);
                var edge=center+unit;
                var within=center+unit*shape;
                v.AddVert(within,Color.clear,Vector2.zero);
                v.AddVert(edge,new Color(.007f,.003f,.012f,pulse),Vector2.zero);
                if(i>0){
                    int j=index+2*i;
                    v.AddTriangle(j-2,j-1,j);v.AddTriangle(j-1,j,j+1);
                }
            }
        }
    }
}
