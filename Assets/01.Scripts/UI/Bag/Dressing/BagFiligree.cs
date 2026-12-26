using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    // One untextured batch on the same canvas as the leather. All dimensions
    // are bag-space distances, including the free end of a plume or thread.
    internal sealed class BagFiligree : MaskableGraphic
    {
        TalkingBag bag;
        string id;
        float clock,age,power,breath,dir;
        bool paused;
        VertexHelper pen;
        const float Tau=2*PI;
        static readonly Color Honey=new Color32(255,180,72,255);
        static readonly Color Straw=new Color32(255,236,167,255);
        static readonly Color Ice=new Color32(159,211,255,255);
        static readonly Color Ink=new Color32(50,26,21,255);
        static readonly Color Copper=new Color32(255,91,25,255);
        static readonly Color Mint=new Color32(144,246,174,255);

        internal static BagFiligree Make(TalkingBag owner)
        {
            var go=new GameObject("Detail",typeof(RectTransform),typeof(CanvasRenderer));
            var r=(RectTransform)go.transform;
            r.SetParent(owner.rig,false);
            r.pivot=r.anchorMin=r.anchorMax=Vector2.up;
            r.anchoredPosition=Vector2.zero;
            r.sizeDelta=new Vector2(480,682);
            var m=go.AddComponent<BagFiligree>();
            m.bag=owner;
            m.raycastTarget=false;
            return m;
        }

        internal void Wear(BagLook style)
        {
            enabled=!style.Articulated;
            id=style.id;
            clock=age=breath=0;
            power=.54f;dir=1;
            paused=true;
            SetVerticesDirty();
        }
        internal void Touch(BagAcoustics.Cue sound,bool card)
        {
            age=0;
            dir=card?1:sound is BagAcoustics.Cue.Leave or BagAcoustics.Cue.Close?-1:1;
            power=card?.54f:sound switch {
                BagAcoustics.Cue.Enter=>1.15f, BagAcoustics.Cue.Leave=>.68f,
                BagAcoustics.Cue.Open=>1, BagAcoustics.Cue.Close=>.83f,_=>.74f
            };
        }
        internal void Tick(float dt,bool still,float voice)
        {
            if(still&&paused)return;
            paused=still;
            if(!paused){
                clock=Repeat(clock+dt,7200);
                age+=dt;
                breath=voice;
            }
            SetVerticesDirty();
        }

        Vector2 At(float x,float y)
        {
            var q=bag.PinPoint(new Vector2(x,y));
            return new Vector2(q.x,-q.y);
        }
        static float S(float x){x=Clamp01(x);return x*x*(3-2*x);}
        static float Pulse(float t)=>S(t*4)*S((1-t)*2.1f);
        static float Loop(float t)=>t-Floor(t);
        void V(Vector2 p,Color c,float a)
        {
            c.a=Clamp01(a);
            pen.AddVert(p,(Color32)c,Vector2.zero);
        }
        // Radial falloff with a tiny bright centre and a soft penumbra.
        void Pool(Vector2 p,Color c,float a,float w,float h)
        {
            if(a<.009f)return;
            int b=pen.currentVertCount;
            V(p,c,a);
            for(int k=0;k<10;k++){
                float u=k*(Tau/10);
                V(p+new Vector2(Cos(u)*w,Sin(u)*h),c,0);
                pen.AddTriangle(b,b+1+(k+1)%10,b+1+k);
            }
        }
        void Thread(Vector2 p,Vector2 q,float w,Color c,float a,float b)
        {
            if(Max(a,b)<.01f)return;
            Vector2 v=q-p;
            var n=new Vector2(-v.y,v.x).normalized*w;
            int i=pen.currentVertCount;
            V(p-n,c,0);V(p,c,a);V(p+n,c,0);
            V(q-n,c,0);V(q,c,b);V(q+n,c,0);
            for(int k=i;k<i+2;k++){
                pen.AddTriangle(k,k+1,k+3);
                pen.AddTriangle(k+1,k+4,k+3);
            }
        }
        void Edge(Vector2 p,Color c,float a,float radius,float angle=0)
        {
            if(a<.015f)return;
            var run=new Vector2(Cos(angle),Sin(angle))*radius;
            Pool(p,c,.48f*a,radius*.93f,radius*.72f);
            Thread(p-run,p,1.48f,c,0,a);
            Thread(p,p+run,1.48f,c,a,0);
            Pool(p,Color.white,a,radius*.26f,2.36f);
        }
        void Flare(Vector2 p,Color c,float a,float radius)
        {
            Edge(p,c,a,radius,.17f);
            Edge(p,c,.79f*a,radius*.72f,1.74f);
        }
        void Plume(Vector2 p,float wind,float fuel)
        {
            // Successive puffs overlap as they disperse. The head of the
            // plume can turn without leaving gaps at the joints of a ribbon.
            for(int j=0;j<2;j++){
                float k=clock*(.86f+.16f*j);
                for(int i=0;i<19;i++){
                    float u=Loop(i/19f+k+.44f*j);
                    float turn=Sin(8*u-k*4+j*2.51f)*(4+7*u)+3*Sin(12*u-k*6);
                    Vector2 q=p+new Vector2(u*(wind+turn)+j*6-3,u*(56+12*j+15*fuel));
                    float alpha=(.075f+.09f*fuel)*(.73f+.25f*Cos(k*4-11*u))*S(u*5)*S((1-u)*1.65f);
                    float w=4.3f+u*13.7f;
                    Pool(q,new Color32(232,211,187,255),alpha,w,w*1.4f);
                }
            }
        }
        void Cinders(Vector2 p,float wind,float amount,int count,Color hot)
        {
            for(int j=0;j<count;j++){
                float parity=wind>0?.31f:0;
                float u=Loop(clock*(.77f+.16f*(j%4))+.413f*j*j+j*.27f+parity);
                float a=Pulse(u)*amount*(.67f+.27f*Sin(14*u+j*21));
                var v=new Vector2(Sin(5*u+j*26)*7+u*wind, u*(25+(j*19)%45));
                Pool(p+v,hot,a*.58f,5,5);
                Thread(p+v,p+v+new Vector2(1.1f,3.8f),1.54f,Straw,a*1.4f,0);
            }
        }
        void Drift(Vector2 p,int sign,float drive,bool spores)
        {
            for(int j=0;j<(spores?11:4);j++){
                float seed=j*17.853f+sign*1.71f;
                float t=Loop(clock*(.38f+.21f*Cos(seed))+.619f*j+sign*.372f+Sin(seed)*.18f);
                float spin=clock*4+j*3;
                float width=spores?3:6;
                float a=Pulse(t)*drive*(.78f+.22f*Cos(3.2f*clock+seed));
                Vector2 q=p+new Vector2(sign*(11*Sin(t*5+seed)+t*36+22*Cos(seed*2)),t*(spores?(52+21*Sin(seed)):-67)+j*.52f);
                Vector2 v=new Vector2(Cos(spin)*width,Sin(spin)*width);
                if(spores){
                    Pool(q,Mint,a*.48f,5,5);
                    Pool(q,Straw,a*1.13f,1.9f+.7f*Cos(seed),2.2f);
                }else{
                    Thread(q-v,q+v,2.9f,Ink,a,a);
                    Thread(q-v+Vector2.up,q+v+Vector2.up,3.4f,Color.Lerp(Honey,Mint,.47f+.39f*Sin(spin)),a*.26f,a);
                }
            }
        }
        void JoinRings(float x,float y,int index){
            var pin=BagLook.ById(id).pins[index];
            Vector2 from=At(x,y),to=At(pin.x,pin.y);
            if((to-from).sqrMagnitude<48)return;
            var d=(to-from).normalized;
            var left=new Vector2(-d.y,d.x);
            var mid=(from+to)*.5f;
            float half=Vector2.Distance(from,to)*.5f+4.1f;
            var shade=new Color32(46,21,8,255);
            var brass=new Color32(214,136,56,255);
            var glint=new Color32(255,231,153,255);
            for(int i=0;i<22;i++){
                float a=Tau*i/22f,b=Tau*(i+1)/22f;
                Vector2 p=mid+d*(half*Cos(a))+left*(4.8f*Sin(a));
                Vector2 q=mid+d*(half*Cos(b))+left*(4.8f*Sin(b));
                Thread(p,q,3.8f,shade,1,1);
                Thread(p,q,2.2f,brass,.98f,.98f);
                if(Sin(a)>.12f||Cos(b)<-.71f)Thread(p+Vector2.up*.76f,q+Vector2.up*.76f,.87f,glint,.97f,.82f);
            }
        }
        void FitRings(){
            switch(id){
                case "hero":JoinRings(38.91f,159.90f,0);JoinRings(436.88f,160.95f,1);break;
                case "clock":JoinRings(40.72f,169.10f,0);JoinRings(438.34f,169.10f,1);break;
                case "spell":JoinRings(33.14f,186.55f,0);JoinRings(446.86f,186.55f,1);break;
                case "lucia":JoinRings(51.83f,199.61f,0);JoinRings(428.17f,199.61f,1);break;
                case "fury":JoinRings(48.69f,159.49f,0);JoinRings(443.83f,159.49f,1);break;
                case "shade":JoinRings(47.98f,180.97f,0);JoinRings(430.53f,180.97f,1);break;
            }
        }
        protected override void OnPopulateMesh(VertexHelper buffer)
        {
            buffer.Clear();
            if(!bag||bag.FittingPose==null)return;
            pen=buffer;
            FitRings();
            if(paused){pen=null;return;}
            float t=Clamp01(age/.86f);
            float push=power*Pulse(t);
            float f=dir<0?1-S(t):S(t);
            float u=clock;
            float calm=.5f+.5f*Sin(u*2.6f);
            float flash=push+.29f*breath;
            float gleam=Max(push,.62f*Pulse(Loop((u+1.1f)/5.27f)*4.5f));
            switch(id){
                case "hero":{
                    var c=At(252,5);
                    float a=.68f*Sin(7*t)*push+.17f*Sin(u*1.9f);
                    Vector2 dirn=new Vector2(Sin(a),Cos(a));
                    Thread(c+dirn*9,c+dirn*58,1.9f,Honey,.18f*calm+.72f*gleam,0);
                    Flare(c,Ice,.17f*calm+.8f*flash,17);
                    for(int r=-1;r<=1;r+=2){
                        var p=At(240+r*205,644);
                        Edge(p,Honey,.57f*gleam,16,PI/2+r*.33f);
                    }
                    break;
                }
                case "clock":{
                    var c=At(240,43);
                    for(int j=0;j<4;j++){
                        float a=PI*.5f*(j+f)+.052f*Sin(u*2.74f);
                        Vector2 d=new Vector2(Cos(a),Sin(a));
                        Thread(c+d*4,c+d*22,1.51f,Straw,.65f*flash+.17f*calm,.04f);
                    }
                    for(int j=0;j<3;j++)for(int r=-1;r<=1;r+=2){
                        float phase=Clamp01((age-j*.069f)*2.3f);
                        var p=At(240+r*(156+18*j),37+29*j);
                        Edge(p,Ice,power*Pulse(phase)*.58f,16,-r*.47f);
                    }
                    Flare(At(408,65),Ice,.22f*calm+.48f*gleam,10);break;
                }
                case "spell":{
                    for(int j=0;j<6;j++){
                        float k=Loop(u*.53f+j*.193f);float q=.19f+.61f*flash;
                        var p=At(63,76)+new Vector2(12*Sin(j*3.2f+k*4)+35*k,61*k+2*j);
                        Thread(p,p+new Vector2(2*Sin(k*7),7),1.94f,Ice,q*Pulse(k),0);
                        Pool(p,Ice,.7f*q*Pulse(k),3.75f,4.5f);
                    }
                    Edge(At(346+93*f,61-58*f),Ice,.93f*push,25,.67f);
                    Flare(At(451,9),Ice,.2f*calm+.66f*gleam,13);break;
                }
                case "lucia":{
                    Color petal=new Color32(245,56,104,255);
                    Flare(At(240,26),petal,.08f+.39f*calm+.33f*flash,15);
                    for(int r=-1;r<=1;r+=2)for(int j=0;j<3;j++){
                       float k=Loop(u*.163f+.37f*j+.08f*r);
                       if(push>0 && j==0)k=t;
                       var p=At(240+216*r,135)+new Vector2(r*(42*k+19*Sin(5*k+j)),29*Sin(k*6)-112*k);
                       float a=Pulse(k)*(.43f+.45f*push);
                       Thread(p,p+new Vector2(r*Sin(14*k)*6,6),3.55f,petal,a,.12f);
                       Pool(p,petal,a,3,3);
                    }
                    break;
                }
                case "fury":{
                    var tip=At(464,0);var hilt=At(308,36);
                    float z=Clamp01(.8f*t+f*.2f);
                    var q=Vector2.Lerp(hilt,tip,z);
                    Edge(q,Copper,.42f*calm+.54f*push,27,.238f);
                    Thread(hilt,tip,1.85f,Copper,.052f,.28f*calm+.37f*flash);
                    Cinders(tip,.48f,.24f+.34f*calm+push,6,Honey);
                    for(int r=-1;r<=1;r+=2)Edge(At(240+192*r,646),Honey,.41f*gleam,15,-r*1.07f);
                    break;
                }
                case "shade":{
                    for(int r=-1;r<=1;r+=2){
                        float v=Pulse(Loop((u+r*.27f)/5.57f)*4);
                        Edge(At(240+r*(213+f*4),193+32*f),Mint,.36f*v+.74f*push,19,r*.48f);
                    }
                    float drop=Loop(u/5.31f);
                    if(power>.8f&&age<.83f)drop=age/.83f;
                    var p=At(16,211)-Vector2.up*(74*drop*drop);
                    Pool(p,Mint,.81f*Pulse(drop),2.5f,3.92f);
                    Thread(p,p+Vector2.up*9,1.91f,Mint,.65f*Pulse(drop),0);break;
                }
                case "base":
                    // The leather is burnished only on the raised sections of the handle.
                    for(int i=-1;i<=1;i+=2){
                        Edge(At(240+i*(43+f*26),19+12*f),Honey,.83f*push,25,-i*.43f);
                        Edge(At(240+i*157,125),Straw,gleam*.84f,11,.32f*i);
                    }
                    Edge(At(241+f*46,175),Honey,.79f*flash,12,-.06f);
                    break;
                case "bread":
                    if(flash>.03f)Pool(At(376,173),Honey,.23f*flash,37,24);
                    Edge(At(436,180),Honey,gleam,13,.18f);
                    for(int i=0;i<6;i++){
                        float q=Clamp01((age-.061f*i)*1.57f);
                        Vector2 p=At(60,180)+new Vector2(-i*6+Sin(i*22)*14*q,18*q-(41+i*4)*q*q);
                        Pool(p,Straw,Pulse(q)*power,2+i%3,2);
                    }
                    break;
                case "release":
                    // One stitch after the next, always with the mouth closed.
                    for(int j=0;j<7;j++){
                        float k=(j-3)/3f;
                        float a=Max(0,1-Abs(6*f-j)*.76f);
                        Vector2 p=At(242+k*63,172-7*k*k);
                        Edge(p,Ice,flash*a+.18f*calm,11,1.5f-.37f*k);
                    }
                    break;
                case "hunger":
                    for(int j=0;j<3;j++){
                        var p=At(127+j*24,113-j*7);
                        var q=p+new Vector2(52,57);
                        float heat=flash+.18f*calm;
                        Thread(p,q,4.8f,Copper,heat*.6f,0);
                        Pool(Vector2.Lerp(p,q,f),Copper,.66f*heat,9,10);
                    }
                    break;
                case "survivor":
                    Edge(At(65,163+26*f),Ice,push*.71f,9,1.01f);
                    Edge(At(344,73+f*40),Straw,push*.6f,8,1.45f);
                    break;
                case "void":
                    for(int j=0;j<4;j++){
                        Color c=j==0?new Color32(255,67,122,255):j==1?Ice:j==2?Mint:Straw;
                        Vector2 p=At(j<2?(j==0?62:417):(j==2?29:446),j<2?87:226);
                        float a=.17f+.12f*Sin(u*3-j)+Max(0,1-Abs(f*4-j))*power;
                        Pool(p,c,a,17,16);
                        Flare(p+new Vector2(5*Sin(u*3+j),3),c,a,15);
                    }
                    break;
                case "bin":
                    for(int j=0;j<3;j++){
                        float phase=f*1.25f-j*.11f;
                        float x=Lerp(93,362,phase);
                        Edge(At(x,89-.13f*(x-93)),Ice,push*(1-.22f*j),26,.21f);
                    }
                    break;
                case "dragon":
                    for(int side=-1;side<=1;side+=2){
                        Vector2 p=At(240+side*191,14);
                        Cinders(p,side*22,.32f+flash,8,Copper);
                        Pool(p,Copper,.24f*calm+.65f*flash,32,17);
                        Cinders(At(242+side*61,128),side*(19+19*flash),.94f*flash,6,Copper);
                    }
                    break;
                case "wood":
                    Edge(At(276+24*f,60-34*f),Straw,push,15,.91f);
                    for(int j=0;j<10;j++){
                        float k=Clamp01((age-.02f*j)/.53f);
                        float h=(41+j*4)*k-98*k*k;
                        var p=At(280,56)+new Vector2((j-5.8f)*k*13,h);
                        Thread(p,p+new Vector2(5*Cos(9*k+j),4*Sin(8*k+j)),2.4f,Honey,power*Pulse(k),0);
                    }
                    break;
                case "stars":
                    // Moving small planet on the brass ecliptic, hidden behind the globe.
                    float o=u*.95f+.21f*Sin(t*Tau)*push;
                    Vector2 sphere=At(202,63)+new Vector2(123*Cos(o),42*Cos(o)+11*Sin(o));
                    float visible=S((Sin(o)+.71f)*4);
                    Pool(sphere,Ink,visible,9,9);
                    Pool(sphere,Honey,visible,6.8f,6.8f);
                    Pool(sphere+new Vector2(-1,1),Straw,visible,3.7f,3.7f);
                    Edge(At(448,48),Ice,push,22,.55f);
                    break;
                case "shroom":
                    for(int sign=-1;sign<=1;sign+=2){
                        Drift(At(240+sign*190,84),sign,.67f+.49f*flash,true);
                        Pool(At(240+sign*97,82),Mint,.23f*calm+.26f*flash,61,16);
                    }
                    break;
                case "oven":
                    Plume(At(60,14),-24,.46f+flash*.46f);
                    Cinders(At(64,17),-21,.41f+flash,8,Copper);
                    Pool(At(73,37),Copper,.28f+.33f*flash,43,27);
                    break;
                case "loom":
                    // A row of stitches on the brass shoe, with a travelling glint on the guide.
                    for(int j=0;j<6;j++){
                        float a=1-Clamp01(Abs(6*f-j)*.6f);
                        var p=At(93+j*10,190);
                        Thread(p,p+new Vector2(7,0),1.83f,Straw,flash*a,flash*a);
                    }
                    Edge(At(108,170+14*f),Straw,push,13,1.56f);
                    break;
                case "bell":
                    for(int sign=-1;sign<=1;sign+=2){
                        Vector2 p=At(240+sign*51,78);
                        float echo=Max(0,Sin((age-.07f)*14))*Exp(-age*3.8f);
                        Edge(p,Straw,echo*power*1.6f,22,sign*.15f);
                        Pool(p,Honey,.23f*echo,29,24);
                    }
                    break;
                case "left":
                    // Pick out the bevels and the guard of the sword.
                    Edge(At(248,65-28*f),Ice,gleam,17,1.55f);
                    Edge(At(47,117+34*f),Straw,push,14,-.17f);
                    Edge(At(248,155+44*f),Ice,push,16,1.57f);
                    break;
                case "oak":
                    Drift(At(170,19),-1,.48f+.52f*push,false);
                    Drift(At(320,21),1,.37f+.56f*push,false);
                    break;
                case "moon":
                    for(int j=0;j<3;j++){
                        float tw=Pow(.5f+.5f*Sin(3*u-2*j),4);
                        Flare(At(j==0?109:j==1?371:240,j==0?48:j==1?49:33),Straw,tw*.62f+push*.65f,12);
                    }
                    break;
                case "scale":
                    for(int sign=-1;sign<=1;sign+=2){
                        var p=At(240+sign*106,65);
                        Cinders(p,sign*46,.25f+flash*.70f,6,Copper);
                        Pool(p,Copper,.24f*flash,46,21);
                    }
                    break;
                case "sun":
                    for(int sign=-1;sign<=1;sign+=2){
                        Flare(At(240+sign*169,145),Honey,flash+.32f*calm,15);
                        var p=At(240+sign*(6+86*f),86+f*22);
                        Edge(p,Straw,push,16,-sign*.32f);
                    }
                    Pool(At(240,24),Honey,.25f*calm+.47f*flash,39,27);
                    break;
                case "letter":
                    // Catch the folded corner of the envelope, then the pressed wax.
                    Edge(At(26+20*f,92-10*f),Straw,push,12,-.62f);
                    Edge(At(64,104),Copper,gleam,9,-.51f);
                    break;
                case "watch":
                    for(int j=0;j<3;j++){
                        float a=Loop(u*2+j*.335f);
                        Edge(At(241+(j-1)*58,67-15*Sin(PI*j*.5f)),Honey,Pulse(a)*(.38f+.51f*flash),10);
                    }
                    break;
                case "eclipse":
                    // Light travels along the iris blades instead of across the whole flap.
                    for(int j=0;j<5;j++){
                        float theta=u*.64f+j*Tau/5;
                        var q=new Vector2(Cos(theta),Sin(theta));
                        var p=At(240,50)+q*39;
                        float a=S(.33f+.67f*q.y);
                        Edge(p,Color.Lerp(Ice,Honey,a),a*(.56f+.49f*flash),11,theta+PI*.5f);
                    }
                    break;
            }
            pen=null;
        }
    }
}
