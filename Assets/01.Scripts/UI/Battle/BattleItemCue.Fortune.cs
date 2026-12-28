using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class BattleItemCue
    {
        // 캐릭터의 기존 명중 이펙트 위에 속성만 짧게 남긴다. 추가 피해나 경직은 만들지 않는다.
        void SignatureContact(VertexHelper vh,Vector2 at,float size,float age,int index)
        {
            float f=1-Step(.012f,.219f,age);
            float u=1-Pow(1-Clamp01(age/.292f),3);
            float ring=Peak(0,.064f,.33f,age);
            Vector2 slash=Axis(37);
            if(signature.wedge!=null && index==0){
                var delay=age-.074f;
                if(delay>0){
                    var p=at+Vector2.up*size*.34f;
                    float v=Step(0,.189f,delay);
                    Arc(vh,p,size*(.29f+.65f*v),0,360,.43f,4.3f,gold,1-v);
                    Ray(vh,at,p+Vector2.up*size*.56f,6,gold,1-v);
                }
            }
            switch(Id){
                case 11018:
                    Dash(vh,at,signature.face>5?Axis(145):slash,size*.65f,3.2f,tint,f);
                    if(signature.face>5)Star(vh,at+slash*(size*u*.54f),size*.148f,gold,ring,31);
                    break;
                case 11019:
                    for(int j=-1;j<=1;j+=2)
                        Dash(vh,at,Axis(90+j*(16+21*u)),size*(signature.cut==null?.52f:.87f),4.2f,tint,f);
                    if(signature.cut!=null)Star(vh,at,size*.35f,garnet,ring,50);
                    break;
                case 11020:
                    var facing=at.x>center.x?1:-1;
                    for(int i=-1;i<=1;i+=2){
                        var hook=at+new Vector2(-.36f*facing,i*(.69f-.53f*u))*size;
                        Ray(vh,hook,hook-Vector2.right*facing*size*.49f,4.28f,tint,f);
                        Ray(vh,hook,hook+new Vector2(.24f*facing,-.25f*i)*size,5.6f,pearl,f);
                    }
                    break;
                case 11021:case 11031:
                    int waves=Id==11031?signature.layers+1:2;
                    for(int i=0;i<waves;i++){
                        float dt=age-.056f*i;
                        if(dt<0)break;
                        float strength=1-Step(.019f,.254f,dt);
                        var p=at-Vector2.up*size*(Id==11031?.40f:.02f);
                        Arc(vh,p,size*(.17f+.72f*Step(0,.217f,dt)),0,360,.391f,4.9f,i==0?gold:tint,strength*.86f);
                    }
                    break;
                case 11023:case 11030:
                    int heat=Id==11023?signature.burn:signature.layers;
                    if(heat==0)return;
                    for(int i=0;i<heat*3;i++){
                        var h=Axis(49+80*Repeat(i*.382f,1));
                        var p=at+(h*u*(.38f+.088f*i)+Vector2.up*.21f*u)*size;
                        Ray(vh,p,p-h*size*.24f,4,coal,ring);
                    }
                    break;
                case 11024:
                    if(signature.stone==0)return;
                    int facets=signature.stone==1?4:signature.stone==2?5:6;
                    for(int j=0;j<facets;j++){
                        var axis=Axis(j*360f/facets+90+u*21);
                        Vector2 center=at+axis*size*(.24f+.37f*u);
                        Dash(vh,center,axis,size*.156f,4,tint,ring);
                    }
                    break;
                case 11025:
                    if(signature.firstMeal)Orbit(vh,at,size*(.57f-.412f*u),360*u,247,5,tint,f);
                    break;
                case 11026:
                    if(signature.block>0)Dash(vh,at,Axis(59),size*.79f,6.5f,coal,f);
                    break;
                case 11027:
                    for(int i=0;i<signature.layers;i++){
                        Vector2 p=at+new Vector2((i-1)*.25f,.25f*u)*size;
                        Ray(vh,p,p-Vector2.up*.58f*size,3.6f,azure,f);
                    }
                    break;
                case 11029:
                    if(signature.splinter>0 && index>0){
                        Vector2 origin=rectTransform.InverseTransformPoint(contacts[0]);
                        var b=Vector2.up*(.21f*(at-origin).magnitude);
                        Thread(vh,origin,at,b,.71f*u,.51f+.49f*u,age,moon,ring*.72f,false);
                        Star(vh,at,size*.23f,pearl,ring,21);
                    }else Star(vh,at,size*.37f,moon,f,36);
                    break;
                case 11034: FortuneBurst(vh,at,size,age,u,f);break;
            }
        }

        void FortuneBurst(VertexHelper vh,Vector2 at,float r,float age,float u,float f)
        {
            int grade=signature.dice.Grade;
            at.y-=ChestOffset;
            if(grade==0) {
                Ray(vh,at,at+Axis(62)*r*.48f,3.5f,tint,f);
                return;
            }
            float ring=Peak(.01f,.064f,.32f,age);
            var band=grade==1?Axis(9):Axis(12+69*u);
            for(int side=-1;side<=1;side+=2){
                var p=at+band*(side*r*(.08f+.65f*u));
                Ray(vh,p,at,r*.103f,side<0?wine:ivoryLight,f);
                Star(vh,p,r*.125f,pearl,f,32);
            }
            if(grade==1) {
                Dash(vh,at,Vector2.up,r*.52f,2.7f,antique,f);
                Arc(vh,at,r*(.19f+.45f*u),75,416,.68f,4,antique,ring);
                return;
            }
            float open=Peak(.012f,.079f,.35f,age);
            float width=r*(.21f+(grade==3?.96f:.64f)*u);
            for(int i=0;i<2;i++){
                float head=129*u+i*180;
                Arc(vh,at,width,head-163,head,.74f,r*.083f,tint,open);
            }
            if(grade<3)return;
            for(int i=0;i<12;i++){
                var v=Axis(30*i+15);
                v.y*=.72f;
                float s=Step(.017f*(i%4),.385f,age);
                var p=at+v*width*(i%2==0?1.11f:.81f)-Vector2.up*(r*.261f*s*s);
                if(i%2==0)Star(vh,p,r*(.096f+.108f*(1-s)),gold,open,32+i*30);
                else Dash(vh,p,v,r*.185f,r*.034f,pearl,open);
            }
            float crown=Peak(.016f,.107f,.394f,age);
            var top=at+Vector2.up*r*(.57f+.49f*u);
            Halo(vh,top,r*.57f,gold,crown*.43f);
            for(int i=-1;i<=1;i++){
                var from=top+new Vector2(i*.17f,-.06f)*r;
                var tip=top+new Vector2(i*.305f,i==0?.29f:.12f)*r;
                Ray(vh,tip,from,r*.089f,gold,crown);
                Star(vh,tip,r*(i==0?.176f:.12f),pearl,crown,10+20*i);
            }
        }
    }
}
