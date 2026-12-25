using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // Vector bevels and falloff use the standard UI material so the gallery mask also clips the rim.
    internal sealed class BagTrim : MaskableGraphic
    {
        internal enum Style { Inlay, Pool, Rule, Wash, Flare, Ripple, Veil, Filament, Socket, Hairline, Row, Sky, Ribbon, Band }
        [SerializeField] internal Style style;
        internal bool lit;
        [SerializeField] internal float radius=7;

        internal float seconds;
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect r=GetPixelAdjustedRect();
            Vector2 mid=r.center;
            float w=r.width*.5f,h=r.height*.5f;
            if(w<=0||h<=0)return;
            void Pt(float x,float y,Color c,float opacity=1){
                c.a*=opacity;
                mesh.AddVert(new Vector3(mid.x+x,mid.y+y),c,Vector2.zero);
            }
            void Band(int a,int b,int n){
                mesh.AddTriangle(a,b,b+n);
                mesh.AddTriangle(a,b+n,a+n);
            }
            if(style==Style.Ribbon){
                void Tab(float x,float y,Color c){
                    Pt(-x,y,c);Pt(x,y,c);Pt(x,-y,c);Pt(0,5-y,c);Pt(-x,-y,c);
                    int n=mesh.currentVertCount-5;
                    mesh.AddTriangle(n,n+1,n+3);
                    mesh.AddTriangle(n+1,n+2,n+3);
                    mesh.AddTriangle(n,n+3,n+4);
                }
                Tab(w,h,new Color32(242,202,128,255));
                Tab(w-1.2f,h-1.2f,color);
                return;
            }
            if(style==Style.Sky){
                Stars(mesh,mid,w,h,seconds);
                return;
            }
            if(style==Style.Band||style==Style.Veil||style==Style.Filament||style==Style.Row){
                // Horizontal ink stops. The gradient ends before it reaches the displayed bag.
                int last=-1;
                void Stop(float u,Color a){
                    int n=mesh.currentVertCount;
                    Pt(w*(2*u-1),h,a);Pt(w*(2*u-1),-h,a);
                    if(last>=0)Band(last,last+1,2);
                    last=n;
                }
                if(style==Style.Band){
                    var end=color;end.a=0;
                    Stop(0,end);Stop(.24f,color);Stop(.76f,color);Stop(1,end);
                }else if(style==Style.Veil){
                    Stop(0,new Color32(6,6,13,240));Stop(.305f,new Color32(10,11,20,230));
                    Stop(.61f,new Color32(9,10,21,208));Stop(.762f,new Color32(9,8,20,117));
                    Stop(1,new Color32(9,8,20,0));
                }else if(style==Style.Row){
                    Stop(0,new Color32(74,45,22,0));Stop(.07f,new Color32(92,56,30,154));
                    Stop(.18f,new Color32(121,73,32,188));Stop(.57f,new Color32(110,68,34,112));
                    Stop(.92f,new Color32(114,69,34,50));Stop(1,new Color32(102,66,35,0));
                }else{
                    var start=color;start.a=0;
                    Stop(0,start);Stop(1,color);
                }
                return;
            }
            if(style==Style.Hairline||style==Style.Socket){
                void Border(float inset,float stroke,Color tint){
                    int start=mesh.currentVertCount;
                    for(int j=0;j<2;j++){
                        float a=w-inset-stroke*j,b=h-inset-stroke*j;
                        Pt(-a,b,tint);Pt(a,b,tint);Pt(a,-b,tint);Pt(-a,-b,tint);
                    }
                    for(int j=0;j<4;j++)Band(start+j,start+(j+1)%4,4);
                }
                if(style==Style.Hairline)Border(0,1.3f,color);
                else if(lit){
                    Border(0,2.6f,new Color32(255,222,147,255));Border(5,1,new Color32(238,190,109,155));
                }else Border(.4f,1.4f,new Color32(201,158,105,110));
                return;
            }
            if(style==Style.Ripple){
                const int edges=36;
                for(int j=0;j<3;j++){
                    float radius=.72f+.14f*j;
                    for(int i=0;i<edges;i++){
                        float a=i*(2*Mathf.PI/edges);
                        float opacity=j==1?.8f-.42f*Mathf.Abs(Mathf.Cos(a*1.5f)):0f;
                        Pt(w*radius*Mathf.Cos(a),h*radius*Mathf.Sin(a),color,opacity);
                    }
                }
                for(int j=0;j<2;j++)for(int i=0;i<edges;i++)
                    Band(j*edges+i,j*edges+(i+1)%edges,edges);
                return;
            }
            if(style==Style.Pool||style==Style.Flare){
                const int count=40;
                Pt(0,0,color);
                for(int j=1;j<=6;j++){
                    float d=j/6f;
                    float f=(1-d*d);f=f*f*f;
                    for(int i=0;i<count;i++){
                        float angle=2*Mathf.PI*i/count;
                        float x=Mathf.Cos(angle),y=Mathf.Sin(angle);
                        if(style==Style.Flare){x*=x*x*x*x;y*=y*y*y*y;}
                        Pt(w*d*x,h*d*y,color,f);
                    }
                    for(int i=0;i<count;i++){
                        int a=1+i,b=1+(i+1)%count;
                        if(j==1)mesh.AddTriangle(0,b,a);
                        else Band(a+(j-2)*count,b+(j-2)*count,count);
                    }
                }
                return;
            }
            if(style==Style.Rule||style==Style.Wash){
                bool fade=style==Style.Rule;
                for(int i=0;i<=8;i++){
                    float t=i/8f;
                    float f=fade?Mathf.Sin(Mathf.PI*t):1-Mathf.SmoothStep(0,1,t);
                    if(fade){Pt(w*(2*t-1),h,color,f);Pt(w*(2*t-1),-h,color,f);}
                    else {Pt(-w,h*(1-2*t),color,f);Pt(w,h*(1-2*t),color,f);}
                    if(i>0)Band(i*2-2,i*2-1,2);
                }
                return;
            }
            // The lighter upper shoulder and dark inner lip make a recessed, chamfered slot.
            void Bevel(float inset,Color upper,Color lower){
                float x=w-inset,y=h-inset,c=Mathf.Min(radius*.84f,Mathf.Min(x,y));
                int k=mesh.currentVertCount;
                Pt(-x+c,y,upper);Pt(x-c,y,upper);Pt(x,y-c,upper);Pt(x,-y+c,lower);
                Pt(x-c,-y,lower);Pt(-x+c,-y,lower);Pt(-x,-y+c,lower);Pt(-x,y-c,upper);
                if(k>0)for(int i=0;i<8;i++)Band(k-8+i,k-8+(i+1)%8,8);
            }
            var shadow=new Color(.045f,.019f,.012f,.99f);
            var gold=new Color(1,.77f,.39f);
            var edge=new Color(.50f,.34f,.20f);
            var light=new Color(1,.94f,.74f);
            Bevel(0,shadow,lit?gold:edge);
            Bevel(1.2f,lit?gold:edge,lit?light:shadow);
            Bevel(lit?3.4f:2.4f,lit?light:new Color(.77f,.57f,.38f),lit?gold:edge);
            Bevel(lit?4.8f:3.6f,lit?new Color(.56f,.26f,.06f):shadow,shadow);
            var transparent=new Color(.1f,.04f,.01f,0);
            Bevel(lit?9:6,transparent,transparent);
        }

        // Keep the lamp and the sky on one small canvas graphic. No spawned particles.
        static void Stars(VertexHelper mesh,Vector2 center,float w,float h,float t)
        {
            void Glow(float x,float y,float a,float b,Color tint,int steps){
                int k=mesh.currentVertCount;
                var p=new Vector3(center.x-w+x,center.y+h-y);
                mesh.AddVert(p,tint,Vector2.zero);tint.a=0;
                for(int i=0;i<steps;i++){
                    float theta=(2*Mathf.PI/steps)*i;
                    mesh.AddVert(p+new Vector3(a*Mathf.Cos(theta),b*Mathf.Sin(theta)),tint,Vector2.zero);
                    mesh.AddTriangle(k,k+(i+1)%steps+1,k+i+1);
                }
            }
            Glow(1900,734,254,268,new Color(1,.48f,.17f,.063f+.018f*Mathf.Sin(4.5f*t)+.013f*Mathf.Sin(7.7f*t)),24);
            uint seed=18118;
            float Rand(){
                seed=unchecked(1664525*seed+1013904223);
                return (seed>>8)*(1f/16777216);
            }
            for(int i=0;i<67;i++){
                bool star=Rand()<.28f;
                float q=Rand(),u=Rand(),v=Rand()*6.283f,k=.18f+Rand()*.65f;
                float x=1298+Mathf.Sin(t*.51f+v)*(star?0:12)+(u-.5f)*900;
                float y=star?12+295*q:853-Mathf.Repeat(q*850+9*t*k,850);
                float f=.5f+.5f*Mathf.Sin(t*(.6f+k)+v);
                float alpha=f*f*(star?.78f:.68f*Mathf.Sin(Mathf.PI*y/855));
                if(alpha<.06f)continue;
                var tint=star?new Color(.78f,.91f,1,alpha):new Color(1,.8f,.48f,alpha);
                float r=(star?2.4f:2.8f)*k+1;
                Glow(x,y,r,r,tint,7);
                if(star&&alpha>.45f){
                    tint.a=(alpha-.45f)*1.4f;
                    Glow(x,y,k*8,1.1f,tint,4);Glow(x,y,1.1f,k*8,tint,4);
                }
            }
        }
    }
}