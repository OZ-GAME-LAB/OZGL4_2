using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class BattleItemCue
    {
        const float Contact=.44f;

        static Color GemColor(EffectKey effect)=>effect switch{
            EffectKey.AdjacentAttackBonus=>new Color32(255,94,57,255),
            EffectKey.RowBlockBonus=>new Color32(76,192,255,255),
            EffectKey.ColumnAttackBonus=>new Color32(67,244,170,255),
            EffectKey.EchoPearl=>new Color32(190,156,255,255),
            EffectKey.TwinRuby=>new Color32(255,92,116,255),
            EffectKey.GamblerDie=>new Color32(255,201,99,255),
            _=>gold
        };

        static float Step(float from,float to,float t)=>Ease(InverseLerp(from,to,t));
        static float Peak(float start,float peak,float end,float t)=>Beat(t,peak,peak-start,end-peak);
        static Vector2 Axis(float angle)=>Dir(90-angle);
        static Vector2 Bend(Vector2 from,Vector2 to,Vector2 bow,float t)
            =>Vector2.LerpUnclamped(from,to,t)+bow*(4*t*(1-t));

        // 회전·반동이 적용된 아이콘을 따라가는 자루와 날
        readonly struct WeaponPath
        {
            readonly Vector2 grip,tip,joint,bow;
            readonly bool bent;

            public WeaponPath(RectTransform grid,RectTransform icon,Vector2 handle,Vector2 edge,bool hooked)
            {
                grip=grid.InverseTransformPoint(icon.TransformPoint(handle));
                tip=grid.InverseTransformPoint(icon.TransformPoint(edge));
                var span=edge-handle;
                bent=Abs(span.x)>.27f*Abs(span.y);
                var cross=new Vector2(handle.x,edge.y+span.y*(hooked?.122f:-.09f));
                joint=grid.InverseTransformPoint(icon.TransformPoint(cross));
                var crest=cross+Vector2.up*(hooked?.176f:.023f)*Abs(span.x);
                bow=(Vector2)grid.InverseTransformPoint(icon.TransformPoint(crest))-joint;
            }

            public Vector2 Point(float u)
            {
                if(!bent)return Vector2.Lerp(grip,tip,u);
                const float elbow=.654f;
                return u<elbow ? Vector2.Lerp(grip,joint,u/elbow)
                    : Bend(joint,tip,bow,InverseLerp(elbow,1,u));
            }
        }

        void DrawRelay(VertexHelper vh,float t)
        {
            var icon=source.icon.rectTransform;
            bool blade=gesture==Gesture.Blade && Id is not (11019 or 11034);
            var path=blade ? new WeaponPath(rectTransform,icon,localGrip,localEdge,entry.cells!=null) : default;
            var at=blade ? path.Point(Contact) : (Vector2)rectTransform.InverseTransformPoint(icon.position);
            float strength=1/Sqrt(1+.32f*(gems.Count-1));
            if(Id==11034){
                // 보석과 사슬만 잇는다. 원형 점멸이 주사위와 위아래 칸을 덮지 않게 한다.
                foreach(var gem in gems){
                    var a=signature.discount?gem.origin:at;
                    var b=signature.discount?at:gem.origin;
                    var ink=Color.Lerp(gem.color,ivoryLight,.4f);
                    float head=Step(.024f,.21f,t),tail=Step(.133f,.36f,t);
                    float lit=Peak(.008f,.156f,.388f,t)*strength;
                    var bow=Vector2.up*(pitch*.09f);
                    if(head>tail+.01f)Thread(vh,a,b,bow,tail,head,t,ink,lit*.83f,true);
                    Star(vh,Bend(a,b,bow,head),pitch*.118f,pearl,lit,29);
                    Halo(vh,gem.origin,pitch*.33f,ink,lit*.52f);
                }
                return;
            }
            for(int i=0;i<gems.Count;i++){
                var gem=gems[i];
                DrawBond(vh,gem.origin,at,t-.012f*Min(2,i),gem.color,strength);
            }

            // 여러 보석의 도착점은 한 번만 강조
            var color=gems.Count==1 ? gems[0].color : gold;
            float pulse=Peak(.125f,.207f,.414f,t);
            Halo(vh,at,pitch*.63f,color,pulse*.42f);
            Star(vh,at,pitch*(.15f+.31f*pulse),color,pulse,12);
            if(blade)LightBlade(vh,path,color,t);
            else{
                float angle=Step(.112f,.54f,t)*275;
                float radius=pitch*(gesture==Gesture.Guard?.72f:.48f)*(.28f+.79f*Step(.122f,.264f,t));
                float flash=Peak(.13f,.245f,.52f,t);
                for(int i=0;i<2;i++)Orbit(vh,at,radius,angle+180*i,135,pitch*.065f,color,flash);
            }
        }

        void LightBlade(VertexHelper vh,WeaponPath path,Color color,float t)
        {
            float flash=Peak(.135f,.228f,.46f,t);
            if(flash<=0)return;
            float travel=Step(.155f,.391f,t);
            float head=Lerp(Contact,1,travel);
            for(int i=0;i<=20;i++){
                float u=i/20f;
                float pos=Lerp(Max(.075f,travel-.58f),head,u);
                var normal=Vector2.Perpendicular((path.Point(pos+.025f)-path.Point(pos-.025f)).normalized);
                float w=Sin(PI*u);
                Ribbon(vh,path.Point(pos),normal,pitch*.149f*w,color,w*.75f*flash,i>0);
            }
            Star(vh,path.Point(head),pitch*.29f,pearl,flash,18);
        }

        void DrawBond(VertexHelper vh,Vector2 gem,Vector2 end,float t,Color ink,float strength)
        {
            var ray=end-gem;
            float dist=ray.magnitude;
            if(t<=0 || dist<pitch*.09f)return;
            var normal=Vector2.Perpendicular(ray/dist);
            if(normal.y<-.2f || Abs(normal.y)<=.2f && normal.x<0)normal=-normal;
            var bow=normal*Min(pitch*.35f,dist*.192f);
            var fire=Color.Lerp(ink,pearl,.28f);
            float rot=Atan2(ray.y,ray.x)*Rad2Deg;
            float seed=Peak(0,.078f,.382f,t);
            Halo(vh,gem,pitch*.7f,ink,seed*.6f*strength);
            Halo(vh,gem,pitch*.34f,fire,seed*.45f*strength);
            Star(vh,gem,pitch*(.17f+.28f*seed),ink,seed*strength,9+Step(.006f,.12f,t)*8);
            float radius=(.34f+.098f*Step(0,.2f,t))*pitch;
            float rim=Peak(.013f,.105f,.46f,t)*strength;
            for(int side=-1;side<=1;side+=2){
                float angle=rot+side*177*(1-Step(0,.217f,t));
                Orbit(vh,gem,radius,angle,-side*133,pitch*.054f,ink,rim*.95f);
                Star(vh,gem+Axis(angle)*radius,pitch*.115f,fire,rim*.89f,22);
            }

            float head=Step(.026f,.195f,t),tail=Step(.144f,.37f,t);
            float power=Peak(.03f,.131f,.383f,t)*strength;
            if(head>tail+.01f && power>.005f){
                Thread(vh,gem,end,bow,tail,head,t,ink,power,false);
                Thread(vh,gem,end,bow,tail,head,t,ink,power,true);
            }
            float pulse=Peak(.022f,.13f,.226f,t)*strength;
            Star(vh,Bend(gem,end,bow,head),pitch*(.16f+.11f*pulse),fire,pulse,rot);

            for(int k=0;k<8;k++){
                float u=(t-.04f-.015f*k)/(.315f+.058f*(k%3));
                if(u<=0 || u>=1)continue;
                float e=Sin(u*PI);
                var dir=Axis(k*137.5f);
                var at=Bend(gem,end,bow,.14f+.86f*Step(0,.7f,u));
                at+=dir*pitch*e*(.105f+(k%4)*.08f)+Vector2.up*(u*.137f*pitch);
                if(k%3==0)Star(vh,at,pitch*.071f,ink,e*e*strength,11);
                else Dash(vh,at,dir,pitch*(.066f-.035f*u),pitch*.023f,fire,e*e*strength);
            }
        }

        void Thread(VertexHelper vh,Vector2 from,Vector2 end,Vector2 bow,float tail,float head,
            float t,Color ink,float power,bool fine)
        {
            int steps=fine?20:32;
            for(int i=0;i<=steps;i++){
                float x=(float)i/steps,u=Lerp(tail,head,x);
                var pt=Bend(from,end,bow,u);
                var normal=Vector2.Perpendicular((end-from+4*(1-2*u)*bow).normalized);
                float w=Max(0,Sin(PI*x));
                if(fine){
                    pt+=normal*(pitch*.1f*Sin(x*PI*1.22f-t*17)*w);
                    Ribbon(vh,pt,normal,pitch*.029f*w,gold,power*.84f*w,i>0);
                }else{
                    var color=Color.Lerp(ink,gold,Step(.52f,1,u)*.73f);
                    Ribbon(vh,pt,normal,pitch*(.045f+.089f*(.58f+.46f*x))*w,color,power*Pow(w,.51f),i>0);
                }
            }
        }

        void Orbit(VertexHelper vh,Vector2 p,float radius,float angle,float span,float width,Color ink,float power)
        {
            if(power<.02f)return;
            for(int i=0;i<=28;i++){
                float x=i/28f;
                var normal=Axis(angle-span*(1-x));
                float f=Pow(Max(0,Sin(x*PI)),.55f);
                Ribbon(vh,p+normal*radius,normal,width*(.4f+.6f*f),ink,power*f,i>0);
            }
        }

        void Ribbon(VertexHelper vh,Vector2 p,Vector2 normal,float width,Color ink,float power,bool connect)
        {
            int start=vh.currentVertCount;
            var m=normal*width;
            Vertex(vh,p-m,ink,0);
            Vertex(vh,p-.36f*m,ink,power*.43f);
            Vertex(vh,p-.12f*m,ink,power*.86f);
            Vertex(vh,p,Color.Lerp(ink,pearl,.84f),power*1.17f);
            Vertex(vh,p+.105f*m,ink,power*.82f);
            Vertex(vh,p+.43f*m,ink,power*.35f);
            Vertex(vh,p+m,ink,0);
            if(!connect)return;
            for(int j=start;j<start+6;j++){
                vh.AddTriangle(j-7,j-6,j);
                vh.AddTriangle(j-6,j+1,j);
            }
        }

        void Halo(VertexHelper vh,Vector2 p,float r,Color ink,float power)
            =>Glow(vh,p,r,ink,power,.42f);

        void Star(VertexHelper vh,Vector2 p,float r,Color ink,float opacity,float angle)
        {
            if(opacity<.02f)return;
            var axis=Axis(angle);
            Halo(vh,p,r*.84f,ink,opacity*.74f);
            Halo(vh,p,r*.27f,pearl,opacity*.86f);
            Dash(vh,p,axis,r,r*.074f,pearl,opacity);
            Dash(vh,p,Vector2.Perpendicular(axis),r*.78f,r*.085f,pearl,opacity);
            Dash(vh,p,Axis(angle+45),r*.32f,r*.05f,gold,opacity*.65f);
            Dash(vh,p,Axis(angle-45),r*.32f,r*.05f,gold,opacity*.65f);
        }

        void Dash(VertexHelper vh,Vector2 p,Vector2 axis,float length,float half,Color ink,float power)
        {
            if(power<.012f || length<.08f)return;
            int k=vh.currentVertCount;
            var n=Vector2.Perpendicular(axis)*half;
            Vertex(vh,p+axis*length,ink,0);
            Vertex(vh,p+n,ink,0);
            Vertex(vh,p-axis*length,ink,0);
            Vertex(vh,p-n,ink,0);
            Vertex(vh,p,ink,power);
            for(int i=0;i<4;i++)vh.AddTriangle(k+i,k+(i+1)%4,k+4);
        }
    }
}
