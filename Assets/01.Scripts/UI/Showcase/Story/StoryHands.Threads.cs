using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal partial struct StoryHands
    {
        // 장갑에 이미 있던 솔기. 조여 들 때 손목에서 엄지 쪽으로 한 땀씩 터진다.
        internal StoryCord Rent=>new StoryCord(Hand(537,581),Hand(692,523),Hand(762,615),Hand(906,617));

        static void Pair(VertexHelper v,Vector2 top,Vector2 bottom,Color from,Color to,bool connect,bool gauze=false)
        {
            var uv=gauze?new Vector2(.428f,.394f):new Vector2(.32f,1-773f/941);
            int j=v.currentVertCount;
            v.AddVert(new Vector3(top.x-960,540-top.y),from,uv);
            v.AddVert(new Vector3(bottom.x-960,540-bottom.y),to,uv);
            if(!connect)return;
            v.AddTriangle(j-2,j-1,j);v.AddTriangle(j,j-1,j+1);
        }

        Vector2 Edge(in StoryCord rent,float k,int side)
        {
            float loose=Ease(k+damage,1,1.24f)*Sin(k*PI);
            float gap=loose*(14+8*pressure+2.14f*Sin(k*44)+1.92f*Cos(k*87));
            return rent.At(k)+rent.Normal(k)*((1.7f+gap)*zoom*side);
        }

        internal void SplitGlove(VertexHelper v)
        {
            var path=Rent;
            bool gauze=key=="staunch";
            // 튀어나온 안감이 보인다. 손은 드러내지 않고, 조이는 쪽에서 천 위로 얼룩이 밴다.
            var dark=new Color(.014f,.008f,.015f);
            var lining=new Color(.074f,.121f,.253f);
            var edge=new Color(.453f,.326f,.28f,.8f);
            for(int layer=-1;layer<=1;layer++){
                for(int i=0;i<=44;i++){
                    float k=i/44f;
                    var a=Edge(path,k,-1);
                    var b=Edge(path,k,1);
                    var n=path.Normal(k)*zoom;
                    if(layer==0){
                        float stain=Ease(k+damage,1.21f,1.89f);
                        var lower=Color.Lerp(lining,new Color(.356f,.016f,.043f),stain);
                        Pair(v,a,b,dark,lower,i>0,gauze);
                    }
                    else{
                        var p=layer<0?a:b;
                        Pair(v,p,p+n*(layer*(1.8f+1.46f*damage)),edge,new Color(.35f,.23f,.16f,.58f),i>0,gauze);
                    }
                }
            }
            for(int i=0;i<39 && damage>0;i++){
                float k=(i+.5f)/40;
                float loosen=Ease(k+damage,1,1.23f)*Sin(k*PI);
                if(loosen<.14f)continue;
                var a=Vector2.Lerp(Edge(path,k,-1),Edge(path,k,1),.27f+.12f*Sin(k*31));
                var b=Vector2.Lerp(Edge(path,k+.014f,-1),Edge(path,k+.014f,1),.95f);
                var n=new Vector2(.73f*zoom,0);
                var tint=new Color(.71f,.79f,.93f,.115f*loosen*(1-.68f*k));
                Pair(v,a-n,b-n,dark*new Color(1,1,1,.24f),tint,false,gauze);
                Pair(v,a+n,b+n,dark*new Color(1,1,1,.24f),tint,true,gauze);
            }
            if(damage>0){
                // 솔기를 따라 터지는 가죽 부스러기와 끊어진 올을 짧게 남긴다.
                for(int j=0;j<21;j++){
                    float k=.09f+.82f*(j/20f);
                    float age=key=="fray"?t-(LastSplit+.043f-(LastSplit-FirstSplit)*k):4;
                    if(age<=0||age>.63f)continue;
                    float side=j%2==0?-1:1;
                    float flight=1-Exp(-age*5.81f);
                    var p=path.At(k)+zoom*new Vector2((38*Sin(51*j)-16)*flight,
                        (81+39*Cos(81*j))*side*flight-44*flight+462*age*age);
                    var vector=new Vector2(Cos(k*82+age*19),Sin(k*82+age*19));
                    var tangent=Vector2.Perpendicular(vector);
                    float visibility=1-Ease(age,.16f,.49f+.137f*Cos(j*8));
                    float size=zoom*(1.32f+Sin(j*11)*.37f);
                    var c=new Color(.76f,.54f,.41f,visibility);
                    var b=new Color(.208f,.109f,.061f,.72f*visibility);
                    Pair(v,p-tangent*size,p+tangent*size,b,c,false,gauze);
                    Pair(v,p-vector*size*6,p-vector*size*5+tangent*size,b,c,true,gauze);
                }
            }
            for(int i=0;i<10;i++){
                float k=(i+.5f)/10;
                var n=path.Normal(k)*zoom;
                var l=Edge(path,k,-1)-n*6;
                var r=Edge(path,k+.012f,1)+n*7;
                float release=Ease(k+damage,1,1.128f);
                float f=Min(1,release*3);
                float recoil=Sin(PI*release);
                for(int j=-1;j<=1;j+=2){
                    var from=j<0?l:r;
                    var to=Vector2.Lerp(Vector2.Lerp(l,r,.5f),from+n*(j*(10+9*recoil+Sin(76*k)*11))+new Vector2(zoom*(j*(14+7*Sin(81*k))),8*zoom),release);
                    var bend=Vector2.Lerp(from,to,.56f)-n*(j*8.3f*f);
                    if(gauze){
                        var offset=new Vector2(1.38f*zoom,0);
                        var color=new Color(.47f,.3f,.12f);
                        Pair(v,from-offset,from+offset,color,dark,false,true);
                        Pair(v,to-offset,to+offset,color,dark,true,true);
                    }else new StoryCord(from,bend,bend+n*(j*12*recoil),to).Star(v,2.22f*zoom,.83f);
                }
            }
        }
    }
}
