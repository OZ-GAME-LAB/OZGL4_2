using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class BattleItemCue
    {
        // 같은 모델의 주사위 두 개를 따로 회전시킨다. 공격 전의 눈은 명중 직전에 정면을 향한다.
        sealed class FlyingDie
        {
            readonly RawImage image;
            readonly InventoryMeshView model;
            readonly ItemAppearance art;
            readonly Material inlay;
            internal Vector2 position;
            internal FlyingDie(RectTransform parent, Mesh shell, Material material)
            {
                var obj = new GameObject(shell.name, typeof(RectTransform), typeof(CanvasRenderer),
                    typeof(RawImage), typeof(InventoryMeshView));
                image = obj.GetComponent<RawImage>();
                image.rectTransform.SetParent(parent, false);
                image.raycastTarget = image.maskable = image.enabled = false;
                model = obj.GetComponent<InventoryMeshView>();
                model.UseSmallTarget();
                inlay=WagerMark.Finish(material,true);
                art=new ItemAppearance { model=shell, modelMaterial=inlay?inlay:material };
            }

            internal void Release() { if(inlay)Object.Destroy(inlay); }
            internal void Hide() { if (image) image.enabled = false; }
            internal void Show(Vector2 point, int side, int face, float angle, float width, float alpha,int grade,float u)
            {
                if(inlay){
                    inlay.SetVector("_Beat",new Vector4(side,face,u,0));
                    inlay.SetVector("_LightPass",new Vector4(grade,u*.81f-.24f,0,.4f*Step(.78f,1,u)));
                }
                var align=WagerMark.Align(side,face);
                var tumble = Quaternion.AngleAxis(angle, new Vector3(-.58f, side, .27f));
                var tilt = Quaternion.Euler(-11, side*14, -side*9);
                position = point;
                image.rectTransform.localPosition = point;
                model.Show(art, tilt*tumble*align, width, true, new Color(1,1,1,alpha));
            }
        }

        FlyingDie ruby, ivory;
        protected override void OnDestroy()
        {
            ruby?.Release();
            ivory?.Release();
            base.OnDestroy();
        }
        Vector2 throwStart, throwEnd;
        float thrownSize, thrownAlpha;
        bool throwing;

        internal void AimDice(InventoryLibrary library, Vector3 impact, Vector3? hand)
        {
            if (!accepted || !bound || reduced || Id != 11034 || signature.dice.red == 0 ||
                !library || !library.rubyDie || !library.ivoryDie || entry.appearance?.modelMaterial == null) return;
            ruby ??= new FlyingDie(rectTransform,library.rubyDie,entry.appearance.modelMaterial);
            ivory ??= new FlyingDie(rectTransform,library.ivoryDie,entry.appearance.modelMaterial);
            throwEnd = rectTransform.InverseTransformPoint(impact);
            throwStart = hand.HasValue ? (Vector2)rectTransform.InverseTransformPoint(hand.Value)
                : throwEnd + new Vector2(-174,-68);
            throwStart = throwEnd + Vector2.ClampMagnitude(throwStart-throwEnd,420);
            throwing = true;
        }

        void HideDice()
        {
            throwing = false;
            thrownAlpha = 0;
            ruby?.Hide();
            ivory?.Hide();
        }

        const float ChestOffset = 24;
        float recoil;

        void CastDice(float t)
        {
            if (!throwing) return;
            var roll=signature.dice;
            int grade=roll.Grade;
            float u=Clamp01(t/ContactAt);
            recoil=Clamp01((t-ContactAt-.038f)/(.17f+grade*.052f));
            if(recoil>=1) { HideDice(); return; }
            thrownAlpha=Step(.052f,.192f,u)*(1-Step(.24f,.93f,recoil));
            if(thrownAlpha<.01f)return;
            if(contacts.Count!=0)throwEnd=rectTransform.InverseTransformPoint(contacts[0]);
            thrownSize=(19.5f+grade*3.7f)*(.62f+.38f*Step(.08f,.62f,u))*(1-.31f*recoil);
            float spin=180+grade*74;
            float rubySpin=spin*(1-Step(.06f,.86f,u))-42*recoil;
            float ivorySpin=-(spin+49)*(1-Step(.14f,1,u))+54*recoil;
            ruby.Show(FlightPoint(-1,u,recoil,grade),-1,roll.red,rubySpin,thrownSize,thrownAlpha,grade,u);
            ivory.Show(FlightPoint(1,u,recoil,grade),1,roll.ivory,ivorySpin,
                thrownSize*(.85f+.15f*Step(.68f,.982f,u)),thrownAlpha,grade,u);
        }

        // 먼저 던진 붉은 주사위가 제동을 걸면, 상아 주사위가 사슬 끝에서 반원을 그리며 따라붙는다.
        Vector2 FlightPoint(int side,float u,float recoilTime,int grade)
        {
            float f=Clamp01((u-.075f)/.925f);
            float reach=InverseLerp(0,.88f,f);
            float arc=4*reach*(1-reach);
            var strikePoint=throwEnd-Vector2.up*ChestOffset;
            float handed=strikePoint.x>=throwStart.x ? 1 : -1;
            float lead=1-Pow(1-reach,1.14f);
            float swing=Step(.22f,.988f,f);
            var centre=Vector2.Lerp(throwStart,strikePoint,lead);
            centre.y+=arc*(18+grade*10);
            float turn=Lerp(grade==0?200:237+grade*13,grade==0?17:6+grade*3,swing)*Deg2Rad;
            float spread=14+grade*3.8f;
            float wind=Sin(f*PI);
            float stretch=Lerp(7,spread,Step(.03f,.47f,f))+wind*(7+grade*4.4f);
            float y=Sin(turn);
            var direction=new Vector2(handed*Cos(turn),y*.77f);
            float lag=.06f+.032f*grade;
            var trail=Vector2.ClampMagnitude((throwStart-strikePoint)*lag,21f)*wind;
            var rise=Vector2.up*(arc*(grade*2+3));
            var half=direction*stretch+.5f*(trail-rise);
            // 사슬이 접히는 순간에도 두 주사위가 서로 파고들지 않는다.
            float radius=(19.5f+grade*3.7f)*(.65f+.35f*Step(.08f,.61f,u))*.67f;
            if(half.sqrMagnitude<radius*radius)half=half.normalized*radius;
            centre+=.5f*(rise+trail)+side*half;
            float v=recoilTime;
            float release=1-(1-v)*(1-v);
            centre.x+=handed*side*(.48f*spread+4+grade*3)*release;
            centre.y+=v*((grade*13+27+side*10)*(1-v)-38*v);
            return centre;
        }


        void ChainLinks(VertexHelper vh,Vector2 start,Vector2 end,float sag,float alpha)
        {
            var bow = Vector2.down*sag;
            var bronze = new Color32(94,47,16,255);
            var shine = new Color32(255,220,129,255);
            for(int i=0;i<5;i++) {
                var p = Bend(start,end,bow,i*.2f);
                var q = Bend(start,end,bow,(i+1)*.2f);
                var axis = q-p;
                float length = axis.magnitude;
                if(length<.1f)continue;
                var n = Vector2.Perpendicular(axis/length);
                var center = .5f*(p+q);
                var half = axis*.65f;
                float depth = Min(3.3f,length*.36f)*(i%2==0?1:.45f);
                float stroke = Min(1.31f,length*.21f);
                var from = center+half;
                for(int k=1;k<=12;k++) {
                    float a = PI*k/6;
                    var to = center+half*Cos(a)+n*(depth*Sin(a));
                    Color shineColor = k switch { 2 or 3 or 4=>pearl, 1 or 5 or 6=>shine, _=>gold };
                    WagerMark.Stroke(vh,from,to,stroke,bronze,alpha);
                    WagerMark.Stroke(vh,from+n*.28f,to+n*.28f,stroke*.62f,shineColor,alpha);
                    from=to;
                }
            }
        }

        void Tether(VertexHelper vh,float t)
        {
            if (!throwing || thrownAlpha <= .01f) return;
            var clip = window;
            window = new Rect(-8192,-8192,16384,16384);
            var roll = signature.dice;
            int grade = roll.Grade;
            float u = Clamp01(t/ContactAt);
            float v = recoil;
            var axis = ivory.position-ruby.position;
            float length = axis.magnitude;
            var along = axis.normalized;
            var start = ruby.position+along*thrownSize*.38f;
            var stop = ivory.position-along*thrownSize*.38f;
            float gap = length-.76f*thrownSize;
            if (gap>2) {
                float slack = 1-Step(.46f,.932f,u)+Step(.07f,.87f,v);
                float sag = Min(grade==0?10:15,gap*.39f)*slack;
                ChainLinks(vh,start,stop,sag,thrownAlpha);
                if(grade>=2) {
                    float catchLight = Peak(.51f,.85f,1,u);
                    var sparkle = Bend(start,stop,Vector2.down*sag,Step(.44f,1,u));
                    Star(vh,sparkle,grade==3?12:7,pearl,catchLight,t*112);
                }
            }
            for(int side=-1;side<=1;side+=2){
                var die=side<0?ruby:ivory;
                Color ink=side<0?wine:antique;
                float power=thrownAlpha*Step(.11f,.42f,u)*(1-Step(.04f,.54f,v));
                if(power<.01f)continue;
                float interval=(.22f+.051f*grade)*ContactAt;
                const int steps=17;
                for(int i=0;i<=steps;i++){
                    float s=i/(float)steps;
                    float age=t-interval*(1-s);
                    float phase=Clamp01(age/ContactAt);
                    float fade=Clamp01((age-ContactAt-.038f)/(.17f+grade*.052f));
                    var p=FlightPoint(side,phase,fade,grade);
                    var next=FlightPoint(side,Clamp01(phase+.005f),fade+.002f,grade);
                    var n=Vector2.Perpendicular((next-p).normalized);
                    float taper=s*s*Step(.04f,.33f,phase);
                    var light=Color.Lerp(ink,ivoryLight,taper*.42f);
                    Ribbon(vh,p,n,thrownSize*(.02f+.30f*s)*taper,light,
                        power*taper*(.38f+.135f*grade),i>0);
                }
                if(grade<2)continue;
                for(int i=1;i<=(grade==3?7:4);i++){
                    float age=Repeat(u*.93f+v*.71f+i*.319f,1);
                    float past=Clamp01(u-(.09f+age*.31f));
                    if(past<.11f)continue;
                    var point=FlightPoint(side,past,0,grade);
                    var v0=Axis(57*i+side*44);
                    point+=v0*thrownSize*(.16f+.46f*age)-Vector2.up*age*age*11;
                    float fade=Sin(PI*age)*power;
                    if(i==3)Star(vh,point,thrownSize*.14f,ivoryLight,fade*.78f,t*116);
                    else Dash(vh,point,v0,thrownSize*.094f,.86f,ivoryLight,fade);
                }
                float shine=Peak(.78f,.97f,1.23f,u+v);
                if(grade==3)Star(vh,die.position+new Vector2(side,.86f)*thrownSize*.46f,
                    thrownSize*.255f,pearl,shine*thrownAlpha*.84f,t*126);
            }
            window=clip;
        }
    }
}
