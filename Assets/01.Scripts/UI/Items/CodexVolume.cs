using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using static UnityEngine.Mathf;
using Object=UnityEngine.Object;

namespace GameLab.UI {
    public sealed class CodexVolume:IDisposable {
        readonly RenderTexture target;
        readonly CommandBuffer stream;
        readonly Mesh leaf;
        readonly Material material;
        readonly MaterialPropertyBlock sheet=new();
        readonly RawImage output;
        public CodexVolume(RawImage image,Shader shader,Texture leather,Texture inner,Texture clasp){
            output=image;
            target=new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32){
                name="Unlock • turning pages",antiAliasing=2,filterMode=FilterMode.Bilinear
            };
            target.Create();output.texture=target;
            stream=new CommandBuffer{name="Codex • bound volume"};
            int w=54,h=18;
            var verts=new Vector3[(w+1)*(h+1)];
            var uv=new Vector2[verts.Length];
            int[] index=new int[6*w*h];
            int at=0;
            for(int y=0;y<=h;y++)for(int x=0;x<=w;x++){
                int v=y*(w+1)+x;
                uv[v]=new Vector2(x/(float)w,y/(float)h);
                verts[v]=uv[v];
                if(x==w||y==h)continue;
                index[at++]=v;index[at++]=v+1;index[at++]=v+w+1;
                index[at++]=v+1;index[at++]=v+w+2;index[at++]=v+w+1;
            }
            leaf=new Mesh{name="Codex • curved parchment",vertices=verts,uv=uv,triangles=index};
            material=new Material(shader){hideFlags=HideFlags.DontSave};
            material.mainTexture=leather;
            material.SetTexture("_Lining",inner);
            material.SetTexture("_Clasp",clasp);
        }
        static float S(float t){t=Clamp01(t);return t*t*(3-2*t);}
        void Draw(float kind,float angle,float height,float bend=0){
            sheet.SetVector("_Leaf",new Vector4(kind,angle,height,bend));
            stream.DrawMesh(leaf,Matrix4x4.identity,material,0,0,sheet);
        }
        // Timing follows the signatures of a bound book. The first and last leaves
        // separate from groups of thinner leaves held together by the binding.
        static readonly float[] starts={.989f,1.090f,1.112f,1.138f,1.22f,1.241f,1.261f,1.285f,1.363f,1.386f,1.416f,1.481f,1.566f};
        static float Width(int n)=>n switch {4=>224,3=>165,2=>78,_=>0};
        static float Flip(float t,int j)=>S((t-starts[j])/(.656f-.041f*j/12f));
        static Vector2 Turn(Vector2 v,float a)=>new(v.x*Cos(a)-v.y*Sin(a),v.y*Cos(a)+v.x*Sin(a));
        public Vector4 Lights {get;private set;}
        public Vector4 Hinge {get;private set;}
        bool settled;
        public void Frame(float t,float fade,int count=1,int next=0,float turn=0){
            if(settled&&t>=3.4f&&fade==0&&next==0)return;
            stream.Clear();stream.SetRenderTarget(target);
            stream.ClearRenderTarget(true,true,Color.clear);
            float rise=S(t/.52f);
            float unfasten=S((t-.737f)/.419f);
            float open=S((t-.86f)/1.13f);
            float fall=S((t-1.2f)/1.17f);
            float impact=Sin(PI*S((t-1.59f)/.82f));
            float flex=Sin(PI*S((t-.58f)/.46f));
            float relax=S((t-.625f)/.59f);
            float pitch=Lerp(.36f-.263f*rise+.042f*flex,1.27f,fall);
            float x=-311*(1-S((t-.815f)/.76f));
            float middle=Sin(PI*S((t-.916f)/1.242f));
            float y=29-212*(1-rise)-208*fall-16*impact-31*middle-8*flex+9*Sin(PI*rise);
            float width=650-164*(1-rise)-86*fall+12*impact-86*middle+12*flex;
            float morph=next>0?S((turn-.29f)/.71f):0;
            float spread=Lerp(count==1?0:1,next==1?0:1,morph)*S((t-1.47f)/.95f);
            width+=Lerp(Width(count),Width(next),morph)*S((t-1.47f)/.95f);
            pitch+=.018f*spread;
            float roll=(.15f*(1-rise)-.042f*(1-open))+.043f*middle;
            float yaw=-.383f*(1-rise)-.157f*(1-relax)+.086f*middle;
            float lid=S((t-.873f)/.772f)*PI;
            // Project points with the same perspective as the mesh, including the hinge.
            Vector2 Project(float dx,float dy,float z){
                Vector2 yz=Turn(new Vector2(dy,z),pitch);
                Vector2 xz=Turn(new Vector2(dx,yz.y),yaw);
                return (Turn(new Vector2(xz.x,yz.x),roll)*width+new Vector2(x,y))/(1+xz.y*width/2530);
            }
            Vector2 Board(float u,float v)=>Project(Cos(lid)*u-.058f*Sin(lid),(v-.5f)*1.111f,-Sin(lid)*u-.058f*Cos(lid));
            Vector2 eye=Board(.516f,.607f),key=Board(.502f,.282f);
            Vector2 binding=Project(0,0,-.012f),pin=Board(.79f,.505f);
            Lights=new Vector4(eye.x,eye.y,key.x,key.y);
            Hinge=new Vector4(binding.x,binding.y,pin.x,pin.y);
            sheet.SetVector("_Stock",Vector4.zero);
            sheet.SetFloat("_Lid",lid);
            sheet.SetFloat("_Spread",spread);
            sheet.SetVector("_Phase",new Vector4(t,rise,open,unfasten));
            sheet.SetVector("_Stage",new Vector4(x,y,pitch,width));
            sheet.SetVector("_Move",new Vector4(roll,yaw,impact,S((t-1.595f)/.60f)));
            Draw(2,0,-.058f);
            float land=S((t-1.58f)/.81f);
            float wave=.041f*Sin(PI*S((t-2.05f)/.46f));
            for(int j=0;j<13;j++){
                float p=j/12f;
                sheet.SetVector("_Stock",new Vector4(17+j,0,Flip(t,12),0));
                Draw(1,(.009f+.033f*p+wave)*land,-.051f+.05f*p,-.135f*land);
            }
            for(int j=12;j>=0;j--){
                float p=j/12f;
                float flip=Flip(t,j);
                float angle=flip*(PI-.009f-.033f*p-wave);
                float tension=Sin(flip*PI);
                float curl=tension*(-.87f-.21f*Cos(PI*flip))+.135f*flip;
                float ahead=j==0?lid/PI:Flip(t,j-1);
                float behind=j==12?0:Flip(t,j+1);
                float gap=Lerp(ahead-flip,flip-behind,S((flip-.37f)/.26f));
                sheet.SetVector("_Stock",new Vector4(j,tension,Max(0,gap),flip));
                Draw(1,angle,.051f-.05f*p,curl);
            }
            // Bind the front of the stack once the last leaf is down.
            if(count>1&&t>=2.21f){
                Draw(4,wave,land,-.135f*land);
                Draw(5,wave,1,.135f);
            }
            sheet.SetVector("_Stock",Vector4.zero);
            Draw(0,lid,.058f);
            if(t<1.67f){
                Draw(6,lid,.058f);
                if(t<1.22f){ Draw(7,0,0);Draw(8,0,0); }
                if(t<1.156f)Draw(3,0,.073f);
            }
            if(next>0&&turn>0&&turn<1){
                float f=S((turn-.04f)/.96f);
                sheet.SetVector("_Stock",new Vector4(31,Sin(PI*f),.32f,f));
                Draw(1,Lerp(.05f,PI-.05f,f),0,-.135f+.27f*f-.98f*Sin(PI*f));
            }
            Graphics.ExecuteCommandBuffer(stream);
            settled=t>=3.4f;
        }
        public void Dispose(){
            if(output)output.texture=null;
            stream.Release();target.Release();Object.Destroy(target);
            Object.Destroy(material);Object.Destroy(leaf);
        }
    }
}
