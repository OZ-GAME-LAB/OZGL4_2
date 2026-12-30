using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using OZGL4.BattleCore;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    // 가방의 두 칸 안에서만 그린다. 도감과 공격에 쓰는 실제 면과 사슬을 한 장의 깊이 버퍼에 합친다.
    internal sealed class WagerMark : RawImage
    {
        const int Height = 160;
        static readonly int PoseKey = Shader.PropertyToID("_Pose");
        static readonly int BeatKey = Shader.PropertyToID("_Beat");
        static readonly int LightKey = Shader.PropertyToID("_LightPass");
        static readonly int BendKey = Shader.PropertyToID("_Bend");
        static readonly int EndsKey = Shader.PropertyToID("_Ends");
        static readonly int FieldKey = Shader.PropertyToID("_DiceAuraField");
        static readonly int ShellKey = Shader.PropertyToID("_Shell");
        static readonly int CastKey = Shader.PropertyToID("_Cast");
        static readonly int FocusKey = Shader.PropertyToID("_Focus");
        static Shader enamel, aura;
        Image icon;
        Mesh ruby, ivory, pair;
        Material finish, auraMaterial;
        MaterialPropertyBlock props;
        RenderTexture face, lit;
        CommandBuffer buffer;
        int grade, lastFrame = -1;
        BattlePack.Dice dice, previous;
        bool lastCast;

        internal static WagerMark Create(Image icon)
        {
            var obj = new GameObject("사슬 주사위", typeof(RectTransform), typeof(CanvasRenderer));
            var tr = (RectTransform)obj.transform;
            tr.SetParent(icon.rectTransform,false);
            tr.anchorMin=tr.anchorMax=Vector2.one*.5f;
            var mark=obj.AddComponent<WagerMark>();
            mark.icon=icon;
            mark.raycastTarget=false;
            return mark;
        }

        internal static Quaternion Align(int side,int value)
        {
            // 두 모델의 기본 정면은 각각 5와 2다.
            return (side<0 ? value : 7-value) switch {
                1=>Quaternion.AngleAxis(90,Vector3.up),
                2=>Quaternion.AngleAxis(180,Vector3.up),
                3=>Quaternion.AngleAxis(-90,Vector3.right),
                4=>Quaternion.AngleAxis(90,Vector3.right),
                6=>Quaternion.AngleAxis(-90,Vector3.up),
                _=>Quaternion.identity
            };
        }

        internal static Material Finish(Material source,bool flying)
        {
            if(!enamel)enamel=Resources.Load<Shader>("GameLab/DiceInlay");
            if(!enamel || !enamel.isSupported || !source)return null;
            var mat=new Material(enamel){hideFlags=HideFlags.HideAndDontSave};
            mat.mainTexture=source.mainTexture;
            mat.SetTexture("_SurfaceTex",source.GetTexture("_SurfaceTex"));
            mat.SetTexture("_NormalTex",source.GetTexture("_NormalTex"));
            mat.SetFloat("_Flying",flying?1:0);
            return mat;
        }

        internal bool Bind(BagEntry entry,BattlePack.Dice value)
        {
            var lib=entry.diceLibrary;
            var art=entry.appearance;
            if(!lib || !lib.rubyDie || !lib.ivoryDie || art==null || !art.model || !art.modelMaterial)return false;
            if(!finish){
                finish=Finish(art.modelMaterial,false);
                if(!finish)return false;
                props=new MaterialPropertyBlock();
                if(!aura)aura=Resources.Load<Shader>("GameLab/DiceAura");
                if(aura && aura.isSupported)
                    auraMaterial=new Material(aura){hideFlags=HideFlags.HideAndDontSave};
            }
            ruby=lib.rubyDie;
            ivory=lib.ivoryDie;
            pair=art.model;
            previous=dice.red>0 && enabled ? dice : new BattlePack.Dice(5,24);
            dice=value;
            grade=dice.Grade;
            lastFrame=-1;
            enabled=true;
            return true;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if(buffer!=null){buffer.Release();buffer=null;}
            texture=null;
            if(auraMaterial)auraMaterial.SetTexture(ShellKey,null);
            if(lit){lit.Release();Destroy(lit);lit=null;}
            if(face){face.Release();Destroy(face);face=null;}
        }

        protected override void OnDestroy()
        {
            if(auraMaterial)Destroy(auraMaterial);
            if(finish)Destroy(finish);
            base.OnDestroy();
        }

        internal void Draw(float age, bool reduced, bool casting=false, float hit=0)
        {
            if(!enabled || !isActiveAndEnabled || !finish || !icon)return;
            var box=icon.rectTransform.rect;
            float cell=Min(box.width*.5f,box.height);
            if(cell<=0)return;
            Vector2 size=new Vector2(2*cell,cell);
            if(rectTransform.sizeDelta!=size)rectTransform.sizeDelta=size;
            if(icon.color!=color)color=icon.color;
            if(icon.material!=material)material=icon.material;
            if(!face){
                face=new RenderTexture(Height*2,Height,16,RenderTextureFormat.ARGB32) {
                    name="사슬 주사위",hideFlags=HideFlags.HideAndDontSave,
                    filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp,antiAliasing=2
                };
                buffer=new CommandBuffer{name="가방 주사위"};
                if(auraMaterial){
                    lit=new RenderTexture(Height*2,Height,0,RenderTextureFormat.ARGB32){
                        name="사슬 주사위 빛",hideFlags=HideFlags.HideAndDontSave,
                        filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp
                    };
                    auraMaterial.SetTexture(ShellKey,face);
                }
                // 설명창과 가방은 같은 결과를 쓴다. 투척용 모델에는 가방의 광원을 씌우지 않는다.
                texture=lit ? lit : face;
                lastFrame=-1;
            }
            // 가만히 있을 때는 광택이 지나가는 구간에만 다시 그린다.
            float period=grade==3?2.62f:grade==2?3.34f:4.8f;
            float time=reduced?1.56f:age;
            float sweep=Repeat(Max(0,time-.38f),period);
            bool rest=!casting && time>1.46f;
            bool still=reduced || (rest && (grade==0 || sweep>1.08f));
            int frame=still ? -2 : FloorToInt(time*(rest?30:60));
            if(lastFrame==frame && lastCast==casting && face.IsCreated() && (!lit || lit.IsCreated()))return;
            lastCast=casting;
            lastFrame=frame;
            buffer.Clear();
            buffer.SetRenderTarget(face);
            buffer.ClearRenderTarget(true,true,Color.clear);
            float beat=casting?Clamp01(time/Max(.001f,hit)):0;
            float pull=casting?WeaponMotion.Ease(0,.60f,beat)*(1-WeaponMotion.Ease(.60f,1,beat)):0;
            float kick=casting?Exp(-9*Abs(time-hit)):0;
            float landing=casting || reduced?0:Exp(-10*Abs(time-.394f));
            float phase=still?-1:casting?beat*1.46f-.13f:sweep;
            props.SetVector(LightKey,new Vector4(grade,phase,landing,kick));
            float slack=.046f+.054f*pull-.033f*kick+.028f*landing;
            // 한 번의 굴림에서 사슬에 빛이 흐르는 순간은 두 눈이 멈춘 직후 한 번뿐이다.
            float settleFlash=!reduced && !casting && !rest ? 1:0;
            props.SetVector(BendKey,new Vector4(slack,settleFlash,casting?1:0,0));
            Vector2 left=Die(-1,ruby,dice.red,previous.red);
            Vector2 right=Die(1,ivory,dice.ivory,previous.ivory);
            props.SetVector(EndsKey,new Vector4(left.x,left.y,right.x,right.y));
            props.SetVector(BeatKey,new Vector4(0,0,0,0));
            buffer.DrawMesh(pair,Matrix4x4.identity,finish,0,0,props);
            if(lit){
                float spin=casting || reduced ? 0 : 1-SmoothStep(0,1,time/.43f);
                auraMaterial.SetVector(CastKey,new Vector4(grade,phase,landing+kick,spin));
                auraMaterial.SetFloat(FocusKey,rest?0:1);
                // 두 칸 안의 실제 윤곽에서만 빛을 퍼뜨린다. 중간 마스크는 이 프레임에만 필요하다.
                buffer.GetTemporaryRT(FieldKey,Height*2,Height,0,FilterMode.Bilinear,
                    RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
                buffer.Blit(face,FieldKey,auraMaterial,0);
                buffer.Blit(FieldKey,lit,auraMaterial,1);
                buffer.ReleaseTemporaryRT(FieldKey);
            }
            Graphics.ExecuteCommandBuffer(buffer);

            Vector2 Die(int side,Mesh shell,int value,int prior)
            {
                float local=time-(side>0?.048f:0);
                float u=casting || reduced ? 1:Clamp01(local/.406f);
                float airborne=Sin(PI*u);
                float travel=WeaponMotion.Ease(0,.96f,u);
                float bounce=Sin(PI*u*3)*airborne;
                float settle=Max(0,local-.336f);
                float rock=casting || reduced || local>.80f ? 0 : Sin(42*settle)*Exp(-11*settle);
                float impact=casting?Max(0,time-hit):0;
                float response=Sin(29*impact)*Exp(-10*impact);
                float pressure=grade*.018f+.045f;
                float x=.477f+.046f*airborne+.006f*rock-pressure*pull+.057f*kick+.025f*response;
                float y=.036f*bounce-.009f+.014f*rock+side*(.052f*pull-.029f*response);
                var centre=new Vector2(x*side,y);
                var orient=Quaternion.Slerp(Align(side,prior),Align(side,value),travel);
                var spin=Quaternion.AngleAxis(360*side*travel,new Vector3(.76f,side,.28f));
                var tilt=Quaternion.Euler(-10+8*rock+11*pull,side*(13+13*pull-12*kick),side*(-3.4f-12*pull+7*response-4*rock));
                var rot=tilt*spin*orient;
                // 투영된 상자의 가장자리가 두 칸의 안쪽 여백을 넘지 않도록 회전 중의 크기만 줄인다.
                var m=Matrix4x4.Rotate(rot);
                float h=Abs(m.m10)+Abs(m.m11)+Abs(m.m12);
                float w=Abs(m.m00)+Abs(m.m01)+Abs(m.m02);
                float fitY=(.475f-Abs(y))*2/h;
                float fitX=Min(x-.018f,.964f-x)*2/w;
                float width=Min(.688f-.104f*airborne-.048f*pull+.022f*kick,Min(fitX,fitY));
                float scale=width/shell.bounds.size.x;
                props.SetMatrix(PoseKey,Matrix4x4.TRS(centre,rot,Vector3.one*scale));
                props.SetVector(BeatKey,new Vector4(side,value,u,casting?pull:0));
                buffer.DrawMesh(shell,Matrix4x4.identity,finish,0,0,props);
                return centre;
            }
        }

        internal static void Stroke(VertexHelper vh,Vector2 a,Vector2 b,float half,Color ink,float alpha)
        {
            int k = vh.currentVertCount;
            ink.a = alpha;
            Vector2 n = Vector2.Perpendicular((b-a).normalized)*half;
            vh.AddVert(a-n,ink,Vector2.zero);
            vh.AddVert(a+n,ink,Vector2.zero);
            vh.AddVert(b+n,ink,Vector2.zero);
            vh.AddVert(b-n,ink,Vector2.zero);
            vh.AddTriangle(k,k+1,k+2);
            vh.AddTriangle(k,k+2,k+3);
        }
    }
}
