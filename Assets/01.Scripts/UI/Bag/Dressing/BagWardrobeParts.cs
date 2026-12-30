using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;
namespace GameLab.UI {
    // 캐릭터별 장식만 독립적으로 움직인다. 가방의 접힘과 배치는 TalkingBag을 따른다.
    public sealed class BagWardrobeParts : MaskableGraphic {
        [System.Serializable] public class Part {
            public string name;
            public int x,y,sx,sy,w,h,px,py;
        }
        [System.Serializable] public class Plan {
            public float strip,d;
            public int width,height,lifted;
            public Part[] pts;
        }
        Texture2D atlas;
        Plan plan;
        string id;
        TalkingBag owner;
        float seconds,age,impulse,sign;
        bool quiet;
        public override Texture mainTexture=>atlas?atlas:Texture2D.whiteTexture;
        internal int Count=>plan?.pts?.Length??0;
        internal static bool Built(string key)=>key is "hero" or "clock" or "spell" or "lucia" or "fury" or "shade";
        internal static BagWardrobeParts Make(TalkingBag bag){
            var go=new GameObject("Articulated details",typeof(RectTransform),typeof(CanvasRenderer));
            var tr=(RectTransform)go.transform;
            tr.SetParent(bag.rig,false);tr.anchorMin=tr.anchorMax=tr.pivot=Vector2.up;
            tr.anchoredPosition=Vector2.zero;tr.sizeDelta=new Vector2(480,682);
            var g=go.AddComponent<BagWardrobeParts>();g.raycastTarget=false;g.owner=bag;return g;
        }
        internal void Fit(string key){
            id=key;
            var json=Resources.Load<TextAsset>(BagLook.Path+"Wardrobe/plan_"+id);
            plan=JsonUtility.FromJson<Plan>(json.text);
            atlas=Resources.Load<Texture2D>(BagLook.Path+"Wardrobe/parts_"+id);
            if(!atlas||atlas.width!=plan.width||atlas.height!=plan.height||Count==0)throw new System.Exception("Part texture "+key);
            enabled=true;seconds=0;age=20;sign=1;impulse=0;quiet=false;SetAllDirty();
        }
        internal void StartMove(BagAcoustics.Cue cue,bool browse){
            if(!enabled)return;
            age=0;
            sign=cue is BagAcoustics.Cue.Close or BagAcoustics.Cue.Leave?-1:1;
            impulse=browse?.36f:cue switch {BagAcoustics.Cue.Enter=>1.13f,BagAcoustics.Cue.Open=>1,BagAcoustics.Cue.Close=>.79f,BagAcoustics.Cue.Leave=>.57f,_=>.63f};
        }
        internal void Step(float dt,bool still){
            if(!enabled||quiet&&still)return;
            quiet=still;
            if(!still){age+=dt;seconds=Repeat(seconds+dt,3600);}
            SetVerticesDirty();
        }
        float Osc(float delay,float omega,float damping){
            float v=age-delay;
            return v<=0 || v>1.6f || quiet?0:sign*impulse*Exp(-v*damping)*Sin(v*omega);
        }
        float Pulse(float from,float span){
            float q=Clamp01((age-from)/span);
            return quiet ? 0:impulse*Sin(PI*q)*Sin(PI*q);
        }
        protected override void OnPopulateMesh(VertexHelper mesh){
            mesh.Clear();
            if(plan==null||!atlas||!owner||owner.FittingPose==null)return;
            float t=seconds;
            float f=quiet?0:1;
            float drive=Pulse(0,.72f);
            float open=1-owner.FittingPose.Fold/TalkingBag.FoldTravel;
            float gaze=owner.face.Pose.gaze.x;
            foreach(var part in plan.pts){
                float roll=0,turn=0,tip=0,dx=0,dy=0;
                int r=part.name.EndsWith("R")?1:-1;
                float light=0;
                switch(id){
                  case "hero":
                    float sweep=.09f*Sin(2.24f*t)*f+.024f*Sin(t*4)*f+.15f*Osc(0,10,3.7f);
                    switch(part.name){
                       case "scarfBack":roll=sweep*.58f;tip=sweep*.8f;break;
                       case "scarf":roll=.026f*Sin(2*t-1)*f+.13f*Osc(.047f,10,4.4f);tip=sweep;break;
                       case "paper":roll=.012f*Sin(t*2)*f+.044f*Osc(.02f,12,3.8f);dy=-9*drive+4*Osc(.25f,14,3.2f);turn=.16f*drive;break;
                       case "rose":roll=.027f*Sin(t*1.9f)*f+.027f*gaze*f+.32f*Osc(.075f,11,4.3f);tip=-.13f*drive;break;
                       default:roll=r*.029f*Osc(.11f,13,3.8f);dy=3*Osc(.11f,15,4);turn=r*.12f*drive;break;
                    }
                    break;
                  case "clock":
                    if(part.name=="lens"){
                       roll=.045f*owner.face.Pose.gaze.y*f+.012f*Sin(t*2)*f;turn=.14f*gaze*f;dy=-4*drive;
                    }else{
                       int j=part.name.StartsWith("crown")?0:1+part.name[5]-'0';
                       float delay=.049f*(sign>0?j:3-j);
                       float tail=Osc(delay,21,5.6f);
                       float shift=Pulse(delay,.39f);
                       roll=r*(.092f*tail-.049f*shift+.0057f*Sin(t*(1.72f+.018f*j)+j*.51f)*f);
                       turn=r*(.185f*shift+.059f*tail);dy=5*tail;
                    }
                    break;
                  case "spell":
                    if(part.name=="leafFore"){
                       float edge=Pulse(.041f,.57f)+.11f*f*Pow(Max(0,Sin(t*1.43f)),3);
                       turn=.77f*edge;tip=-.31f*edge;roll=-.24f*edge;dx=7*edge;dy=-23*edge;light=.18f*edge;
                    }else if(part.name=="ember"){
                       roll=.011f*Sin(4.1f*t)*f-.038f*Osc(.04f,15,4);tip=.078f*Sin(t*3)*f;
                    }else turn=.12f*drive;
                    break;
                  case "lucia":
                    if(part.name.StartsWith("wing")){
                       float spread=.014f*Sin(2.4f*t)*f+.139f*Pulse(.038f,.58f)+.074f*Osc(.21f,14,3.3f);
                       roll=-r*spread;turn=r*.31f*drive;tip=spread*.83f;dy=3*Sin(2.4f*t)*f-17*spread;
                    }else if(part.name.StartsWith("toe")){roll=r*(.023f*Sin(t*1.55f)*f+.11f*Osc(.28f,8,3));turn=.14f*drive;}
                    else if(part.name=="bud"){roll=.014f*Sin(2.2f*t)*f+.112f*Osc(0,13.1f,3.1f);tip=.185f*drive;dy=-6*drive;}
                    else{roll=.012f*Sin(1.4f*t)*f+.028f*Osc(.08f,13,4);turn=-.07f*drive;tip=.1f*drive;}
                    break;
                  case "fury":
                    if(part.name=="edge"){roll=.029f*Osc(0,18,5);tip=.12f*drive;}
                    else{roll=.008f*Sin(t*1.8f)*f+.018f*Osc(.014f,16,5);tip=.065f*drive;}
                    break;
                  case "shade":
                    float air=.031f*Sin(2.9f*t)*f+.014f*Sin(t*4.3f)*f+.136f*Osc(.033f,9,3.5f);
                    if(part.name=="tailTop"){roll=-air;tip=.049f*Sin(t*2.71f)*f+.09f*drive;turn=.041f*drive;}
                    else if(part.name=="tail"){roll=.029f*Cos(2.82f*t)*f-.137f*Osc(.14f,9.3f,3.2f);tip=air*1.32f;}
                    else{roll=.015f*Sin(t*1.89f)*f+.074f*Osc(.022f,8.7f,3.69f);turn=air*.72f;tip=.11f*drive;}
                    break;
                }
                DrawPlate(mesh,part,roll,turn,tip,dx,dy,light);
            }
        }
        void DrawPlate(VertexHelper mesh,Part p,float roll,float turn,float tip,float dx,float dy,float shade){
            var r=Quaternion.Euler(tip*Rad2Deg,turn*Rad2Deg,roll*Rad2Deg);
            bool foot=p.py>1190;
            float fold=foot?owner.FittingPose.Fold:0;
            float value=1-shade-.24f*(1-Cos(tip)*Cos(turn));
            var ink=(Color32)new Color(value,value,value,1);
            int nx=Clamp(CeilToInt(p.w/44f),2,17);
            int ny=Clamp(CeilToInt(p.h/38f),2,14);
            int start=mesh.currentVertCount;
            for(int row=0;row<=ny;row++){
                float sy=row*p.h/(float)ny;
                for(int col=0;col<=nx;col++){
                    float sx=col*p.w/(float)nx;
                    var a=r*new Vector3(p.sx+sx-p.px,p.sy+sy-p.py,0);
                    Vector2 home=new Vector2(240+(p.px+a.x+dx-512)/plan.d,228.6f+(p.py+a.y+dy-plan.strip)/plan.d-fold);
                    var q=owner.FittingPose.Warp(home);
                    mesh.AddVert(new Vector3(q.x,-q.y,0),ink,new Vector2((p.x+sx)/plan.width,1-(p.y+sy)/plan.height));
                    if(col>0&&row>0){
                       int j=start+row*(nx+1)+col;
                       mesh.AddTriangle(j-nx-2,j-nx-1,j);
                       mesh.AddTriangle(j-nx-2,j,j-1);
                    }
                }
            }
        }
    }
}
