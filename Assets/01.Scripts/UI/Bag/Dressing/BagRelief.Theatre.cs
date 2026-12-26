using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class BagRelief
    {
        // 무대의 전구는 고정하고, 지붕과 조명은 실제 경첩에서 빛을 낸다.
        static readonly Vector2[] Footlights = {
            new(342,282),new(407,277),new(476,276),new(548,276),new(617,278),new(680,282)
        };
        Vector2 roofLeft, roofRight, lanternLeft, lanternRight, crescent;
        Vector2 lastCrescent;
        float crescentDepth;

        void TrackTheatre(Hinge h, Matrix4x4 m)
        {
            switch(h.kind){
                case 91:
                    var roof=WindowAt(m,h.index==0?-50:50,-271);
                    if(h.index==0)roofLeft=roof;else roofRight=roof;
                    break;
                case 92:
                    var lamp=WindowAt(m,0,-32);
                    if(h.index==0)lanternLeft=lamp;else lanternRight=lamp;
                    break;
                case 94:
                    crescent=new Vector2(m.m03,-m.m13);
                    crescentDepth=m.m23;
                    break;
            }
        }

        void TheatreLights()
        {
            float glow=.28f+.72f*beam;
            for(int i=0;i<Footlights.Length;i++){
                Vector2 v=Footlights[i];
                float power=glow*(.61f+.18f*Sin(t*5+i));
                mist.Dot(v.x,v.y,55,33,25,Honey,power);
                mist.Dot(v.x,v.y-15,55,15,29,Gold,power*.48f);
                mist.Star(v.x,v.y,56,6+3*Sin(t*4+i),t*.51f,Peach,.46f*power);
            }
            for(int i=0;i<2;i++){
                var hinge=i==0?roofLeft:roofRight;
                mist.Star(hinge.x,hinge.y,54,9,t*.71f,Gold,.44f+.36f*Sin(4*t+i));
                var lamp=i==0?lanternLeft:lanternRight;
                if(lamp.y<760)continue;
                float aim=(i==0?1:-1)*(.135f*Sin(t*2.4f+i)-.04f+.15f*f[6]);
                float power=Smooth(p,.14f,.56f);
                mist.Dot(lamp.x,lamp.y,54,66,39,Honey,.84f*power);
                mist.Dot(lamp.x+Sin(aim)*160,lamp.y-148,51,43,217,Gold,.22f*power,aim);
                mist.Star(lamp.x,lamp.y,56,13+4*Sin(6*t+i),t*.55f,Pearl,.73f*power);
            }
            if(crescentDepth>0){
                float strength=f[12]*(.58f+.13f*Sin(t*4));
                mist.Dot(crescent.x,crescent.y,crescentDepth+1,61,61,Gold,.52f*strength);
                mist.Star(crescent.x+14,crescent.y-2,crescentDepth+2,9,t*.45f,Turquoise,strength);
                if(f[13]>.001f){
                    Vector2 heading=(lastCrescent-crescent).normalized;
                    for(int i=0;i<14;i++){
                        float u=Repeat(t*1.2f+i/14f,1);
                        Vector2 tail=crescent+heading*(u*71)+new Vector2(u*21*Sin(i*41.7f),u*38);
                        mist.Star(tail.x,tail.y,92,2+3*Abs(Sin(i*14.82f)),i+t,Gold,(1-u)*.78f*f[13]);
                    }
                }
                lastCrescent=crescent;
            }
        }
    }
}
