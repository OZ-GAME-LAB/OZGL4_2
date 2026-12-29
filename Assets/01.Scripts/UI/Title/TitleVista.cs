using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using System.Collections.Generic;

namespace GameLab.UI
{
    // Uses the existing Road image so the title keeps its own entrance, raycasts and menu.
    [DisallowMultipleComponent, RequireComponent(typeof(UnityEngine.UI.RawImage))]
    public sealed class TitleVista : MonoBehaviour
    {
        [SerializeField] Material artwork;
        UnityEngine.UI.RawImage road;
        UiRoot root;
        Texture previous;
        Material ink;
        RenderTexture canvas;
        Mesh mesh;
        CommandBuffer draw;
        readonly List<GameObject> hidden = new();
        bool spring, still;
        float clock, touched, lastTurn, lastInput;
        Vector2 look, gaze;
        Vector3 tilt, velocity;
        Vector3 elastic, impulse;
        static readonly int Bounce = Shader.PropertyToID("_Bounce");
        static readonly int Motion=Shader.PropertyToID("_Motion"), Face=Shader.PropertyToID("_Face"),
            Pose=Shader.PropertyToID("_Pose"), Hooks=Shader.PropertyToID("_Hooks");

        public void Show(Material design)
        {
            if (artwork==design && ink) return;
            Release();
            artwork=design;
            if (artwork && isActiveAndEnabled) Begin();
        }

        void OnEnable() { if (artwork) Begin(); }
        void OnDisable() => Release();

        void Begin()
        {
            road=GetComponent<UnityEngine.UI.RawImage>();
            root=GetComponentInParent<UiRoot>();
            previous=road.texture;
            spring=artwork.GetFloat("_Spring")>.5f;
            try
            {
                ink=new Material(artwork) { hideFlags=HideFlags.DontSave };
                mesh=BuildMesh(spring);
                canvas=new RenderTexture(1920,1080,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB)
                {
                    name="Title painting", hideFlags=HideFlags.DontSave, antiAliasing=2,
                    wrapMode=TextureWrapMode.Clamp, filterMode=FilterMode.Bilinear
                };
                if(!canvas.Create()) throw new System.InvalidOperationException("Could not create the title texture.");
                draw=new CommandBuffer {name="Title painting"};
                draw.SetRenderTarget(canvas);
                draw.ClearRenderTarget(false,true,Color.black);
                draw.DrawMesh(mesh,Matrix4x4.identity,ink,0,0);
                foreach(string path in new[]{"Moon","Sunset","Eye","Brass","Embers"})
                {
                    if(path=="Embers" && spring)continue;
                    var part=path=="Embers" ? transform.parent.parent.Find(path) : transform.parent.Find(path);
                    if(!part || !part.gameObject.activeSelf)continue;
                    hidden.Add(part.gameObject);
                    part.gameObject.SetActive(false);
                }
                look=Vector2.zero;
                tilt=new Vector3(.13f,.103f,-.518f);
                velocity=Vector3.zero;
                elastic=impulse=Vector3.zero;
                lastTurn=0;
                touched=lastInput=-100;
                still=root && root.reduceMotion;
                clock=still?2:0;
                gaze=spring?new Vector2(438,462):new Vector2(573,342);
                Paint(0,false,Vector2.zero);
                road.texture=canvas;
            }
            catch { Release(); throw; }
        }

        void Release()
        {
            if(road && canvas && road.texture==canvas)road.texture=previous;
            foreach(var part in hidden)if(part)part.SetActive(true);
            hidden.Clear();
            draw?.Release();
            draw=null;
            if(canvas){canvas.Release();Destroy(canvas);}
            if(mesh)Destroy(mesh);
            if(ink)Destroy(ink);
            canvas=null;mesh=null;ink=null;
        }

        // The same indexed geometry stays on the GPU. Positions encode (u,v,part).
        // The shader projects the rounded leather shell, ribbon strips and rim in title space.
        static Mesh BuildMesh(bool well)
        {
            var vertices=new List<Vector3>(8500);
            var indices=new List<int>(47000);
            void Patch(int id,int w=1,int h=1)
            {
                for(int row=0;row<=h;row++)for(int col=0;col<=w;col++)
                {
                    int i=vertices.Count;
                    vertices.Add(new Vector3(col/(float)w,row/(float)h,id));
                    if(row==0 || col==0)continue;
                    indices.Add(i-w-2);indices.Add(i-w-1);indices.Add(i);
                    indices.Add(i);indices.Add(i-1);indices.Add(i-w-2);
                }
            }
            Patch(0);
            if(!well)
            {
                // Sky, mountain cloud, separate layers of maple and the lamp on its chain.
                for(int k=46;k<57;k++)Patch(k);
                Patch(57,76,2);Patch(58);Patch(59);
                for(int k=40;k<44;k++)Patch(k,39,5);
                Patch(45,29,17);Patch(44,49,23);
                Patch(80);Patch(81,12,18);Patch(82);
                for(int k=60;k<77;k++)Patch(k);
            }
            for(int k=0;k<5;k++) if(k%3!=0)Patch(30+k,6,6);
            Patch(1);
            if(well){Patch(20);Patch(21,96);Patch(22);Patch(23);}
            Patch(2,72,64);
            for(int k=3;k<=5;k++)Patch(k,9,12);
            if(!well)
            {
                Patch(10,161,19);
                Patch(11,128);Patch(12,128);
                Patch(15,12,10);
                Patch(83);
            }
            Patch(30,6,6);Patch(33,6,6);
            if(!well)for(int k=77;k<80;k++)Patch(k);
            var result=new Mesh {name="Title relief",hideFlags=HideFlags.DontSave};
            result.SetVertices(vertices);
            result.SetTriangles(indices,0);
            result.UploadMeshData(true);
            return result;
        }

        void LateUpdate()
        {
            if(!ink || (root && root.CapturesGameInput))return;
            bool reduced=root && root.reduceMotion;
            if(reduced && still && canvas.IsCreated())return;
            if(!canvas.IsCreated() && !canvas.Create()){Release();return;}
            still=reduced;
            if(still)
            {
                clock=2;
                touched=lastInput=-100;
                look=Vector2.zero;
                tilt=new Vector3(.13f,.103f,-.518f);
                velocity=Vector3.zero;
                elastic=impulse=Vector3.zero;
                lastTurn=0;
                gaze=spring?new Vector2(438,462):new Vector2(573,342);
                Paint(0,false,Vector2.zero);
                return;
            }
            var pointer=Pointer.current;
            Vector2 pos=Vector2.zero;
            var ui=road.canvas;
            Camera cam=ui && ui.renderMode!=RenderMode.ScreenSpaceOverlay?ui.worldCamera:null;
            var rect=road.rectTransform;
            bool tracking=pointer!=null && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                rect,pointer.position.ReadValue(),cam,out pos) && rect.rect.Contains(pos);
            if(tracking)
            {
                pos=Rect.PointToNormalized(rect.rect,pos);
                pos=new Vector2(pos.x*1920,(1-pos.y)*1080);
                if(pointer.delta.ReadValue().sqrMagnitude>.01f || pointer.press.wasPressedThisFrame) lastInput=clock;
                if(pointer.press.wasPressedThisFrame && (spring
                    ? (pos.x>1190 && pos.y>170 && pos.y<700) || (pos-new Vector2(1117,690)).sqrMagnitude<9800
                    : OnLeather(pos))) Tap(pos);
            }
            // Offline captures have a fixed timestep even when a frame stalls on GPU readback.
            float step=Time.captureDeltaTime>0 ? Time.captureDeltaTime : Time.unscaledDeltaTime;
            Paint(Mathf.Min(.05f,step),tracking && clock-lastInput<3.4f,pos);
        }

        // The hit area follows the rounded body and the leather handle. The pier, lamp and sky
        // between the straps are outside it. No extra UI raycast target sits over the menu.
        bool OnLeather(Vector2 pos)
        {
            if (pos.y < 283 || pos.y > 891) return false;
            if (pos.y < 387)
            {
                var h = (pos - new Vector2(1374, 387)) / new Vector2(111, 76);
                return h.sqrMagnitude > .52f && h.sqrMagnitude < 1.46f ||
                       (pos - new Vector2(1397, 319)).sqrMagnitude < 1570 ||
                       (pos - new Vector2(1538, 362)).sqrMagnitude < 2100;
            }
            var d = pos - new Vector2(1371, 642);
            float taper = 1 - .0007f * Mathf.Max(0, -d.y);
            d.x = Mathf.Abs(d.x - 13) / (291 * taper);
            d.y = Mathf.Abs(d.y) / 254;
            return Mathf.Pow(d.x, 3.56f) + Mathf.Pow(d.y, 3.46f) < 1.037f;
        }

        void Tap(Vector2 pos)
        {
            touched = clock;
            if (spring) return;
            float side = Mathf.Clamp((pos.x - 1387) / 225, -1, 1);
            float hit = Mathf.Clamp01((pos.y - 332) / 530);
            // A new press changes the velocity, never the position. This also bounds fast repeated taps.
            impulse.x = Mathf.Clamp(impulse.x * .3f + 22 - 3 * hit, 12, 24);
            impulse.y = Mathf.Clamp(impulse.y * .4f + side * 13 - 3, -16, 16);
            impulse.z = Mathf.Clamp(impulse.z * .35f + 5 + 8 * hit, -14, 16);
            velocity.x += .77f - side * .38f;
            velocity.y -= 1.21f + side * .51f;
            velocity.z -= .91f + side * .36f;
            velocity = Vector3.ClampMagnitude(velocity, 4.3f);
        }

        void SettleLeather(float step)
        {
            if (spring || (elastic.sqrMagnitude < .0000003f && impulse.sqrMagnitude < .00005f))
            {
                elastic = impulse = Vector3.zero;
                return;
            }
            // Substeps keep the oscillation independent of the menu frame rate.
            int steps = Mathf.Max(1, Mathf.CeilToInt(step * 180));
            float h = step / steps;
            for (int j = 0; j < steps; j++)
            {
                impulse.x += (-389 * elastic.x - 8.57f * impulse.x) * h;
                impulse.y += (-209 * elastic.y - 7.32f * impulse.y) * h;
                impulse.z += (168 * (elastic.x - elastic.z) - 7.92f * impulse.z) * h;
                elastic += impulse * h;
                elastic.x = Mathf.Clamp(elastic.x, -1.03f, 1.14f);
                elastic.y = Mathf.Clamp(elastic.y, -1.04f, 1.04f);
                elastic.z = Mathf.Clamp(elastic.z, -.96f, .96f);
            }
        }

        static float Blink(float x) => Mathf.Clamp01(1.18f-Mathf.Abs(x)*(x<0?14.5f:8.5f));

        void Paint(float dt,bool tracking,Vector2 pointer)
        {
            clock+=dt;
            SettleLeather(dt);
            float t=clock,age=t-touched;
            float pulse=age<4?Mathf.Sin(Mathf.Min(1,age*4)*1.57f)*Mathf.Exp(-age*1.43f):0;
            float kick=age<2.5f?Mathf.Sin(age*11.8f)*Mathf.Exp(-age*2.3f):0;
            var target=tracking?new Vector2(pointer.x/960-1,pointer.y/540-1):Vector2.zero;
            look=Vector2.Lerp(look,target,1-Mathf.Exp(-dt*3.6f));
            float wave=Mathf.Sin(t*1.545f+(spring ? .81f:0))*.82f+.18f*Mathf.Sin(3.09f*t+.3f);
            float turn=.007f*Mathf.Sin(t*1.43f)+.008f*look.x+.052f*kick-(spring ? .004f:.007f);
            if (!spring) turn += .019f * elastic.y - .026f * kick;
            float glance=(t+(spring ? .9f:0))%11.8f;
            bool away=glance>4.08f&&glance<5.88f||glance>8.52f&&glance<9.21f;
            Vector2 center=spring?new Vector2(1450,398):new Vector2(1330,455);
            var offset=pointer-center;
            float irisX=spring?438:573;
            float vertical=spring?3.8f+5.7f*Mathf.Sin(t*2.31f):-3.27f;
            if(tracking)
            {
                irisX=(spring?494:545.5f)+Mathf.Clamp(offset.x/530,-1,1)*(spring?68:76);
                vertical=Mathf.Clamp(offset.y/390,-1,1)*(spring?21:25);
            }
            else if(!spring && t%17.3f>3.32f && t%17.3f<5.36f)
            {
                float along=Mathf.SmoothStep(0,1,Mathf.Clamp01((t%17.3f-3.35f)/1.21f));
                irisX=478+76*along;
                vertical=-16+7*along;
            }
            else if(away){irisX=spring?540:498;vertical=spring?28:7;}
            if(spring && age<1.17f)
            {
                irisX=445+13*Mathf.Sin(age*3.8f);
                vertical=-25*Mathf.Sin(Mathf.PI*age/1.17f);
            }
            else if(!spring && age<.61f){irisX=511;vertical=11;}
            irisX+=2.26f*Mathf.Sin(t*2.78f)+2.5f*Mathf.Sin(t*1.2f);
            gaze.x=Mathf.Lerp(gaze.x,irisX,1-Mathf.Exp(-dt*13.7f));
            float mid=EyeCentre(gaze.x,spring);
            gaze.y=Mathf.Lerp(gaze.y,mid+vertical+2.69f*Mathf.Sin(t*3.53f),1-Mathf.Exp(-dt*15.4f));
            float u=(t+(spring ? .801f:0))%13.7f;
            float lid=Mathf.Max(Mathf.Max(Blink(u-2.27f),Blink(u-11.51f)),
                Mathf.Max(Blink(u-6.35f),Mathf.Max(Blink(u-6.695f)*.85f,Blink(age-.105f))));
            // Hinges lag the bag and settle independently after a tap.
            for(int i=0;i<3;i++)
            {
                float layer=i==0?17:i==1?19:20;
                float bias=i==0 ? .13f:i==1 ? .103f:-.518f;
                // The tassel lags the metal, which in turn lags the handle.
                float gust=spring?0:.047f*Mathf.Sin(1.63f*t-.57f*i)+.029f*Mathf.Sin(.73f*t-1.6f-.21f*i);
                float goal=bias+gust+.065f*Mathf.Sin(t*2.45f+layer*.33f)+.025f*Mathf.Sin(t*3.28f+.43f*layer)
                    -.95f*turn+wave*(i==2 ? .03f:.023f)+kick*(i==0 ? .27f:-.21f);
                goal+=(i==0 ? .123f:i==1 ? -.171f:-.141f)*elastic.z;
                float v=velocity[i]-(turn-lastTurn)*.48f;
                v+=((i==0?87:i==1?64:71)*(goal-tilt[i])-v*6.6f)*dt;
                velocity[i]=v;
                tilt[i]+=v*dt;
            }
            lastTurn=turn;
            ink.SetVector(Motion,new Vector4(t,pulse,kick,Mathf.Clamp01(age/1.16f)));
            ink.SetVector(Face,new Vector4(gaze.x,gaze.y,lid*.997f,look.x));
            ink.SetVector(Pose,new Vector4(look.x,look.y,wave,turn));
            ink.SetVector(Hooks,tilt);
            ink.SetVector(Bounce, new Vector4(elastic.x, elastic.y, elastic.z, Mathf.Clamp(impulse.x / 22, -1, 1)));
            Graphics.ExecuteCommandBuffer(draw);
        }

        static readonly float[] LakeMid={406,404,396.5f,385,372,358,344.5f,332,321,313.5f,316};
        static readonly float[] SpringMid={493,496.5f,493.5f,483,469,452,432.5f,413,397,379,331};
        static float EyeCentre(float x,bool well)
        {
            float index=Mathf.Clamp((x-(well?348:384))*10/(well?292:323),0,9.999f);
            int i=(int)index;
            var samples=well?SpringMid:LakeMid;
            return Mathf.Lerp(samples[i],samples[i+1],index-i);
        }
    }
}
