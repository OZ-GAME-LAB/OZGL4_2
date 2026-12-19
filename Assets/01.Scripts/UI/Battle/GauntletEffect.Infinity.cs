using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    internal sealed partial class GauntletEffect
    {
        static readonly Color32[] Lights={H(0xff3437),H(0x409eff),H(0x22eb8b),H(0xffeed1)};
        static readonly Vector2[] Sockets={new(-.072f,.294f),new(-.169f,.20f),new(.026f,.199f),new(-.073f,.113f)};
        readonly Image[] motes=new Image[4];
        readonly Vector2Int[] cells=new Vector2Int[4];
        bool awakening;
        internal static Color Stone(int index)=>Lights[index];
        void SoundAwakening(float t)
        {
            var s=root.style.sounds.items;
            if(s==null)return;
            if(soundStep==0 && t>=.215f){CueSound(s.voidCast,.25f);soundStep++;}
            if(soundStep==1 && t>=.909f){CueSound(s.charm,.19f);soundStep++;}
            if(soundStep==2 && t>=1.371f){CueSound(s.lockBolt,.205f);soundStep++;}
            if(soundStep==3 && t>=1.539f){CueSound(s.bass,.425f);soundStep++;}
            if(soundStep==4 && t>=1.563f){CueSound(s.prayer,.405f);soundStep++;}
            if(soundStep==5 && t>=1.667f){CueSound(s.axeHit,.395f);soundStep++;}
        }

        void PrimeShards(BagItem[] shards,InventoryLibrary art)
        {
            awakening=shards?.Length==4;
            if(!awakening)return;
            for(int i=0;i<4;i++)
            {
                if(!motes[i])
                {
                    var obj=new GameObject("흡수 중인 조각",typeof(RectTransform),typeof(CanvasRenderer));
                    var tr=(RectTransform)obj.transform;
                    tr.SetParent(fxRect.parent,false);
                    tr.SetSiblingIndex(fxRect.GetSiblingIndex());
                    motes[i]=obj.AddComponent<Image>();
                    motes[i].raycastTarget=false;
                    motes[i].preserveAspect=true;
                }
                cells[i]=shards[i].Position;
                var image=motes[i];
                image.sprite=art.Find(shards[i])?.sprite;
                image.enabled=true;
                image.rectTransform.localScale=Vector3.one;
                image.rectTransform.sizeDelta=Vector2.one*grid.Pitch*.78f;
                image.rectTransform.localRotation=Quaternion.identity;
                image.rectTransform.position=grid.CellCenter(cells[i]);
            }
        }

        // 타격 직후 짧게 정지. 네 조각이 원래 칸에서 각 소켓으로 이동
        void Converge(Vector2 center,Vector2 x,Vector2 y,float t,float hit)
        {
            float span=fxRect.InverseTransformVector(grid.transform.TransformVector(Vector3.right*grid.Pitch)).magnitude;
            for(int i=0;i<4;i++)
            {
                var image=motes[i];
                var u=Sockets[i];
                Vector2 to=center+x*u.x+y*u.y;
                var color=Lights[i];
                float start=.29f+i*.17f, land=start+.65f;
                var from=Place(grid.CellCenter(cells[i]));
                var bend=Vector2.Perpendicular(to-from).normalized*span*.52f;
                float q=Seg(t,start,land);
                var p=Vector2.Lerp(from,to,q)+bend*(4*q*(1-q));
                var pulse=Arc(t,start-.126f,start+.17f,land+.08f);
                if(image.enabled)
                {
                    var tr=image.rectTransform;
                    tr.position=fxRect.TransformPoint(p);
                    tr.sizeDelta=Vector2.one*span*(.78f+.1f*pulse-.77f*q);
                    tr.localRotation=Quaternion.Euler(0,0,125*q);
                    if(t>=land)image.enabled=false;
                }
                GlowAt(p,span*.91f,color,.65f*pulse);
                GlowAt(p,span*.27f,white,pulse*.93f);
                float tail=Seg(t,start+.18f,land+.11f);
                ThreadAt(from,to,bend,tail,q,span*.14f,color,pulse);
                ThreadAt(from,to,bend,tail,q,span*.038f,white,pulse);
                float light=Arc(t,land-.06f,land+.03f,land+.29f)+Arc(hit,.065f*i,.22f+i*.065f,1.09f);
                GlowAt(to,span*.52f,color,light);
                StarAt(to,span*.29f*light,32+i*39+hit*26,white,light);
                for(int j=0;j<7;j++)
                {
                    float s=U((t-land+.04f)/(.31f+.24f*Seed(4+j)));
                    float a=Arc(s,0,.15f,1);
                    var dir=D(j*137+i*37);
                    Smear(to+dir*span*s*(.3f+.65f*Seed(j)),dir*span*.133f*a,Vector2.Perpendicular(dir)*1.9f,color,a);
                }
            }

            // 두 고리의 교차점을 손등 금속 문양에 고정
            var hub=center-x*.071f+y*.196f;
            float wake=Arc(hit,-.37f,.13f,1.34f);
            if(wake<=0)return;
            float reach=.096f+.49f*(1-Seg(hit,.18f,1.09f));
            float lead=Seg(hit,-.33f,.84f);
            for(int h=0;h<2;h++)
            {
                Vector2 tip=hub;
                for(int j=0;j<=64;j++)
                {
                    float z=j/64f;
                    float a=(lead-.66f*(1-z))*Mathf.PI*2+h*Mathf.PI;
                    var p=hub+reach*(x*Sn(a)+y*(.43f*Sn(2*a)));
                    var normal=Vector2.Perpendicular(x*Cs(a)+y*(.86f*Cs(2*a))).normalized;
                    Slice(p,normal,span*.068f*(.38f+z),Mix(gold,white,z*z),z*wake,0,j);
                    tip=p;
                }
                StarAt(tip,span*.17f*wake,33+hit*120,cream,wake);
                for(int j=0;j<14;j++)
                {
                    float a=(lead-j*.048f)*Mathf.PI*2+h*Mathf.PI;
                    var p=hub+reach*(x*Sn(a)+y*(.43f*Sn(2*a)));
                    var normal=Vector2.Perpendicular(x*Cs(a)+y*(.86f*Cs(2*a))).normalized;
                    float flare=Sn(j*3.7f+hit*15f)*.5f+.5f;
                    var mote=p+normal*(span*(.054f+.14f*flare)*(h==0?1:-1));
                    StarAt(mote,span*.058f*flare,hit*113,Lights[(j+h)%4],wake*flare);
                }
            }
        }
    }
}
