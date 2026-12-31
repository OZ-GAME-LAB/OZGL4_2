using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    internal enum ItemTipStyle { A, B, C, D }

    public sealed partial class BattleItemTip
    {
        [SerializeField] Texture2D[] frames;
        ItemTipStyle style=ItemTipStyle.C;
        public override Texture mainTexture => frames is { Length:4 } && frames[(int)style]
            ? frames[(int)style] : Texture2D.whiteTexture;

        // 원화 기준 절단선. 메달과 가죽 끈이 본문 높이에 따라 길어지지 않게 한다.
        const float FullWidth=448;
        const float ArtScale=FullWidth/432;
        static readonly float[][] U =
        {
            new float[]{3,110,378,1370,1605}, new float[]{4,490,692,912,1110,1606},
            new float[]{8,146,386,1478,1602}, new float[]{0,150,422,1448,1607}
        };
        static readonly float[][] X =
        {
            new float[]{0,24,98,389,432}, new float[]{0,131,180.5f,251.5f,301,432},
            new float[]{0,26,91,406,432}, new float[]{0,23,110,391,432}
        };
        static readonly float[][] V =
        {
            new float[]{34,154,436,693,941}, new float[]{0,118,240,854,947},
            new float[]{46,175,415,790,929}, new float[]{10,33,122,578,797,957}
        };
        static readonly Vector2[] Sockets = { new(61.5f,54.5f),new(216,35.7f),new(58.5f,51.5f),new(66,53) };
        static readonly float[] Bands = { 191,365,561,741 }, Stops={.13f,.36f,.61f,.85f};

        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper mesh)
        {
            mesh.Clear();
            var texture=mainTexture;
            if(texture==Texture2D.whiteTexture)return;
            var rect=rectTransform.rect;
            float w=rect.width,h=rect.height;
            int k=(int)style;
            var us=U[k];var xs=X[k];var vs=V[k];
            void Patch(float x,float y,float right,float bottom,float u,float v,float end,float last,Color32 tint)
            {
                if(bottom<=y || right<=x)return;
                int n=mesh.currentVertCount;
                void Point(float a,float b,float s,float t)=>mesh.AddVert(
                    new Vector3(rect.xMin+a,rect.yMax-b),tint,new Vector2(s/texture.width,1-t/texture.height));
                Point(x,y,u,v);Point(x,bottom,u,last);
                Point(right,bottom,end,last);Point(right,y,end,v);
                mesh.AddTriangle(n,n+1,n+2);mesh.AddTriangle(n,n+2,n+3);
            }
            float top=style==ItemTipStyle.B?37:style==ItemTipStyle.D?5:0;
            for(int j=8;j>=0;j--)
                Patch(7-j,top+8-j,w-7+j,h-3+j,704,633,706,635,new Color32(0,0,0,(byte)((10-j)*4)));
            // 가장자리 장식과 아이콘 받침의 폭은 유지하고, 가죽 면만 늘이거나 줄인다.
            float Edge(int i)
            {
                if(i==0)return 0;
                if(i==xs.Length-1)return w;
                if(style==ItemTipStyle.B)return w*.5f+(xs[i]-216)*ArtScale;
                return i==xs.Length-2?w-(432-xs[i])*ArtScale:xs[i]*ArtScale;
            }
            for(int col=0;col+1<us.Length;col++)
            {
                float x=Edge(col),right=Edge(col+1);
                void Part(float y,float bottom,float v,float last)=>Patch(x,y,right,bottom,us[col],v,us[col+1],last,Color.white);
                if(style==ItemTipStyle.D && col==0)
                {
                    Part(0,5,10,33);Part(5,23,33,106);
                    float prev=23,v=106;
                    for(int i=0;i<Bands.Length;i++)
                    {
                        float mid=28+(h-61)*Stops[i];
                        Part(prev,mid-5,v,Bands[i]-27);
                        Part(mid-5,mid+5,Bands[i]-27,Bands[i]+27);
                        prev=mid+5;v=Bands[i]+27;
                    }
                    Part(prev,h-34,v,804);Part(h-34,h,804,957);
                    continue;
                }
                (float row1,float row2,float footer)=style switch
                {
                    ItemTipStyle.A=>(16.5f,92.5f,36f), ItemTipStyle.B=>(37f,77f,24f),
                    ItemTipStyle.C=>(19f,84f,26f), _=>(5f,23f,38f)
                };
                Part(0,row1,vs[0],vs[1]);Part(row1,row2,vs[1],vs[2]);
                int body=vs.Length-3;
                if(body==3){Part(row2,120,vs[2],vs[3]);row2=120;}
                // 긴 카드에는 무늬가 없는 가죽 부분만 대칭으로 이어 붙인다.
                float a=vs[body],b=vs[body+1],height=h-footer-row2;
                float extra=height/.257f-(b-a);
                if(extra>(b-a)*.32f)
                {
                    int count=Mathf.CeilToInt(extra/((b-a)*1.4f));
                    float length=extra/(2*count),lo=(a+b-length)*.5f,hi=lo+length;
                    float p=row2+(hi-a)*.257f;
                    Part(row2,p,a,hi);
                    for(int i=1;i<2*count;i++)
                    {
                        float next=p+length*.257f;
                        if(i%2==1)Part(p,next,hi,lo);else Part(p,next,lo,hi);
                        p=next;
                    }
                    Part(p,h-footer,lo,b);
                }
                else Part(row2,h-footer,a,b);
                Part(h-footer,h,b,vs[body+2]);
            }
        }
    }
}
