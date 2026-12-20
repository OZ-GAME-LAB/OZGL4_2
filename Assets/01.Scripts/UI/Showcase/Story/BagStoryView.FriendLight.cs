using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace GameLab.UI
{
    public sealed partial class BagStoryView
    {
        FriendLight friendLight;

        // 컷이 바뀔 때는 대사를 기다린 시간을 버리고 그 동작의 시계로 돌아간다.
        void UpdateFriendLight(bool still)
        {
            // 13층의 결말 값은 눈을 뜬 뒤에 정해진다. 이 네 컷은 고백을 들은 경로에만 있다.
            bool thread=floor==13 && shot is ("goldPull" or "goldAlarm" or "goldFalter" or "goldFade");
            bool lining=floor==15 && story.Final=="bread" && (HoldingBite || shot=="holdOpen");
            bool coin=floor==15 && story.Final=="bread" && shot=="bakery" && payment &&
                beat.gesture==BagStory.Gesture.Coin && spokenTime>1.16f && spokenTime<1.68f;
            if(still || (!thread && !lining && !coin) || story.Hunt || !air || !clasp){
                StopFriendLight();
                return;
            }
            // 손을 뻗어 기다리는 동안에는 균열이 생기지 않는다. 실제 자수가 뜯길 때부터 빛이 샌다.
            float t=shot switch{
                "bakery" => spokenTime,
                "goldPull" => Mathf.Min(shotTime,2.8f),
                "goldAlarm" => 2.9f+Mathf.Min(shotTime,4.47f),
                "goldFalter" => 7.38333f+Mathf.Min(shotTime,2.68f),
                "goldFade" => 10.06667f+shotTime,
                "holdOpen" => 6.75f+shotTime,
                _ when contact>0 => 4.96667f+Mathf.Min(contact,1.78f),
                _ when pressStar>0 => 4.43333f+Mathf.Min(pressStar,.53f),
                _ => Mathf.Min(shotTime,4.43333f)
            };
            if((thread && t>12.8f) || (lining && (t<1.23f || t>9.06f))){
                StopFriendLight();
                return;
            }
            if(friendLight!=null && friendLight.Coin!=coin)StopFriendLight();
            friendLight??=new FriendLight(this,coin);
            friendLight.SetTime(thread,t,shot=="holdOpen");
        }

        void StopFriendLight()
        {
            friendLight?.Dispose();
            friendLight=null;
        }

        // 같은 프레임의 그림만 읽는다. 글자, 선택지, 버튼과 메인 카메라에는 패스를 걸지 않는다.
        sealed class FriendLight : IDisposable
        {
            const string Folder="GameLab/Story/ThreadLight/";
            const int Steps=6;
            readonly BagStoryView view;
            readonly Material bloom,light;
            readonly CommandBuffer commands;
            readonly Mesh triangle;
            readonly RawImage overlay;
            readonly RenderTexture plate,output;
            readonly RenderTexture[] down,up;
            readonly MaterialPropertyBlock block;
            readonly Graphic[] planes;
            Vector4 moment;
            int rendered=-1;
            bool firstLight;

            internal readonly bool Coin;
            internal FriendLight(BagStoryView owner,bool coin)
            {
                Coin=coin;
                view=owner;
                if(!SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf))return;
                var mk=Resources.Load<Shader>(Folder+"Effect/MKGlowSM45");
                var fx=Resources.Load<Shader>(Folder+"FriendLight");
                if(!mk || !fx || !mk.isSupported || !fx.isSupported)return;
                planes=new Graphic[]{owner.foundation,owner.loose,owner.foreground,owner.jaws,owner.clasp,owner.air};
                block=new MaterialPropertyBlock();
                commands=new CommandBuffer{name="Friendship · gold thread"};
                bloom=new Material(mk){hideFlags=HideFlags.HideAndDontSave};
                bloom.EnableKeyword("_MK_BLOOM");
                bloom.EnableKeyword("_MK_RENDER_PRIORITY_QUALITY");
                bloom.SetFloat("_SinglePassStereoScale",1);
                bloom.SetFloat("_BloomSpread",.94f);
                bloom.SetVector("_ResolutionScale",Vector4.one);
                light=new Material(fx){hideFlags=HideFlags.HideAndDontSave};
                triangle=new Mesh{name="Thread light",hideFlags=HideFlags.HideAndDontSave};
                triangle.vertices=new[]{new Vector3(-1,-1,0),new Vector3(3,-1,0),new Vector3(-1,3,0)};
                triangle.triangles=new[]{0,1,2};

                int width=Coin?384:Mathf.Clamp(Screen.width,960,1920);
                int height=width*9/16;
                RenderTexture Target(int level,RenderTextureFormat f=RenderTextureFormat.ARGBHalf)
                {
                    var map=RenderTexture.GetTemporary(width>>level,height>>level,0,f,RenderTextureReadWrite.Linear);
                    map.wrapMode=TextureWrapMode.Clamp;
                    map.filterMode=FilterMode.Bilinear;
                    return map;
                }
                plate=Target(0,RenderTextureFormat.ARGB32);
                output=Target(0);
                down=new RenderTexture[Steps+1];
                up=new RenderTexture[Steps];
                for(int i=0;i<=Steps;i++)down[i]=Target(i);
                for(int i=1;i<Steps;i++)up[i]=Target(i);

                var go=new GameObject("Thread light",typeof(RectTransform),typeof(CanvasRenderer),typeof(RawImage));
                overlay=go.GetComponent<RawImage>();
                overlay.raycastTarget=false;
                overlay.texture=output;
                if(SystemInfo.graphicsUVStartsAtTop)overlay.uvRect=new Rect(0,1,1,-1);
                var rt=overlay.rectTransform;
                var plane=Coin?owner.payment.transform:owner.air.transform;
                rt.SetParent(plane.parent,false);
                rt.SetSiblingIndex(plane.GetSiblingIndex()+1);
                if(Coin){
                    // 동전의 마지막 회전만 작은 창에서 계산한다. 가방이나 탁자는 광원에 넣지 않는다.
                    rt.anchorMin=rt.anchorMax=new Vector2(0,1);
                    rt.sizeDelta=new Vector2(384,216);
                    rt.anchoredPosition=new Vector2(974,-793);
                }else{
                    rt.anchorMin=Vector2.zero;rt.anchorMax=Vector2.one;
                    rt.offsetMin=rt.offsetMax=Vector2.zero;
                }
                // UGUI가 그 프레임의 손과 실 정점을 갱신한 뒤 합성한다.
                _=CanvasUpdateRegistry.instance;
                Canvas.willRenderCanvases+=Render;
            }

            internal void SetTime(bool gold,float t,bool opening)
            {
                moment=new Vector4(gold?13:15,t,Coin?1:0,0);
                firstLight=opening;
            }

            static Vector4 Tex(Texture t)=>new Vector4(1f/t.width,1f/t.height,t.width,t.height);

            void Draw(RenderTexture target,Material mat,int pass)
            {
                commands.SetRenderTarget(target,RenderBufferLoadAction.DontCare,RenderBufferStoreAction.Store);
                commands.SetViewport(new Rect(0,0,target.width,target.height));
                commands.DrawMesh(triangle,Matrix4x4.identity,mat,0,pass,block);
                block.Clear();
            }

            // CanvasRenderer의 UI 메시는 CPU 정점만 갖고 있어 독립 패스로 보낼 버퍼를 재사용한다.
            readonly Mesh[] layers=new Mesh[7];
            readonly List<Vector3> points=new(8200);
            readonly List<Color32> colors=new(8200);
            readonly List<Vector2> coords=new(8200);
            readonly List<int> faces=new(42000);

            void Layer(Graphic g,int index)
            {
                if(!g || !g.isActiveAndEnabled || g.canvasRenderer.cull || !g.mainTexture)return;
                var m=g.canvasRenderer.GetMesh();
                if(!m || m.vertexCount==0)return;
                var draw=layers[index];
                if(!draw){
                    draw=new Mesh{name="Stitch artwork "+index,hideFlags=HideFlags.HideAndDontSave};
                    draw.MarkDynamic();
                    layers[index]=draw;
                }
                m.GetVertices(points);
                m.GetColors(colors);
                m.GetUVs(0,coords);
                m.GetTriangles(faces,0);
                draw.Clear();
                draw.SetVertices(points);
                draw.SetColors(colors);
                draw.SetUVs(0,coords);
                draw.SetTriangles(faces,0,false);
                draw.bounds=m.bounds;
                block.SetTexture("_Layer",g.mainTexture);
                block.SetColor("_Tint",g.canvasRenderer.GetColor());
                var pose=overlay.rectTransform.worldToLocalMatrix*g.rectTransform.localToWorldMatrix;
                if(Coin)pose=Matrix4x4.Scale(new Vector3(5,5,1))*pose;
                block.SetMatrix("_Pose",pose);
                commands.DrawMesh(draw,Matrix4x4.identity,light,0,2,block);
                block.Clear();
            }

            void Render()
            {
                if(!view || !overlay || !view.Busy || rendered==Time.frameCount)return;
                rendered=Time.frameCount;
                commands.Clear();
                commands.SetRenderTarget(plate);
                commands.SetViewport(new Rect(0,0,plate.width,plate.height));
                commands.ClearRenderTarget(false,true,Color.clear);
                if(Coin)Layer(view.payment,0);
                else{
                    if(firstLight)Layer(view.background,6);
                    for(int i=0;i<planes.Length;i++)Layer(planes[i],i);
                }
                block.SetTexture("_Original",plate);
                block.SetVector("_Moment",moment);
                Draw(down[0],light,0);
                for(int i=1;i<=Steps;i++){
                    block.SetTexture("_BloomTex",down[i-1]);
                    block.SetVector("_BloomTex_TexelSize",Tex(down[i-1]));
                    Draw(down[i],bloom,1);
                }
                var tex=down[Steps];
                for(int i=Steps-1;i>=1;i--){
                    block.SetTexture("_BloomTex",tex);
                    block.SetVector("_BloomTex_TexelSize",Tex(tex));
                    block.SetTexture("_HigherMipBloomTex",down[i]);
                    block.SetVector("_HigherMipBloomTex_TexelSize",Tex(down[i]));
                    Draw(up[i],bloom,2);
                    tex=up[i];
                }
                block.SetTexture("_Original",plate);
                block.SetTexture("_CameraOpaqueTexture",plate);
                block.SetVector("_CameraOpaqueTexture_TexelSize",Tex(plate));
                block.SetVector("_Moment",moment);
                block.SetTexture("_Near",down[0]);
                block.SetTexture("_Aura",tex);
                block.SetTexture("_Far",up[4]);
                Draw(output,light,1);
                Graphics.ExecuteCommandBuffer(commands);
            }

            public void Dispose()
            {
                Canvas.willRenderCanvases-=Render;
                if(commands==null)return;
                if(overlay){
                    overlay.gameObject.SetActive(false);
                    overlay.texture=null;
                    Object.Destroy(overlay.gameObject);
                }
                commands.Dispose();
                foreach(var layer in layers)if(layer)Object.Destroy(layer);
                foreach(var t in down)RenderTexture.ReleaseTemporary(t);
                for(int i=1;i<Steps;i++)RenderTexture.ReleaseTemporary(up[i]);
                RenderTexture.ReleaseTemporary(plate);
                RenderTexture.ReleaseTemporary(output);
                Object.Destroy(bloom);
                Object.Destroy(light);
                Object.Destroy(triangle);
            }
        }
    }
}
