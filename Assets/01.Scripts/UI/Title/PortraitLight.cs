using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 초상화마다 다른 역광과 궤적은 한 장에 담고 움직이는 별만 같은 메시에서 갱신한다.
    internal static class PortraitLight
    {
        const float Width=650, Height=842, Padding=8;
        static readonly Vector2 white=new(3/Width,2.5f/(Height+Padding));
        static readonly Color32 gold=new(255,202,119,255);
        static readonly Color32 core=new(255,244,192,255);

        public static TitleRelief Bind(AdventureGate.Portrait card)
        {
            var trail=card.light.GetComponentInChildren<TitleRelief>(true);
            if(!trail || !card.art.texture)return null;
            var light=Resources.Load<Texture2D>("GameLab/Starlight/"+card.art.texture.name);
            if(!light)return null;

            // 새 조명에 윤곽, 발밑과 이름의 빛이 모두 들어 있다. 바닥 그림자는 유지한다.
            foreach(var trim in card.light.GetComponentsInChildren<BagTrim>(true))trim.enabled=false;
            var warmth=card.button.transform.Find("Warmth");
            if(warmth)warmth.gameObject.SetActive(false);
            var rect=trail.rectTransform;
            rect.pivot=new Vector2(.5f,1-725.5f/Height);
            rect.sizeDelta=new Vector2(Width,Height);
            trail.SetPortraitLight(light);
            return trail;
        }

        static float Random01(int i)
        {
            uint n=unchecked((uint)i*747796405u+2891336453u);
            n=unchecked(((n>>((int)(n>>28)+4))^n)*277803737u);
            return ((n>>22)^n)/4294967296f;
        }

        static float Bezier(float a,float b,float c,float d,float t)
        {
            float v=1-t;
            return v*v*v*a+3*v*v*t*b+3*v*t*t*c+t*t*t*d;
        }

        public static void Draw(VertexHelper mesh,Rect rect,float time)
        {
            const float v=Padding/(Height+Padding);
            mesh.AddVert(new Vector2(rect.xMin,rect.yMax),Color.white,new Vector2(0,1));
            mesh.AddVert(new Vector2(rect.xMax,rect.yMax),Color.white,new Vector2(1,1));
            mesh.AddVert(new Vector2(rect.xMax,rect.yMin),Color.white,new Vector2(1,v));
            mesh.AddVert(new Vector2(rect.xMin,rect.yMin),Color.white,new Vector2(0,v));
            mesh.AddTriangle(0,1,2);mesh.AddTriangle(0,2,3);

            void Glint(float x,float y,float radius,float alpha,bool star)
            {
                if(alpha<.035f)return;
                var pos=new Vector2(rect.xMin+x,rect.yMax-y);
                var bright=star?core:gold;bright.a=(byte)(255*alpha);
                var edge=gold;edge.a=0;
                int n=mesh.currentVertCount;
                mesh.AddVert(pos,bright,white);
                int count=star?8:4;
                for(int j=0;j<count;j++){
                    Vector2 dir=j switch {
                        0=>Vector2.up,1=>Vector2.right,2=>Vector2.down,3=>Vector2.left,
                        4=>new Vector2(.16f,.16f),5=>new Vector2(.16f,-.16f),
                        6=>new Vector2(-.16f,-.16f),_=>new Vector2(-.16f,.16f)
                    };
                    mesh.AddVert(pos+dir*radius,j<4?edge:bright,white);
                }
                for(int j=0;j<4;j++){
                    int a=n+1+j,b=n+1+(j+1)%4;
                    if(star){
                        mesh.AddTriangle(n,a,a+4);
                        mesh.AddTriangle(n,a+4,b);
                    }else mesh.AddTriangle(n,a,b);
                }
            }

            for(int i=0;i<142;i++){
                int k=i*8;
                float phase=Random01(k)*Mathf.PI*2;
                float u=Mathf.Repeat(Random01(k+1)+time*(.012f+Random01(k+2)*.021f),1);
                float x=311+(Random01(k+3)+Random01(k+4)+Random01(k+5)-1.5f)*177+
                    Mathf.Sin(phase+time*.48f)*10+42*u;
                float a=(.22f+Random01(k+6)*.67f)*(.68f+.31f*Mathf.Sin(phase+time*1.47f));
                a*=Mathf.Min(1,Mathf.Min(u*9,(1-u)*7));
                bool star=i%14==2;
                float r=Random01(k+7);
                Glint(x,712-u*620,(.75f+r*r*r*1.8f)*(star?3.7f:1),a,star);
            }
            for(int i=0;i<3;i++){
                float t=Mathf.Repeat(.61f+.23f*i+time*(.127f+.012f*i),1);
                float x=i==0?Bezier(162,204,468,523,t):i==1?Bezier(518,483,168,113,t):Bezier(135,173,386,460,t);
                float y=i==0?Bezier(641,693,656,474,t):i==1?Bezier(365,510,444,541,t):Bezier(333,180,137,69,t);
                float a=Mathf.Sin(t*Mathf.PI);
                Glint(x,y,18,a*a*.25f,false);
                Glint(x,y,11,a*a,true);
            }
            Glint(233,710,5,.53f+.34f*Mathf.Cos(time*1.9f),true);
            Glint(403,712,4,.5f+.33f*Mathf.Sin(time*2.05f),true);
        }
    }
}
