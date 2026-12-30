using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class BattleItemCue
    {
        void Swing(float t,ref float turn,ref float scale,ref Vector2 offset)
        {
            float hit=ContactAt;
            float draw=Beat(t,hit*.56f,hit*.56f,hit*.42f);
            float cut=Beat(t,hit,hit*.47f,Heavy?.29f:.242f);
            float follow=Beat(t,hit+.253f,.14f,.18f);
            if(Dagger){
                offset+=pitch*edge.normalized*(.35f*cut-.16f*draw-.03f*follow);
                turn=.33f*windup*draw;
            }else{
                turn=windup*draw+strike*(cut-.128f*follow);
                if(Heavy){
                    turn+=windup*(.43f*draw+.38f*Beat(t,hit+.073f,.072f,.108f));
                    offset.y+=pitch*(.142f*draw-.086f*cut);
                }
            }
            scale+=.096f*cut-.056f*draw-.023f*follow;
            offset+=grip-Rotate(grip,turn)*scale;
        }

        void Strike(VertexHelper vh,float t)
        {
            float age=t-ContactAt;
            var tr=source.icon.rectTransform;
            Vector2 tip=rectTransform.InverseTransformPoint(tr.TransformPoint(localEdge));
            Vector2 hand=rectTransform.InverseTransformPoint(tr.TransformPoint(localGrip));
            var dir=(tip-hand).normalized;
            float hit=Beat(age,0,.091f,.164f);
            if(Dagger){
                for(int j=-1;j<=1;j++){
                    var p=tip+Vector2.Perpendicular(dir)*(pitch*.089f*j);
                    Ray(vh,p,p-dir*(pitch*(1.32f-.58f*Abs(j))),pitch*(j==0?.078f:.029f),tint,hit);
                }
                Star(vh,tip,.43f*pitch,tint,hit,14);
                return;
            }
            var axis=Atan2(dir.x,dir.y)*Rad2Deg;
            var drag=Peak(-.193f,-.03f,.11f,age);
            float reach=Vector2.Distance(tip,hand);
            for(int i=0;i<3;i++)
                Arc(vh,hand,reach*(1-.067f*i),axis+(strike-windup)*(.83f-.19f*i),axis,1,pitch*(i==0?.115f:.034f),gold,drag);
            if(age<0){Halo(vh,tip,.52f*pitch,gold,drag*.53f);return;}
            if(!latched){latched=true;impactPoint=tip;}
            float r=pitch*(.08f+.92f*(1-Pow(1-Clamp01(age/.285f),3)));
            float strength=1-Step(.018f,.297f,age);
            for(int j=0;j<3;j++)
                Arc(vh,impactPoint,r,j*120+8,j*120+129,.65f,.128f*pitch,gold,strength);
            Glint(vh,impactPoint,pitch*.55f,tint,hit);
            Halo(vh,impactPoint,pitch*.86f,gold,hit*.69f);
            Sparks(vh,impactPoint,age,0,262,1.18f);
        }
        Vector2 impactPoint;
        bool latched;

        // 투사체가 지난 빈칸의 잔광
        void Trail(VertexHelper vh,float t,Vector2 normal)
        {
            if(t<Launch || travel<=0 || stride<=0)return;
            for(int i=1;i*stride<travel;i++){
                if((openMask&(1<<i))==0)continue;
                float age=t-Launch-flightTime*(i*stride/travel);
                float pop=Peak(-.025f,.026f,.273f,age);
                if(pop<=0)continue;
                var c=ShotPoint(i*stride);
                var direction=ShotDirection(i*stride);
                normal=Vector2.Perpendicular(direction);
                Color light=passageTime>0 && t-age>passageTime?GateTint:bow?gold:new Color32(134,211,255,255);
                for(int sign=-1;sign<=1;sign+=2){
                    var start=c+normal*(sign*pitch*(.072f+.182f*Step(0,.22f,age)));
                    Ray(vh,start,start-direction*pitch*.28f,pitch*.041f,light,pop);
                }
                Star(vh,c,pitch*.15f,light,pop,18);
            }
        }

        void Gate(VertexHelper vh,float age,Color ink,float strength)
        {
            if(age>.35f)return;
            float r=pitch*(.2f+.29f*Step(0,.21f,age));
            var up=Vector2.up*r;
            var side=Vector2.right*r;
            if(passage==ItemLinks.Passage.Burn){
                Sparks(vh,gateCenter,age,0,96,.89f);
                return;
            }
            for(int j=-1;j<=1;j+=2){
                var at=gateCenter+side*j;
                if(passage==ItemLinks.Passage.Stagger){
                    Ray(vh,at,at+side*j*.57f+up*.58f,.07f*pitch,ink,strength);
                    Ray(vh,at,at+side*j*.57f-up*.58f,.07f*pitch,ink,strength);
                }else for(int i=0;i<2;i++){
                    var p=gateCenter-up*(i-.17f);
                    Ray(vh,p,p+side*j*.53f+up*.54f,.063f*pitch,ink,strength);
                }
            }
        }

        // 분노 소모와 여운 이전은 실제로 소모한 횟수만큼
        int consumedEcho,spentRage;
        void Charges(VertexHelper vh,float t)
        {
            int count=Clamp(Max(consumedEcho,spentRage),0,3);
            if(count==0)return;
            Color ink=consumedEcho>0?new Color32(179,155,255,255):new Color32(255,110,45,255);
            var normal=Vector2.right;
            Vector2 focus=gesture==Gesture.Blade?(Vector2)rectTransform.InverseTransformPoint(source.icon.rectTransform.TransformPoint(localEdge)):center;
            for(int i=0;i<count;i++){
                float t0=i*.03f;
                float u=Step(t0,ContactAt,t);
                var start=center+pitch*(normal*.34f*(i-(count-1)*.5f)+Vector2.up*.4f);
                float pulse=Peak(t0,.101f,ContactAt+.094f,t);
                var point=Bend(start,focus,normal*(pitch*.163f*(i-1)),u);
                Halo(vh,point,pitch*.267f,ink,.84f*pulse);
                Star(vh,point,pitch*.15f,ink,pulse,16);
            }
        }

        void Echo(VertexHelper vh,Vector2 at,float t)
        {
            for(int i=0;i<(Id==11008?2:1);i++){
                float age=t-.202f-.137f*i;
                float pulse=Peak(0,.065f,.383f,age);
                if(pulse<=0)continue;
                Color ink=i==0?tint:new Color32(182,171,255,255);
                var r=(.1f+.75f*Step(0,.375f,age))*pitch;
                for(int j=0;j<2;j++)
                    Arc(vh,at,r,180*j+42,180*j+225,.64f,.078f*pitch,ink,pulse);
            }
        }
        void Seal(VertexHelper vh,Vector2 at,float t)
        {
            for(int i=0;i<3;i++){
                float age=t-.154f-.065f*i;
                float f=Peak(0,.12f,.37f,age);
                var p=at+Vector2.down*(pitch*(Step(0,.38f,age)*.35f+.15f*i));
                for(int j=-1;j<=1;j+=2)
                    Ray(vh,p,p+new Vector2(.35f*j,.18f)*pitch,pitch*.059f,tint,f);
            }
        }

        void Ward(VertexHelper vh,Vector2 at,float t)
        {
            float power=Peak(.074f,.182f,.439f,t);
            float r=Clamp(artSize.x*.5f,pitch*.4f,pitch*.99f);
            for(int i=0;i<4;i++){
                float u=Step(.066f,.177f,t);
                float a=i*90f;
                var p=at+Axis(a)*r*(1.3f-.36f*u);
                for(int j=-1;j<=1;j+=2)
                    Ray(vh,p,p+Axis(a+j*49)*pitch*.181f,pitch*.059f,tint,power);
            }
        }

        void Restore(VertexHelper vh,float t)
        {
            if(family is not (Family.Heal or Family.Mana))return;
            for(int i=-1;i<=1;i++){
                float age=t-.202f-.103f*Abs(i);
                float strength=Peak(0,.13f,.441f,age);
                if(strength<=0)continue;
                var axis=Vector2.up*pitch*.139f;
                var side=Vector2.right*pitch*.105f;
                var p=center+pitch*new Vector2(i*.29f,.05f+.7f*Step(0,.446f,age));
                Halo(vh,p,.24f*pitch,tint,strength*.66f);
                for(int sign=-1;sign<=1;sign+=2){
                    if(family==Family.Heal){
                        Ray(vh,p,p+sign*axis,.053f*pitch,tint,strength);
                        Ray(vh,p,p+sign*side,.053f*pitch,tint,strength);
                    }else{
                        Ray(vh,p+sign*axis,p+side,.04f*pitch,tint,strength);
                        Ray(vh,p+sign*axis,p-side,.04f*pitch,tint,strength);
                    }
                }
            }
        }
    }
}
