using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class BattleItemCue
    {
        // 실제로 맞은 대상만 표시. 연속 피해는 같은 자리에 한 번만
        readonly List<Vector3> contacts=new(3);
        internal void HitPoint(Vector3 world)
        {
            if(!reduced && accepted && !contacts.Contains(world))contacts.Add(world);
        }

        bool worldContact;
        internal void MarkContact() => worldContact = true;

        bool ignited;
        internal void Ignite()
        {
            if(!accepted || entry==null || entry.source.Record.Effect!=EffectKey.Censer)return;
            ignited=true;
            if(clips!=null)At(ContactAt+.025f,clips.fire,.84f);
        }

        void ContactFx(VertexHelper vh,float age)
        {
            if(age<0 || age>.43f || contacts.Count==0)return;
            // 슬롯 경계 감쇠는 가방 안에서만
            window=new Rect(-8192,-8192,16384,16384);
            float flash=1-Step(.012f,.176f,age);
            for(int i=0;i<contacts.Count;i++){
                Vector2 at=rectTransform.InverseTransformPoint(contacts[i]);
                float size=i==0?65:49;
                var light=spellbladeSwing && !ignited && Id!=Gauntlet.Id ? SpellbladeEffects.ContactLight : tint;
                if(gesture==Gesture.Shot && passage!=ItemLinks.Passage.None)light=GateTint;
                if(Id==11007 || Id==11014)light=new Color32(255,136,59,255);
                if(Id==11009 && i>0){
                    var origin=(Vector2)rectTransform.InverseTransformPoint(contacts[0]);
                    var trail=at-origin;
                    var axis=Vector2.Perpendicular(trail.normalized)*Sign(trail.x);
                    float fade=1-Step(.067f,.254f,age);
                    Thread(vh,origin,at,axis*(-.084f*trail.magnitude),.1f+.82f*Step(0,.228f,age),1,age,light,.84f*fade,true);
                }
                if(ignited){
                    float elapsedBurn=age-.105f;
                    float power=Peak(-.03f,.029f,.26f,elapsedBurn);
                    Halo(vh,at,size*.83f,light,power*.63f);
                    for(int k=0;k<9;k++){
                        float u=Clamp01(elapsedBurn/(.19f+.053f*(k%3)));
                        var dir=Axis(18+17*k);
                        var p=at+size*(dir*(1-Pow(1-u,2))*(.39f+.113f*(k%4))+Vector2.up*u*u*.142f);
                        Ray(vh,p,p-dir*size*.31f,3.6f,light,power);
                    }
                }
                // 월드 접점에서 이미 터진 빛은 명패 아래에 다시 그리지 않는다.
                SignatureContact(vh,at,size,age,i);
                if(worldContact && Id!=Gauntlet.Id)continue;
                if(Id==Gauntlet.Id){
                    float u=1-Pow(1-Clamp01(age/.32f),3);
                    float a=1-Step(.052f,.306f,age);
                    for(int j=0;j<4;j++){
                        float start=90*j+u*42;
                        var ink=InfiniteStrike?GauntletEffect.Stone(j):gold;
                        Arc(vh,at,size*(.09f+u*.85f),start,start+108,.78f,5.7f,ink,a);
                        Ray(vh,at+Axis(start)*size*u,at+Axis(start)*size*u*.53f,2,ink,a);
                    }
                }else if(gesture==Gesture.Cast){
                    float r=size*(.14f+.56f*(1-Pow(1-Clamp01(age/.3f),3)));
                    for(int j=0;j<3;j++)
                        Arc(vh,at,r,j*120+age*236,j*120+age*236+112,.74f,6,light,1-Step(.035f,.3f,age));
                }else if(Heavy){
                    float r=size*(.14f+.92f*(1-Pow(1-Clamp01(age/.29f),3)));
                    for(int j=0;j<3;j++)
                        Arc(vh,at-Vector2.up*22,r,j*120+20,j*120+144,.53f,7,light,1-Step(.04f,.29f,age));
                }else if(gesture==Gesture.Shot || Dagger){
                    var v=Axis(22);
                    Ray(vh,at+v*size*.56f,at-v*size,4.5f,light,flash);
                    var n=Vector2.Perpendicular(v);
                    for(int k=-1;k<=1;k+=2)Ray(vh,at,at-v*size*.56f+n*k*size*.134f,2.5f,light,flash);
                }else{
                    float a=Id==11009?19:Id==11007?133:42;
                    var v=Axis(a);
                    var n=Vector2.Perpendicular(v);
                    float u=Step(0,.102f,age);
                    Thread(vh,at-v*size,at+v*size,n*size*.175f,.11f+.64f*u,.71f+.29f*u,age,light,flash,false);
                }
                Halo(vh,at,size*.72f,light,flash*.41f);
                Star(vh,at,size*.44f,light,flash,15);
                for(int k=0;k<8;k++){
                    float u=Clamp01(age/(.205f+.048f*(k%4)));
                    var dir=Axis(137.5f*k+19);
                    var p=at+size*(dir*((1-Pow(1-u,3))*(.35f+.17f*(k%3)))-Vector2.up*.22f*u*u);
                    Ray(vh,p,p-dir*size*(.221f-.17f*u),2.4f,light,1-u);
                }
            }
        }
    }
}
