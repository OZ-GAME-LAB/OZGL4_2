using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class BagStoryView
    {
        // 각 쇼트에서 같은 렌즈로 접점과 그림자를 투영한다.
        static Rect Lens(float z,float x,float y,float dx=0,float dy=0)
        {
            const float k=1920f/1672;
            return new Rect((1-z)*x*k+dx,(1-z)*y*k+dy,1920*z,1080*z);
        }
        StoryForeground contactPlane;
        void GroundPlane(in VowFrame f){
            if(!contactPlane){
                var go=new GameObject("Weight",typeof(RectTransform),typeof(CanvasRenderer),typeof(StoryForeground));
                contactPlane=go.GetComponent<StoryForeground>();
                contactPlane.raycastTarget=false;
                var rt=contactPlane.rectTransform;
                rt.SetParent(foundation.rectTransform.parent,false);
                rt.SetSiblingIndex(foundation.rectTransform.GetSiblingIndex()+1);
                rt.anchorMin=Vector2.zero;rt.anchorMax=Vector2.one;
                rt.offsetMin=rt.offsetMax=Vector2.zero;
            }
            contactPlane.Vow(f,VowPlane.Footprint,Texture2D.whiteTexture);
        }
        bool CloseStory(ref VowFrame f)
        {
            float t=f.t;
            const string at="Backdrops/";
            string body=null,back=null,prop=null;
            bool knot=shot=="vowKnot",feet=shot=="vowHome";
            bool strike=shot=="vowBurst",lunge=shot=="vowRush",hit=shot=="vowShove";
            bool home=shot=="vowNest",dying=shot=="vowRest",quiet=shot=="vowFound";
            bool pull=shot=="vowTear";
            f.field=Lens(1.012f,836,470);
            switch(shot){
                case "vowSew":case "vowKnot":{
                    if(knot && (f.still || t>2.24f)){
                        // 암전 안에서 바느질 근경을 걷어야 다음 자세의 눈이 드러난다.
                        loose.Show(null,0,false);
                        jaws.Show(null,0,false);
                        foreground.Show(null,0,false);
                        clasp.Show(null,0,false);
                        Sew(ref f);
                        f.ink=f.still?1:Rise(t,2.24f,2.69f);
                        Wash(f);
                        return true;
                    }
                    body="vowTrust";prop="threadFinger";
                    float n=knot?6+Clamp01(t/.68f):Clamp((t-VowCut.StitchStart)/VowCut.StitchStep,0,6);
                    float phase=Repeat(n,1);
                    float pin=knot?Pulse(t,.91f,.141f):Pulse(phase,.68f,.126f)*.31f*Rise(t,.48f,.84f);
                    f.load=pin;
                    f.draw=n;
                    f.lid=knot?1-.08f*Rise(t,1.54f,2.2f):.052f+.948f*Rise(t,.52f,1.57f);
                    f.look=-.92f+.81f*Rise(t,.23f,1.44f);
                    f.reach=knot?1-Rise(t,1.1f,1.81f):Rise(t,0,.65f);
                    f.ink=knot?1-Rise(t,1.72f,2.24f):f.still?1:Rise(t,0,.22f);
                    f.dim=knot?Rise(t,.98f,2.18f)*.6f:0;
                    float zoom=knot?1.108f-.061f*Rise(t,.82f,1.98f):1.025f+.083f*Rise(t,0,4.59f);
                    f.field=Lens(zoom,886,514,1.7f*pin,-2.1f*pin);
                    vowNeedle=f.field.position+new Vector2(1159,607)*f.field.width/1672;
                    break;
                }
                case "vowStrain":case "vowWarn":case "vowHold":case "vowBurst":case "vowRush":{
                    bool warn=shot=="vowWarn",hold=shot=="vowHold";
                    float effort=hold?Pulse(t,.63f,.206f)+.84f*Pulse(t,1.37f,.225f):0;
                    float snap=lunge?1:strike?Rise(t,.05f,.61f):0;
                    float breath=f.still?0:Sin(t*32)*.014f;
                    float hitSide=warn?Pulse(t,.21f,.073f)+.71f*Pulse(t,.58f,.085f):0;
                    float open=shot=="vowStrain"?Rise(t,.2f,1.88f)*(.27f+.088f*Pulse(t,1.036f,.13f)):
                        .27f+(hold?.243f*Rise(t,.12f,2.18f)-.208f*effort:0);
                    if(strike || lunge)open=.515f+.485f*snap;
                    f.draw=lunge?1:strike?Rise(t,.06f,.52f):0;
                    f.tear=lunge?1:strike?Rise(t,.24f,.611f):0;
                    f.load=Clamp01(open+breath*open);
                    f.reach=hold?Rise(t,0,.48f):strike?1-Rise(t,.19f,.62f):0;
                    f.look=warn?.68f*Rise(t,.05f,.27f):hold?-.39f:.13f*Sin(7*t);
                    f.lid=hold?.22f*effort:0;
                    float attack=lunge?Rise(t,0,.454f):0;
                    float z=lunge?1.054f+4.01f*attack:strike?1.17f-.116f*Rise(t,.24f,.9f):
                        hold?1.097f+.073f*Rise(t,.29f,2.2f):warn?1.097f:1.036f+.061f*Rise(t,0,2.2f);
                    f.field=Lens(z,821,545,effort*Sin(t*53)*4-6*hitSide,6*hitSide-4*effort);
                    back="vowJowl";if(f.tear<1)body="vowHinge";
                    break;
                }
                case "vowTurn":case "vowShove":{
                    if(!hit && t<.367f && !f.still){
                        float swivel=Rise(t,.018f,.37f);
                        f.draw=swivel;f.reach=Rise(t,.019f,.41f);
                        f.ink=1-.51f*Rise(t,.192f,.314f);
                        foundation.Vow(f,VowPlane.Inner,Glove(at+"innerBurgundy"));
                        foreground.Vow(f,VowPlane.Wrist,Glove("wrist"));
                        jaws.Vow(f,VowPlane.Teeth,Glove("fangs"));
                        Wash(f);
                        return true;
                    }
                    if(!hit){
                        body="vowFlinch";
                        float arc=Rise(t,.363f,1.668f);
                        float twist=Rise(t,1.412f,1.83f);
                        f.ink=f.still?1:.49f+.51f*Rise(t,.366f,.458f);
                        f.field=Lens(1.362f-.324f*arc+.156f*twist,862,394,31*(1-arc)-121*twist,-27*twist);
                        break;
                    }
                    body="vowPivot";
                    float move=Rise(t,.035f,.276f);
                    float impact=hit?Pulse(t,.256f,.067f):0;
                    float recoil=hit?Rise(t,.193f,.697f):0;
                    f.ink=hit?1-Rise(t,.74f,1.28f):f.still?1:Rise(t,.36f,.49f);
                    f.load=impact;f.travel=hit?1+t:t-.376f;
                    f.field=Lens(1.34f-.205f*move+.064f*impact+.219f*recoil,903,429,
                        -110*(1-move)-53*impact-89*recoil,34*(1-move)+23*impact+67*recoil);
                    break;
                }
                case "vowStill":case "vowStar":case "vowDrag":case "vowSlip":case "vowNear":
                case "vowHome":{
                    back="vowPath";
                    body=feet?"vowReturn":"vowBrake";
                    if(!feet)prop="paddedStar";
                    FloorAct(ref f,feet);
                    if(feet && t>=1.504f && t<3.348f && !f.still){
                        body="vowTrace";
                        f.field=Lens(1.031f+.127f*Rise(t,1.545f,3.331f),757,537,-12*Pulse(t,2.393f,.089f));
                    }
                    GroundPlane(f);
                    break;
                }
                case "vowCatch":case "vowTear":{
                    body="vowResolve";if(pull)prop="openedWay";
                    float wind=pull?1:Rise(t,.19f,1.16f);
                    float taut=pull?1:Rise(t,1.02f,1.82f);
                    float rip=pull?Rise(t,.09f,.647f):0;
                    float recoil=pull?Pulse(t,.61f,.106f):0;
                    f.draw=wind;
                    f.press=taut;
                    f.load=rip;
                    f.tear=pull?Rise(t,.515f,1.878f):0;
                    f.spark=pull?Rise(t,.46f,.803f):0;
                    f.lid=pull?.28f+.72f*Rise(t,.117f,.512f):.04f+.24f*taut;
                    f.look=pull?0:1-Rise(t,.081f,.394f);
                    float z=1.018f+.147f*taut+.061f*rip+2.78f*f.tear*f.tear;
                    f.field=Lens(z,617,718,-17*recoil-170*f.tear,6*recoil-169*f.tear);
                    break;
                }
                case "vowNest":case "vowSorry":case "vowRest":case "vowFound":{
                    body="vowCradle";
                    float settle=home?Rise(t,.05f,1.82f):1;
                    float say=shot=="vowSorry"?Rise(t,0,3.02f):home?0:1;
                    float gone=quiet?1:dying?Rise(t,0,2.74f):0;
                    float tryOpen=dying?Pulse(t,1.07f,.297f):0;
                    f.lid=Clamp01(.13f*(1-settle)+.213f*say+.80f*gone-.154f*tryOpen);
                    f.dim=.407f*gone+.09f*say;
                    f.look=.865f*(1-settle)-.37f*say;
                    f.press=shot=="vowSorry"?.83f*Pulse(t,1.28f,.098f)+Pulse(t,1.55f,.12f)+.51f*Pulse(t,1.91f,.148f):0;
                    f.load=home?Pulse(t,.41f,.351f):0;
                    f.ink=home?.26f+.74f*Rise(t,0,.398f):quiet?1-Rise(t,2.042f,2.86f):1;
                    f.field=Lens(1.104f+.082f*settle+.287f*say+.09f*gone-(quiet?.37f*Rise(t,.2f,2.77f):0),680,471,
                        -63*(1-settle)+44*say,-37*(1-settle)+12*f.load);
                    break;
                }
                default:return false;
            }
            var fcopy=f;
            StampShot(foundation,VowPlane.Under,back);
            StampShot(loose,VowPlane.Panel,body);
            foreground.Vow(f,VowPlane.Action,Texture2D.whiteTexture);
            StampShot(jaws,VowPlane.Touch,prop);
            clasp.Vow(f,VowPlane.Finish,feet?Glove(at+"vowPath"):Texture2D.whiteTexture);
            var fade=f;
            if(shot!="vowFound")fade.key="vowFilm";
            Wash(fade);
            return true;
            void StampShot(StoryForeground layer,VowPlane plane,string source){
                if(source==null)layer.Show(null,0,false);
                else layer.Vow(fcopy,plane,Glove(at+source));
            }
        }

        // 바닥 좌표로 고정한 버팀점에서만 몸이 피벗한다. 그립이 풀리고 나서야 끝이 밀린다.
        static void FloorAct(ref VowFrame f,bool returnTrip)
        {
            float t=f.t;
            if(returnTrip){
                float first=Rise(t,.608f,1.44f),fail=Rise(t,1.91f,2.43f),again=Rise(t,3.376f,4.69f);
                float sit=Pulse(t,1.49f,.14f)+Pulse(t,2.38f,.17f)+Pulse(t,4.51f,.157f);
                float lean=Pulse(t,.848f,.33f)+.44f*Pulse(t,2.126f,.236f)+1.17f*Pulse(t,3.78f,.437f);
                float reach=Rise(t,.17f,.591f),slip=Rise(t,2.19f,2.476f),last=Rise(t,2.711f,3.358f);
                f.near=new Vector2(380+255*reach+122*fail+108*last,728-58*Sin(PI*reach)-44*Sin(PI*last)-27*last);
                f.far=new Vector2(472+175*first+72*slip+160*again,637-77*Sin(PI*first)-74*Sin(PI*again));
                f.slot=new Vector2(338+192*first+50*fail-22*slip+301*again,673-45*again-17*lean+6*sit);
                f.roll=2+5.6f*lean-4.5f*first+4.61f*fail+6.2f*again;
                f.size=.422f+.021f*first+.027f*again;
                f.lid=.34f*sit+.13f*lean+.239f*again;
                f.load=lean;f.press=sit;f.travel=again;
                f.field=Lens(1.123f+.115f*first+.206f*again,638,602,-58*again,2.3f*sit);
                f.ink=f.still?1:(.36f+.64f*Rise(t,0,.42f))*(1-.77f*Rise(t,4.51f,4.84f));
                return;
            }
            bool still=f.key=="vowStill",charm=f.key=="vowStar",brace=f.key=="vowDrag",slide=f.key=="vowSlip";
            float star=still?0:charm?Rise(t,.1f,.637f):1;
            float fight=brace?Rise(t,0,.598f):slide || f.key=="vowNear"?1:0;
            float a=slide?Rise(t,.048f,.81f):f.key=="vowNear"?1:0;
            float b=slide?Rise(t,1.146f,1.89f):f.key=="vowNear"?1:0;
            float jolt=charm?Pulse(t,.506f,.12f)+.69f*Pulse(t,1.051f,.16f):
                slide?.86f*Pulse(t,.23f,.168f)+Pulse(t,1.41f,.227f):f.key=="vowNear"?Pulse(t,.157f,.19f):0;
            float stop=brace?Pulse(t,.232f,.164f)+.63f*Pulse(t,1.31f,.205f):0;
            float claw=brace?Rise(t,.08f,.295f):fight;
            f.near=new Vector2(465+43*star+64*claw+64*a+138*b,699+41*claw+15*b-64*Sin(PI*claw));
            f.far=new Vector2(508+31*star+91*fight+133*a+77*b,572+32*fight-37*Sin(PI*fight));
            f.slot=new Vector2(279+65*star-41*fight+97*a+126*b+19*jolt-11*stop,631+41*b+5*stop-13*jolt);
            f.roll=-3.8f+7*star-9*fight+8*a-4*b+3.45f*jolt;
            f.size=.391f+.018f*star+.03f*b;
            f.travel=star;f.press=stop;f.load=jolt;
            f.spark=star*Clamp01(.71f+jolt*.29f);
            f.ink=still&&!f.still?Rise(t,.02f,1.38f):1;
            f.field=charm?Lens(2.26f+.306f*star,247,492,-5*jolt,3*jolt):
                brace?Lens(1.916f-.72f*Rise(t,.225f,1.79f),320,632,5*stop,-3*stop):
                slide?Lens(1.196f+.35f*a+.264f*b,548,600,6*jolt,0):
                f.key=="vowNear"?Lens(2.476f+.278f*Rise(t,0,.82f),715,503,0,6*jolt):
                Lens(1.008f+.044f*Rise(t,0,2.23f),521,512);
        }
    }
}
