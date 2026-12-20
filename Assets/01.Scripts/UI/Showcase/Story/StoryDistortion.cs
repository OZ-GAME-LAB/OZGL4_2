using System;
using UnityEngine;
using Object = UnityEngine.Object;
using Cue = GameLab.UI.BagStory.Cue;

namespace GameLab.UI
{
    // Fronkon Games Glitches: Distortions 1.1.0. 원본 패스를 배경 한 장에만 적용한다.
    internal sealed class StoryDistortion : IDisposable
    {
        const int Solid=16, ScreenBlend=15; // 패키지 ColorBlends 값
        readonly Material pass;
        readonly Cue cue;
        readonly float duration;
        readonly Texture2D source;
        readonly RenderTexture frame;
        float age;
        internal RenderTexture Frame=>frame;

        internal static StoryDistortion Create(Texture2D image,Cue cue,bool split=false)
        {
            string effect=cue switch{
                Cue.Door=>"Gravity",
                Cue.Rain or Cue.Memory=>"Raining",
                _=>"Tremors"
            };
            var shader=Resources.Load<Shader>("Shaders/GlitchesDistortions"+effect+"_URP");
            var noise=effect=="Raining"?Resources.Load<Texture2D>("Textures/Noise"):null;
            if(!shader || !shader.isSupported || (effect=="Raining" && !noise))return null;
            return new StoryDistortion(image,cue,shader,noise,split);
        }

        StoryDistortion(Texture2D image,Cue cue,Shader shader,Texture2D noise,bool split)
        {
            source=image;
            this.cue=cue;
            duration=cue switch{
                Cue.Echo=>.36f,Cue.Scratch=>.44f,Cue.Seize=>.72f,Cue.Swallow=>1.05f,
                Cue.Door=>1.28f,Cue.Rain=>float.PositiveInfinity,Cue.Memory=>1.65f,_=>0
            };
            pass=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
            pass.SetFloat("_Contrast",1);
            pass.SetFloat("_Gamma",1);
            pass.SetFloat("_Saturation",1);
            if(cue==Cue.Door){
                // 갈라지는 옆솔기와 별의 위치를 각각 기준으로 삼는다.
                pass.SetVector("_Center",split?new Vector4(-.343f,-.035f,0,0):new Vector4(-.062f,.024f,0,0));
                pass.SetFloat("_Strength",split?2.53f:2.05f);
                pass.SetFloat("_CoronaStrength",.19f);
                pass.SetColor("_CoronaTint",new Color(1f,.70f,.36f,.43f));
                pass.SetInt("_CoronaBlend",ScreenBlend);
                pass.SetColor("_CoreTint",new Color(1f,.84f,.56f,.5f));
                pass.SetInt("_CoreBlend",ScreenBlend);
            }else if(noise){
                pass.SetTexture("_NoiseTex",noise);
                pass.SetInt("_Blend",Solid);
                pass.SetFloat("_Density",.112f);
                pass.SetFloat("_Speed",.074f);
                pass.SetFloat("_Strength",107f);
                pass.SetColor("_Tint",new Color(.48f,.77f,1f));
                pass.SetFloat("_Saturation",.88f);
            }else{
                pass.SetInt("_Blend",Solid);
                // v1.1.0은 같은 좌표를 한 번 더 더한다. 샘플 반경 0에서 밝기가 두 배라 절반으로 보정한다.
                pass.SetInt("_Samples",0);
                pass.SetVector("_Tint",cue==Cue.Echo?new Vector4(.5f,.5f,.5f,1):new Vector4(.5f,.41f,.39f,1));
                pass.SetFloat("_Amplitude",cue==Cue.Swallow?2.85f:2.1f);
                pass.SetFloat("_Frequency",.72f);
                pass.SetVector("_Speed",new Vector4(34,23,0,0));
            }
            float scale=Mathf.Min(1,1920f/image.width);
            frame=new RenderTexture(Mathf.RoundToInt(image.width*scale),Mathf.RoundToInt(image.height*scale),0,RenderTextureFormat.ARGB32){
                name="Story "+cue,hideFlags=HideFlags.HideAndDontSave,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear
            };
        }

        internal bool Draw(float delta)
        {
            age+=delta;
            if(age>=duration)return false;
            float t=age/duration;
            if(cue==Cue.Door){
                float open=Mathf.SmoothStep(0,1,t);
                pass.SetFloat("_Radius",.025f+.36f*open);
                pass.SetFloat("_Brightness",.019f*open);
                pass.SetFloat("_Intensity",.44f*Mathf.Sin(Mathf.PI*t));
            }else if(cue is Cue.Rain or Cue.Memory){
                float rain=cue==Cue.Rain?Mathf.SmoothStep(0,.43f,age/.55f):Mathf.SmoothStep(.31f,0,t);
                pass.SetFloat("_Intensity",rain);
            }else{
                if(cue==Cue.Swallow)t=Mathf.Clamp01((age-.43f)/.62f);
                float hit=cue switch{Cue.Echo=>.004f,Cue.Scratch=>.007f,Cue.Seize=>.009f,_=>.013f};
                float pulse=Mathf.SmoothStep(0,1,t/.12f)*(1-t)*(1-t);
                if(cue==Cue.Seize)pulse+=.4f*Mathf.Exp(-110*(t-.52f)*(t-.52f));
                pass.SetVector("_Strength",new Vector4(hit*pulse,hit*.65f*pulse,0,0));
                pass.SetFloat("_Intensity",.93f*Mathf.SmoothStep(0,1,pulse*3));
            }
            var previous=RenderTexture.active;
            bool srgb=GL.sRGBWrite;
            try{
                GL.sRGBWrite=frame.sRGB;
                Graphics.Blit(source,frame,pass,0);
            }finally{
                RenderTexture.active=previous;
                GL.sRGBWrite=srgb;
            }
            return true;
        }

        public void Dispose()
        {
            frame.Release();
            Object.Destroy(frame);
            Object.Destroy(pass);
        }
    }
}
