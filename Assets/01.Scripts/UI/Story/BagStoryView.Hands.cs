using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class BagStoryView
    {
        public StoryForeground foundation,loose,clasp;
        public Texture2D stitching,fallingBlade;
        readonly System.Collections.Generic.Dictionary<string,Texture2D> gloves=new();
        Texture2D Glove(string id)
        {
            if(id==null)return null;
            if(!gloves.TryGetValue(id,out var art)){
                art=Resources.Load<Texture2D>("GameLab/Story/"+id);
                gloves[id]=art;
            }
            return art;
        }

        bool StarVisible=>floor==15 && story.Final=="bread" &&
            (beat.action==BagStory.Interaction.TearStar || beat.gesture==BagStory.Gesture.SleeveSound);

        // 입력과 자수가 같은 지퍼 좌표를 쓴다. 신호가 울릴 때에도 가방을 따라간다.
        Vector2 EmbroideryPoint()
        {
            if(HoldingBite)return new Vector2(938,506);
            var mouth=Bag.face.jaw.rectTransform;
            var local=mouth.rect.center+new Vector2(mouth.rect.width*.033f,-mouth.rect.height*.023f);
            var at=foreground.rectTransform.InverseTransformPoint(mouth.TransformPoint(local));
            return new Vector2(960+at.x,540-at.y);
        }

        void PlayHand(ref StoryHands h,bool still)
        {
            if(SeeThePoint(ref h,still))return;
            if(StoryHands.Memento(h.key)){Memento(ref h);return;}
            if(h.key=="letterInk"){ReadCard(ref h);return;}
            if(h.key=="aidGrip"){LiftScout(ref h,still);return;}
            if(h.key=="waymark"){ShowFlag(ref h);return;}
            if(h.key=="reach"){
                h.Carry(contact,still);
                foreground.Perform(h,StoryForeground.Layer.Rescue,Glove(h.cel));
                if(air)air.Follow(h);
                return;
            }
            if(StoryHands.Promise(h.key)){
                bool friend=shot is "rightPalm" or "letGold" or "stillStar";
                foreground.Perform(h,StoryForeground.Layer.HoldGold,Glove(friend?"Backdrops/gloveReturn":"graspCels"));
                if(shot=="letGold" && story.Final=="bread"){
                    PaintPledge(jaws,h,"palm","Backdrops/paddedStar");
                    if(clasp)clasp.Perform(h,StoryForeground.Layer.Leather,stitching);
                }else if(shot=="stillStar")PaintPledge(jaws,h,"palm","Backdrops/paddedStar");
                else if(jaws)jaws.Perform(h,StoryForeground.Layer.Leather,stitching);
                if(air)air.Follow(h);
                return;
            }
            if(StoryHands.Buckle(h.key)||StoryHands.Sewing(h.key)){
                foreground.Perform(h,StoryForeground.Layer.Leather,stitching);
                if(air)air.Follow(h);
                return;
            }
            if(h.key=="seam"){
                foreground.Perform(h,StoryForeground.Layer.Boots,Glove("firstStep"));
                if(air)air.Follow(h);
                return;
            }
            if(StoryHands.Pocket(h.key)){
                if(strap){
                    if(h.Binding)strap.enabled=false;
                    else strap.Behind(h,Glove("Backdrops/unfolded"));
                }
                if(loose)loose.Perform(h,StoryForeground.Layer.Liner,Glove("pocketPlate"));
                foreground.Perform(h,StoryForeground.Layer.Safety,stitching);
                if(jaws)jaws.Perform(h,StoryForeground.Layer.Fists,Glove(h.Binding?"thumbBare":"guardThumb"));
                if(clasp)clasp.Perform(h,StoryForeground.Layer.Needle,stitching);
                if(air)air.Follow(h);
                return;
            }
            if(StoryHands.Lining(h.key)){
                foreground.Perform(h,StoryForeground.Layer.Leather,stitching);
                if(air)air.Follow(h);
                return;
            }
            h.Attach(Bag,foreground.rectTransform,story.Final=="release");
            if(h.key=="dropSteel" && foundation && clasp && loose && jaws){
                if(strap)strap.enabled=false;
                // 우정에서는 금실을 건 오른손만 보인다. 반대쪽 장갑에는 매듭이 없다.
                foundation.Show(null,0,false);
                var weapon=h;
                weapon.DropBlade();
                loose.Perform(weapon,StoryForeground.Layer.Steel,weapon.looseSword?fallingBlade:null);
                foreground.Perform(weapon,StoryForeground.Layer.Glove,Glove(weapon.cel));
                jaws.Perform(weapon,StoryForeground.Layer.Leather,stitching);
                clasp.Zip(h,Bag.face.mouth);
                if(air)air.Follow(h);
                return;
            }
            if(h.key=="signal" && loose){
                foreground.Show(ForegroundShot,shotTime,still);
                loose.Perform(h,StoryForeground.Layer.Glove,Glove(h.cel));
                if(strap)strap.Behind(h,stitching);
                if(jaws)jaws.Perform(h,StoryForeground.Layer.Leather,stitching);
                if(air)air.Follow(h);
                return;
            }
            if(h.key=="bandage"){
                LeftHand(ref h,still);
                Bedside(ref h);
                if(loose)loose.Show(null,0,false);
                if(strap)strap.enabled=false;
                foreground.Show(null,0,false);
                if(jaws)jaws.Show(null,0,false);
                if(clasp)clasp.Perform(h,StoryForeground.Layer.Response,Glove("replyCels"));
                if(air)air.Follow(h);
                return;
            }
            foreground.Perform(h,StoryForeground.Layer.Glove,Glove(h.cel));
            if(loose)loose.Perform(h,StoryForeground.Layer.Steel,h.looseSword?fallingBlade:StoryHands.Down(h.key)||StoryHands.Fading(h.key)?Glove("fallenSteel"):null);
            if(StoryHands.Fading(h.key) && foundation){
                if(strap)strap.enabled=false;
                foundation.Perform(h,StoryForeground.Layer.LooseEnd,stitching);
            }
            if(h.key=="staunch" && foundation && jaws && clasp){
                jaws.Perform(h,StoryForeground.Layer.Linen,Glove("dressedHand"));
                clasp.Perform(h,StoryForeground.Layer.Medic,Glove("medic"));
                if(air)air.Follow(h);
                return;
            }
            if(h.Poised && foundation){
                if(strap)strap.enabled=false;
                foundation.Perform(h,StoryForeground.Layer.Standby,stitching);
            }else if(strap && !StoryHands.Fading(h.key))strap.Behind(h,stitching);
            if(jaws)jaws.Perform(h,StoryForeground.Layer.Leather,stitching);
            if(h.key=="tension"){
                if(foundation)foundation.Zip(h,Bag.face.mouth);
                if(loose)loose.Perform(h,StoryForeground.Layer.Mouth,Glove("pocketPlate"));
                if(clasp)clasp.Perform(h,StoryForeground.Layer.StopBite,Glove("fangs"));
                if(air)air.Follow(h);
                return;
            }
            if(h.bracing && loose)loose.Perform(h,StoryForeground.Layer.Response,Glove("replyCels"));
            if(foundation && h.Venting && h.slack>.42f)foundation.Perform(h,StoryForeground.Layer.Beyond,Glove("Backdrops/firstReach"));
            else if(foundation && h.Caught && h.pinch>.001f)foundation.Zip(h,Bag.face.mouth,true);
            if(clasp){
                if(h.key=="tearOpen" && h.t>.918f)clasp.Perform(h,StoryForeground.Layer.DoorArm,Glove("reachThrough"));
                else if((h.key is "catchFall" or "answerTwice" || h.Caught) && h.slack<.97f)clasp.Zip(h,Bag.face.mouth);
                else clasp.Show(null,0,false);
            }
            if(air)air.Follow(h);
        }

        void ActHand(in StoryHands h,ref BagPose p,out float x,out float y,out float size,out float roll,out float mouth,out bool visible)
        {
            float t=h.t;
            float force=h.tension;
            float follow=StoryHands.Double(t-.117f);
            bool blade=shot is "bladeLoop" or "sleeveTwice" or "lowerPoint";
            bool answer=shot=="answerTwice";
            visible=true;
            x=583;y=784;size=1.64f;roll=0;mouth=0;
            p.smile=-.54f;
            if(StoryHands.HasSword(shot)){
                float lag=shot=="sleeveTwice"?follow:Pulse(t,.845f,.14f)*force;
                float flinch=blade?Rise(t,.42f,.75f):h.reach;
                if(shot is "readyFall" or "catchFall"){x=564;y=800;size=1.74f;}
                x+=33*force-12*lag;
                roll=-3.4f*force+1.56f*lag;
                p.gaze=blade?new Vector2(-.8f,.86f):new Vector2(.84f,.62f);
                p.brow=-.68f;
                p.squint=.2f+.23f*flinch;
                p.blink=blade?(shot=="bladeLoop"?Rise(t,.31f,.76f):1-Rise(t,.24f,.6f)):BagPose.Blink(t,.23f);
                p.wide=force;
                p.pupil=-.26f*flinch;
                p.key=19*force-12*lag;
                p.tassel=22*force-17*lag;
                if(shot=="sleeveTwice")p.gaze=new Vector2(.69f,.34f);
                if(shot=="lowerPoint"){
                    p.blink=.47f*Pulse(t,.16f,.094f);
                    p.gaze=Vector2.Lerp(new Vector2(.69f,.34f),new Vector2(.96f,.76f),Rise(t,.18f,.76f));
                }
                if(shot=="readyFall"){
                    p.blink=BagPose.Blink(t,1.3f);
                    p.gaze=Vector2.Lerp(new Vector2(-.84f,.74f),new Vector2(.89f,.35f),Rise(t,.32f,.71f));
                    p.pupil=-.39f*Rise(t,.66f,1.47f);
                    p.wide=.5f*Rise(t,.69f,1.27f);
                }
                if(shot=="catchFall")mouth=.83f*Rise(t,.16f,.94f);
                return;
            }
            if(StoryHands.Down(shot) && !h.bracing){
                float knot=h.draw;
                float rip=shot=="ripcord"?Pulse(t,StoryHands.SnapTime,.091f):0;
                float tremble=knot*Sin(t*32)*Exp(-Abs(t-.81f)*1.95f);
                float wince=shot=="fray"?Pulse(t,1.076f,.239f)+.64f*Pulse(t,2.16f,.149f):0;
                x=616+tremble*3+18*rip-6*force+17*h.slack;
                y=798+7*h.slack;size=1.72f;
                roll=-.65f+2.6f*knot+.28f*tremble-4.6f*h.slack;
                p.gaze=Vector2.Lerp(new Vector2(.84f,.71f),new Vector2(-.97f,.68f),knot);
                if(shot=="ground")p.gaze=Vector2.Lerp(new Vector2(.82f,-.39f),p.gaze,Rise(t,.53f,1));
                if(shot=="bound")p.gaze=Vector2.Lerp(new Vector2(-.51f,.87f),new Vector2(.88f,.72f),Rise(t,.21f,1.27f));
                if(shot=="unwind"){
                    float glance=Pulse(t,1.67f,.26f);
                    p.gaze=Vector2.Lerp(p.gaze,new Vector2(.84f,.57f),glance);
                }
                // 끊어질 때 딱 한 번 감는다. 대장이 나올 때까지 눈을 떠서 지켜본다.
                p.blink=shot=="tearOpen"?.31f+.14f*Pulse(t,.56f,.15f):shot=="ripcord"?
                    Clamp01(Rise(t,1.192f,1.456f)-.69f*Rise(t,1.84f,2.58f)+.16f*Pulse(t,2.47f,.073f)):
                    Max(BagPose.Blink(t,1.6f,.46f),wince*.76f);
                if(shot is "tearOpen" or "ripcord")
                    p.gaze=Vector2.Lerp(p.gaze,new Vector2(.94f,.65f),shot=="tearOpen"?1:Rise(t,1.99f,2.56f));
                p.brow=-.72f;p.pupil=-.25f-.12f*wince;p.squint=.29f+.33f*knot;
                p.key=5*tremble+27*rip;
                mouth=(.78f-.65f*h.pinch)*(1-h.slack);
                return;
            }
            if(h.Caught){
                float bite=h.lash;
                float hit=shot=="snared"?Pulse(t,StoryHands.SnapShut,.081f):0;
                float lunge=h.shock;
                x=589-54*bite-20*hit+58*lunge;
                y=800+18*bite+116*lunge;
                size=1.74f+.13f*bite+.44f*lunge;
                p.gaze=new Vector2(.87f,.63f);
                p.wide=.9f-.41f*bite;p.pupil=-.43f;
                p.key=21*Sin(bite*PI)-18*hit;
                p.brow=-.76f;
                p.blink=hit;
                mouth=.85f-.52f*bite+.16f*hit;
                roll=-2.63f-3*bite+6*hit+7*lunge;
                return;
            }
            if(shot=="dropSteel"){
                float pop=Rise(t,.463f,.822f);
                float rattle=Pulse(t,.812f,.087f);
                x=1303+17*rattle;
                size=1.73f;
                y=508+size*175+6*rattle;
                roll=1.92f*rattle;
                p.blink=Pulse(t,.33f,.09f);
                p.gaze=Vector2.Lerp(new Vector2(.83f,.63f),new Vector2(-.73f,.58f),Rise(t,.22f,.69f));
                p.pupil=-.36f*pop;
                p.wide=.71f*pop*(1-Rise(t,1.07f,1.68f));
                p.brow=-.8f*pop;
                mouth=.04f*pop+.22f*rattle;
                p.zip=-17*mouth;
                p.key=14*rattle;
                return;
            }
            float rush=h.shock;
            float recoil=answer?0:h.Latch;
            float strain=answer?0:Pulse(t,1.287f,.328f)*Sin(66*t);
            const float side=1,baseX=1303;
            float jerk=answer?follow:0;
            visible=true;
            size=1.73f+3.41f*rush*rush;
            x=Lerp(baseX,960,rush)-side*(32*force-13*jerk)+5*strain;
            y=508+size*175-9*force+4*strain;
            mouth=answer?.04f:Clamp01(.04f+.96f*h.InsideMouth-.68f*recoil);
            roll=side*(3.8f*force-1.52f*jerk-4.5f*rush+.46f*strain);
            p.gaze=new Vector2(-side*.73f,.58f);
            p.pupil=-.36f+.14f*force;
            p.squint=answer?.58f:.64f*Rise(t,.77f,1.48f);
            p.wide=.45f*rush;
            p.brow=-.8f;
            p.zip=-17*mouth;
            p.key=16*force-12*jerk+strain*4;
            p.tassel=14*force-11*jerk;
        }

        void HandSounds(float previous)
        {
            float now=shotTime;
            if(shot=="letFall" || shot=="catchFall"){
                if(shot=="letFall" && previous<1.046f && now>=1.046f)Foley("Grip",.206f);
                previous=StoryHands.SwordTime(shot,previous);
                now=StoryHands.SwordTime(shot,now);
            }
            bool Hit(float at)=>previous<at && now>=at;
            var feed=session.ui.inventory.feeding;
            switch(shot){
                case "goldLift":
                    if(Hit(.585f))Foley("Grip",.18f);
                    break;
                case "goldPull":
                    if(Hit(.327f))Foley("Unspool",.71f);
                    break;
                case "goldLoose":
                    if(Hit(.28f))Accent(feed.leather,.092f);
                    break;
                case "goldMend":
                    if(Hit(.48f)||Hit(1.776f))Foley("MendOne",.59f);
                    break;
                case "goldWake":
                    if(Hit(5.67f))Foley("EveningWind",.23f);
                    break;
                case "undoSeam":
                    if(Hit(.37f))Foley("Tug",.24f);
                    if(Hit(.94f))Foley("Tug",.18f);
                    break;
                case "repairSeam":
                    if(Hit(.49f) || Hit(1.18f))Foley("Lined0",.22f);
                    break;
                case "holdGold":
                    if(Hit(.37f))Foley("Grip",.28f);
                    break;
                case "bothEnds":
                    if(Hit(.57f))Foley("Hamper",.102f);
                    if(Hit(StoryHands.Crack-.069f))Foley("Crust",.49f);
                    break;
                case "last":
                    if(Hit(.693f))Foley("Lined0",.186f);
                    if(Hit(1.472f))Foley("Tug",.103f);
                    break;
                case "walkingBack":
                    if(Hit(.099f))Accent(feed.leather,.22f);
                    if(Hit(.28f))Foley("Footfalls",.29f);
                    if(Hit(2.69f))Foley("Footfalls",.22f);
                    break;
                case "threadHome":
                    if(Hit(.14f))Accent(feed.leather,.22f);
                    if(Hit(1.312f))Foley("Grip",.29f);
                    if(Hit(2.17f))Foley("Lined0",.24f);
                    break;
                case "threadSalve":
                    if(Hit(.39f))Foley("Lined1",.26f);
                    if(Hit(.86f))Foley("Grip",.3f);
                    if(Hit(1.843f))Foley("Tug",.31f);
                    break;
                case "inTheFold":
                    if(Hit(.67f))Foley("Lined0",.14f);
                    break;
                case "lastOrder":
                    if(Hit(.51f))Foley("HuntStrain",.26f);
                    if(Hit(1.12f))Foley("Tug",.19f);
                    break;
                case "waymark":
                    if(Hit(.178f))Foley("Grip",.36f);
                    if(Hit(.722f))Foley("Lined1",.21f);
                    break;
                case "aidGrip":
                    if(Hit(.081f))Accent(session.routes.gate.swoop,.16f);
                    if(Hit(.438f))Accent(feed.metal,.16f);
                    if(Hit(.932f))Foley("Grip",.41f);
                    break;
                case "scoutRoad":
                    if(Hit(.07f))Foley("Footfalls",.33f);
                    break;
                case "mend":
                    if(Hit(.29f))Foley("Lined0",.237f);
                    if(Hit(.64f))Accent(feed.leather,.176f);
                    if(Hit(1.23f))Foley("Lined1",.22f);
                    if(Hit(1.61f))Foley("Grip",.234f);
                    break;
                case "crooked":
                    if(Hit(.67f))Foley("Lined0",.24f);
                    if(Hit(.882f))Accent(feed.leather,.23f);
                    if(Hit(1.19f))Foley("Grip",.31f);
                    if(Hit(1.68f))Foley("Tug",.17f);
                    break;
                case "dropSteel":
                    if(Hit(.24f))Accent(feed.leather,.32f);
                    if(Hit(.463f))Accent(session.routes.gate.swoop,.14f);
                    if(Hit(.537f))Accent(feed.zipper,.47f);
                    if(Hit(.944f))Accent(feed.metal,.42f);
                    if(Hit(1.114f))Accent(feed.metal,.19f);
                    if(Hit(1.286f))Foley("Tug",.23f);
                    break;
                case "lowerPoint":
                    if(Hit(.27f))Accent(feed.leather,.16f);
                    if(Hit(.76f))Accent(session.routes.gate.swoop,.16f);
                    break;
                case "readyFall":
                    if(Hit(.44f))Accent(feed.metal,.15f);
                    if(Hit(.86f))Foley("Grip",.29f);
                    if(Hit(1.46f))Accent(feed.leather,.22f);
                    break;
                case "missGold":
                    if(Hit(.41f))Accent(feed.leather,.31f);
                    if(Hit(.84f))Accent(feed.metal,.18f);
                    if(Hit(1.53f))Foley("Grip",.41f);
                    if(Hit(1.82f))Foley("Tug",.17f);
                    break;
                case "offerGold":
                    if(Hit(.46f))Accent(feed.leather,.29f);
                    if(Hit(.9f))Foley("Tug",.23f);
                    break;
                case "thumbWind":
                    if(Hit(.13f))Foley("Lined0",.243f);
                    if(Hit(.46f))Accent(feed.leather,.27f);
                    if(Hit(1.096f))Foley("Tug",.36f);
                    if(Hit(1.294f))Foley("Grip",.31f);
                    if(Hit(1.58f))Accent(feed.leather,.16f);
                    if(Hit(1.96f))Foley("Tug",.153f);
                    break;
                case "keepGold":
                    if(Hit(.18f))Foley("Lined0",.31f);
                    if(Hit(.44f))Accent(feed.leather,.22f);
                    if(Hit(.96f))Foley("Grip",.47f);
                    break;
                case "letGold":
                    if(Hit(.49f))Accent(feed.leather,.3f);
                    if(Hit(.94f))Foley("Grip",.16f);
                    if(Hit(1.92f))Accent(feed.leather,.19f);
                    break;
                case "bladeLoop":
                    if(Hit(.61f))Accent(feed.metal,.19f);
                    break;
                case "catchHilt": case "catchFall": case "letFall":
                    if(Hit(.21f))Accent(session.routes.gate.swoop,.13f);
                    if(Hit(.41f))Accent(feed.metal,.13f);
                    if(shot!="letFall" && Hit(.62f))Foley("Tug",.53f);
                    if(shot=="catchFall" && Hit(.724f))Foley("Lined0",.31f);
                    if(shot!="letFall" && Hit(.79f))Accent(feed.leather,.24f);
                    if(shot is "letFall" or "catchFall"){
                        if(Hit(StoryHands.FloorHit)){
                            Accent(feed.metal,shot=="letFall"?.31f:.41f);
                            if(shot=="letFall")Foley("Sword",.257f);
                        }
                        if(Hit(StoryHands.FloorHit+.21f))Accent(feed.leather,.21f);
                    }
                    break;
                case "tension":
                    if(Hit(.19f))Accent(session.routes.gate.swoop,.21f);
                    if(Hit(.38f))Accent(feed.zipper,.34f);
                    if(Hit(.899f)){
                        Accent(feed.metal,.28f);
                        Foley("Grip",.43f);
                    }
                    if(Hit(1.17f))Accent(feed.leather,.45f);
                    if(Hit(1.42f))Foley("Tug",.31f);
                    if(Hit(1.85f))Accent(feed.zipper,.18f);
                    break;
                case "snared":
                    if(Hit(.24f))Accent(session.routes.gate.swoop,.19f);
                    if(Hit(.64f))Accent(feed.zipper,.33f);
                    if(Hit(StoryHands.SnapShut)){Foley("Snare",.43f);Accent(feed.metal,.47f);}
                    break;
                case "slipLoop":
                    if(Hit(.69f))Accent(feed.leather,.21f);
                    break;
                case "testLoop":
                    if(Hit(.39f))Foley("Tug",.49f);
                    if(Hit(1.18f))Accent(feed.leather,.19f);
                    break;
                case "cinch":
                    if(Hit(.209f))Accent(feed.leather,.56f);
                    if(Hit(.41f))Accent(feed.metal,.29f);
                    if(Hit(.7f))Accent(session.routes.gate.swoop,.33f);
                    break;
                case "collapse":
                    if(Hit(.21f))Accent(session.routes.gate.swoop,.19f);
                    if(Hit(.334f))Accent(feed.leather,.54f);
                    if(Hit(StoryHands.Impact-.031f))Foley("HuntDepth",.67f);
                    if(Hit(StoryHands.Impact+.085f))Foley("Sword",.42f);
                    if(Hit(1.28f))Accent(feed.leather,.12f);
                    break;
                case "bound":
                    if(Hit(.82f))Foley("Tug",.47f);
                    if(Hit(1.21f))Accent(feed.leather,.33f);
                    break;
                case "fray":
                    if(Hit(.493f))Accent(feed.leather,.303f);
                    if(Hit(.785f))Foley("Tug",.46f);
                    if(Hit(StoryHands.FirstSplit+.116f))Foley("Seam",.53f);
                    if(Hit(StoryHands.EaseKnot+.14f))Accent(feed.leather,.258f);
                    break;
                case "ratchet":
                    if(Hit(.18f))Accent(feed.zipper,.31f);
                    if(Hit(.387f) && !Foley("HuntLatch",.39f))Accent(feed.metal,.24f);
                    break;
                case "staunch":
                    if(Hit(.43f))Foley("Grip",.28f);
                    if(Hit(.82f))Foley("Lined0",.35f);
                    if(Hit(1.78f))Foley("Tug",.29f);
                    if(Hit(2.52f))Foley("Lined0",.19f);
                    break;
                case "ripcord":
                    if(Hit(.16f))Accent(feed.zipper,.26f);
                    if(Hit(.42f))Accent(feed.metal,.22f);
                    if(Hit(StoryHands.SnapTime-.16f))Foley("Tug",.56f);
                    if(Hit(StoryHands.SnapTime))Foley("Seam",.67f);
                    if(Hit(StoryHands.SnapTime+.65f))Accent(feed.leather,.28f);
                    break;
                case "tearOpen":
                    if(Hit(.693f))Foley("Lined0",.29f);
                    if(Hit(1.223f))Accent(feed.leather,.24f);
                    if(Hit(2.183f))Foley("Grip",.29f);
                    break;
                case "unwind":
                    if(Hit(.87f))Foley("Grip",.36f);
                    break;
                case "quiet":
                    if(Hit(.46f))Accent(feed.leather,.13f);
                    if(Hit(1.355f))Foley("Lined0",.261f);
                    if(Hit(1.52f))Accent(feed.metal,.086f);
                    break;
                case "passage":
                case "seam":
                    if(Hit(StoryAir.WaterHit))Foley("Spill",.76f);
                    if(Hit(StoryAir.CupHit))Foley("CupRim",.56f);
                    if(Hit(StoryAir.CupHit+StoryAir.Rebound))Foley("CupRim",.21f);
                    if(Hit(StoryAir.CupHit+StoryAir.Rebound+StoryAir.Rock))Foley("CupRim",.088f);
                    if(Hit(StoryAir.WaterHit+.694f))Foley("Bead",.26f);
                    if(shot=="seam" && Hit(.79f))Foley("Footfalls",.205f);
                    if(Hit(.83f))Accent(feed.leather,.2f);
                    if(Hit(1.58f))Accent(feed.leather,.19f);
                    break;
                case "openStar":
                    if(Hit(.12f))Accent(feed.leather,.21f);
                    if(Hit(StoryHands.FirstStitch))Foley("Tug",.36f);
                    if(Hit(.65f))Foley("Grip",.23f);
                    if(Hit(1.09f))Accent(feed.leather,.18f);
                    if(Hit(StoryHands.LastStitch))Foley("Seam",.46f);
                    if(Hit(1.65f))Foley("Chime",.23f);
                    break;
            }
        }
    }
}
