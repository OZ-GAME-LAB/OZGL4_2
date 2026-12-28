using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class BattleItemCue
    {
        Vector2 ArtPoint(float x,float y)
        {
            var local=Vector2.Scale(artSize,new Vector2(x,y));
            return rectTransform.InverseTransformPoint(source.icon.rectTransform.TransformPoint(local));
        }

        void SignatureLight(VertexHelper vh,float t)
        {
            if(Id==11034){Tether(vh,t);return;}
            float a=t-ContactAt;
            float load=Peak(-ContactAt,-.05f,.05f,a);
            float hit=Peak(-.079f,.008f,.196f,a);
            float release=Peak(-.012f,.068f,.35f,a);
            float u=1-Pow(1-Clamp01(a/.32f),3);
            Vector2 P(float x,float y)=>ArtPoint(x,y);
            Vector2 V(float x,float y)=>pitch*Rotate(new Vector2(x,y),entry.tilt);
            switch(Id){
                case 11018:
                    var trail=P(0,-.39f);
                    var point=P(0,.43f);
                    var moonInk=signature.face>5?gold:azure;
                    if(signature.face!=3){
                        var glint=Vector2.Lerp(trail,point,Step(0,ContactAt,t));
                        Star(vh,glint,.21f*pitch,moonInk,load,32);
                        Star(vh,point,.19f*pitch,pearl,hit,8);
                    }
                    break;
                case 11019:
                    Vector2 hinge=P(-.2656f,-.168f);
                    Vector2 middle=P(.25f,.25f);
                    float jaw=WeaponMotion.Jaw(t,ContactAt);
                    var edge1=hinge+Rotate(P(-.266f,.468f)-hinge,-jaw);
                    var edge2=hinge+Rotate(P(.451f,-.17f)-hinge,jaw);
                    Ray(vh,edge1,hinge,.048f*pitch,pearl,load+.4f*hit);
                    Ray(vh,edge2,hinge,.048f*pitch,pearl,load+.4f*hit);
                    Star(vh,hinge,.187f*pitch,gold,hit,22);
                    if(signature.cut!=null){
                        var bottle=pocketSeen?pocketPoint:middle;
                        var axis=(bottle-hinge).normalized;
                        Dash(vh,bottle,axis,pitch*.72f,pitch*.052f,pearl,hit);
                        for(int j=-1;j<=1;j+=2){
                            Vector2 dir=Vector2.Perpendicular(axis)*j;
                            Star(vh,bottle+dir*(.44f*pitch*u),pitch*.168f,garnet,release,53*j);
                            Ray(vh,bottle+dir*(.65f*pitch*u),bottle,pitch*.06f,gold,release);
                        }
                    }
                    break;
                case 11020:
                    var claw=P(0,.394f);
                    var root=P(0,-.09f);
                    var reach=(claw-root).normalized;
                    var side=Vector2.Perpendicular(reach);
                    for(int j=-1;j<=1;j+=2){
                        var end=claw+side*(j*pitch*(.26f-.18f*hit))+.196f*reach*pitch;
                        Ray(vh,end,claw-reach*pitch*.29f,pitch*.036f,pearl,load+hit);
                        Ray(vh,end,end-side*j*pitch*.17f,pitch*.06f,tint,hit);
                    }
                    Thread(vh,root,claw,side*(.24f*pitch),.03f,.97f,t,gold,.71f*release,true);
                    break;
                case 11021:
                    var bell=P(0,.29f);
                    for(int i=0;i<2;i++){
                        float age=a-i*.07f;
                        float power=Peak(-.017f,.04f,.286f,age);
                        Arc(vh,bell,pitch*(.27f+.48f*Step(0,.31f,age)),0,360,.52f,.034f*pitch,gold,.78f*power);
                    }
                    Ray(vh,P(0,-.51f),bell,.085f*pitch,pearl,hit);
                    break;
                case 11023:
                    var vent=P(.437f,.39f);
                    var dir1=(vent-center).normalized;
                    float facing=Atan2(dir1.x,dir1.y)*Rad2Deg;
                    for(int k=-1;k<=1;k++){
                        var tip=vent+Dir(facing+k*13)*(pitch*(.18f+.49f*u));
                        Ray(vh,tip,vent,pitch*.064f,k==0?pearl:coal,release);
                    }
                    if(signature.burn>0)Sparks(vh,vent,a,facing,56,.48f+.19f*signature.burn);
                    break;
                case 11024:
                    int choice=signature.stone;
                    for(int i=1;i<=3;i++){
                        var stone=P((i-2)*.183f,.215f);
                        float spark=Beat(a,-.144f+i*.041f,.053f,.085f);
                        bool chosen=i==choice;
                        float power=Max(spark,chosen?Max(hit,release):.18f*hit);
                        Halo(vh,stone,pitch*(chosen?.56f:.32f),StoneInk(i),.85f*power);
                        Star(vh,stone,pitch*(chosen?.31f:.158f),StoneInk(i),power,t*191);
                        if(chosen)Ray(vh,stone+V(0,.52f*u),stone,pitch*.083f,StoneInk(i),release);
                    }
                    break;
                case 11025:
                    if(!signature.firstMeal)break;
                    var pupil=P(0,.064f);
                    for(int i=0;i<4;i++){
                        var start=pupil+Axis((i*90)+t*130)*(.56f*pitch);
                        Ray(vh,Vector2.Lerp(start,pupil,Step(0,ContactAt,t)),start,.047f*pitch,tint,load);
                    }
                    Star(vh,pupil,.33f*pitch,tint,hit,0);
                    break;
                case 11026:
                    if(signature.block<=0)break;
                    var sparkAt=P(0,-.092f);
                    Sparks(vh,sparkAt,a,0,135,.81f);
                    GuardMark(vh,sparkAt+Vector2.up*(pitch*.26f*u),pitch*.36f,coal,release);
                    break;
                case 11027:
                    for(int i=0;i<signature.layers;i++){
                        var post=P((i-1)*.196f,.116f);
                        Star(vh,post,pitch*.21f,azure,Beat(a,-.113f+i*.048f,.082f,.17f),3);
                        Ray(vh,post+V(0,.26f*hit),post,pitch*.07f,azure,hit);
                    }
                    break;
                case 11029:
                    var glass=P(.078f,.082f);
                    for(int i=0;i<3;i++){
                        var rib=Rotate(Axis(30+i*120),entry.tilt);
                        Ray(vh,glass+rib*(.41f*pitch),glass,pitch*.05f,pearl,.68f*load+hit);
                    }
                    if(signature.splinter>0){
                        for(int j=-1;j<=1;j+=2){
                            var end=glass+new Vector2(j,.12f)*pitch*(.21f+.69f*u);
                            Ray(vh,end,glass,pitch*.081f,moon,release);
                            Star(vh,end,.18f*pitch,azure,release,j*21);
                        }
                    }
                    break;
                case 11030:
                    for(int k=-1;k<=1;k++){
                        var tine=P(.089f*k,.416f);
                        Ray(vh,tine,P(.089f*k,.186f),pitch*.031f,coal,load);
                        if(signature.layers>0){
                            var ash=tine+V(.075f*Sin(k*8+a*21),.27f*u*signature.layers);
                            Ray(vh,ash,tine,pitch*.087f,coal,release);
                            Star(vh,ash,pitch*.142f,gold,hit,34);
                        }
                    }
                    break;
                case 11031:
                    for(int i=0;i<signature.layers;i++){
                        var crest=P(i==0?-.201f:.201f,.345f);
                        GuardMark(vh,crest,pitch*.194f,azure,Beat(a,-.144f+.064f*i,.148f,.127f));
                        Ray(vh,P(0,.337f),crest,.097f*pitch,azure,load);
                    }
                    break;
                case 12008:
                    for(int i=0;i<8;i++){
                        var spike=Axis(i*45);
                        var at=center+spike*(pitch*(.52f+.29f*hit));
                        Ray(vh,at,at-spike*(.312f*pitch),pitch*.051f,pearl,Max(load,release));
                    }
                    break;
                case 12010:
                    var plate=P(0,.194f);
                    GuardMark(vh,plate,pitch*.23f,gold,hit);
                    if(signature.layers>0)Sparks(vh,plate,a,0,112,.68f*signature.layers);
                    break;
            }
        }

        void GuardMark(VertexHelper vh,Vector2 p,float r,Color ink,float alpha)
        {
            if(alpha<.02f)return;
            var top=p+Vector2.up*r*.86f;
            var lower=p-Vector2.up*r;
            for(int s=-1;s<=1;s+=2){
                var shoulder=p+new Vector2(s*.78f,.62f)*r;
                var foot=p+new Vector2(s*.59f,-.40f)*r;
                Ray(vh,shoulder,top,.14f*r,ink,alpha);
                Ray(vh,foot,shoulder,.13f*r,ink,alpha);
                Ray(vh,lower,foot,.17f*r,ink,alpha);
            }
            Halo(vh,p,r,ink,.48f*alpha);
        }
    }
}
