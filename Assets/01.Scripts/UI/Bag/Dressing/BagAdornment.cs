using System;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace GameLab.UI
{
    public sealed partial class TalkingBag
    {
        BagAdornment runGear;

        void WearEndless(BagCloset outfit)
        {
            if(!runGear){
                // Capture only the prefab. The rings must never enter the story's restore list.
                original??=new Original(this);
                runGear=gameObject.AddComponent<BagAdornment>();
                runGear.bag=this;
                runGear.root=root;
                BagAdornment.LoadCharms(out runGear.trinket,out runGear.hoop);
            }
            var look=BagLook.ById(outfit.selected);
            runGear.FitRun(look.id);
            runGear.Mount(look,outfit.Slots);
            if(Owner.Run.battlePanel.bag==this)runGear.Sound(BagAcoustics.Cue.Enter);
        }

        internal Vector2 PinPoint(Vector2 home)
        {
            if(home.y>585)home.y-=leather.Fold;
            return leather.Warp(home);
        }
    }

    // All units are local to the unscaled inventory, including the brass rivet at the pivot.
    internal sealed class BagAdornment : MonoBehaviour
    {
        internal TalkingBag bag;
        internal UiRoot root;
        internal BagLook look;
        internal Action<int> picked;
        internal Action afterPose;
        internal RectTransform Socket(int index)=>hinges[index]?.mount;
        internal int selected=-1;
        internal Sprite[] trinket;
        internal Sprite hoop;
        StoryLeather costume;
        Material gaze;
        BagAura.Rhythm rhythm;
        BagAcoustics sound;
        BagRelief relief;
        internal void BernAward(float clock){if(relief!=null)relief.BernAward=clock;}
        BagFiligree inlay;
        BagWardrobeParts detail;
        internal bool Sound(BagAcoustics.Cue cue,bool browsing=false)
        {
            float start=0;
            if(relief!=null){
                if(cue is BagAcoustics.Cue.Open or BagAcoustics.Cue.Close)
                    start=relief.Aim(cue==BagAcoustics.Cue.Open);
                if(cue is BagAcoustics.Cue.Enter or BagAcoustics.Cue.Leave)
                    relief.Respond(cue==BagAcoustics.Cue.Enter);
            }
            bool accepted=sound&&sound.Play(cue,start,browsing);
            if(!look.Articulated&&(accepted||(int)cue<4)){
                if(!browsing){
                    gesture=0;
                    if(!root.reduceMotion)bag.FittingPose.Sway?.Strike(cue);
                }
                if(inlay)inlay.Touch(cue,browsing);
                if(detail)detail.StartMove(cue,browsing);
            }
            return accepted;
        }
        Image top;
        readonly Hinge[] hinges=new Hinge[4];
        sealed class Hinge
        {
            internal RectTransform mount;
            internal Image charm,socket,light;
            internal float speed,swing,weight,cool;
            internal Material surface;
            internal PendantLink link;
            internal bool inlaid;
            internal int id=-1;
        }
        static readonly int[] Tone={1,1,0,2,2,4,4,4,3,1,3,3,3,1,3,2,3,1,0,2,0,1,3,5,
            1,0,3,2,3,5,2,2,1,0,
            3,0,1,3,3,2,1,2,2,1,4,3,5,3,2,3,2,0
        };
        const int FirstRelic=24;
        static readonly int Enamel=Shader.PropertyToID("_Enamel");
        Shader cut;
        static readonly int[] Height={94,92,94,95,92,95,91,97,93,94,
            95,99,96,89,96,91,89,96,92,96,94,95,96,94,106,107,101,98
        };
        static readonly float[] Weight={.67f,1.26f,1.05f,1.24f,1.38f,.82f,1.08f,.75f,1.24f,.84f,
            1.16f,.86f,.79f,1.31f,1.21f,0.97f,1.18f,0.88f,1.26f,0.74f,0.86f,1.38f,0.96f,1.23f,1.16f,1.29f,1.22f,1.07f
        };
        static readonly int[] Bail={199,200,548,541,887,886,1230,1229,1576,1571,
            176,176,528,528,880,880,1232,1232,176,176,528,528,880,880,1232,1232,176,176
        };
        readonly AudioClip[] tones=new AudioClip[Height.Length];
        static readonly string[] Voices={"Bell","Silk","Crystal","Clasp","Wood","Pearl"};
        float gesture;
        readonly AudioClip[] chimes=new AudioClip[Voices.Length];
        void Awake(){
            for(int i=0;i<chimes.Length;i++)
                chimes[i]=Resources.Load<AudioClip>(BagLook.Path+"chime"+Voices[i]);
        }
        float lastShift,impulse,nextNote,ringUntil;
        // Swing, reflected light and the chime window share one animation clock.
        float motionTime;
        bool folded;

        internal static void LoadCharms(out Sprite[] sprites,out Sprite eyelet)
        {
            sprites=new Sprite[BagLook.Trinkets.Length];
            for(int page=0;page<2;page++){
                var tex=Resources.Load<Texture2D>(BagLook.Path+(page==0?"ringsA":"ringsB"));
                for(int i=0;i<12;i++){
                    int a=i%4,b=i/4;
                    int x=Mathf.RoundToInt(a*tex.width/4f);
                    int w=Mathf.RoundToInt((a+1)*tex.width/4f)-x;
                    int h=tex.height/3;
                    var rect=new Rect(x,tex.height-h*(b+1),w,h);
                    var sprite=Sprite.Create(tex,rect,new Vector2(.5f,.9f),100,0,SpriteMeshType.FullRect);
                    sprite.name=BagLook.Trinkets[i+12*page];
                    sprites[i+12*page]=sprite;
                }
            }
            // The centre of the bail is the pivot, not the bounding-box centre of the pendant.
            var atlas=Resources.Load<Texture2D>(BagRelief.Folder+"talismans");
            for(int i=0;i<Bail.Length;i++){
                if(i==10)atlas=Resources.Load<Texture2D>(BagRelief.Folder+"talismansExtra");
                if(i==26)atlas=Resources.Load<Texture2D>(BagRelief.Folder+"talismansBern");
                var cut=new Rect(Bail[i]-164,atlas.height-(i%2==0?2:445)-440-(i>=18&&i<26?887:0),328,440);
                var charm=Sprite.Create(atlas,cut,new Vector2(.5f,.918f),100,0,SpriteMeshType.FullRect);
                charm.name=BagLook.Trinkets[FirstRelic+i];
                sprites[FirstRelic+i]=charm;
            }
            var t=sprites[0].texture;
            eyelet=Sprite.Create(t,new Rect(124,t.height-80,81,80),Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
        }
        internal static Image ImageAt(Transform parent,string label,float w,float h)
        {
            var g=new GameObject(label,typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));
            var r=(RectTransform)g.transform;
            r.SetParent(parent,false);
            r.sizeDelta=new Vector2(w,h);
            var i=g.GetComponent<Image>();
            i.raycastTarget=false;
            return i;
        }
        Hinge Make(int index)
        {
            var hit=ImageAt(bag.rig,"Ring "+index,67,67);
            hit.color=Color.clear;
            var r=hit.rectTransform;
            r.anchorMin=r.anchorMax=new Vector2(0,1);
            var glow=ImageAt(r,"Focus",48,48);
            glow.sprite=hoop;
            var seat=ImageAt(r,"Brass",22,22);
            seat.sprite=hoop;
            var charm=ImageAt(r,"Charm",68,91);
            charm.rectTransform.pivot=new Vector2(.5f,.90f);
            charm.rectTransform.anchoredPosition=Vector2.zero;
            if(picked!=null){
                hit.raycastTarget=true;
                var btn=hit.gameObject.AddComponent<Button>();
                btn.targetGraphic=seat;
                btn.onClick.AddListener(()=>{root.PlayButton();picked(index);});
                charm.raycastTarget=true;
            }
            return new Hinge{mount=r,socket=seat,charm=charm,light=glow};
        }

        internal static float CharmHeight(int slot,int id)=>
            slot>1?79:id>=FirstRelic?Height[id-FirstRelic]:id is 11 or 8 or 20 or 17?87:99;

        internal void Accessories(int[] slots)
        {
            if(look.id=="bern"&&relief!=null){
                relief.HasHand=slots.Length>0&&slots[0]==50;
                relief.HasBell=slots.Length>1&&slots[1]==51;
                relief.InBattle=picked==null;
            }
            for(int i=0;i<4;i++){
                var h=hinges[i]??=Make(i);
                h.mount.gameObject.SetActive(i<slots.Length);
                h.mount.GetComponent<Image>().enabled=true;
                if(i>=slots.Length)continue;
                int id=slots[i];
                bool change=h.id!=id;
                h.id=id;
                h.charm.enabled=id>=0;
                if(change){
                    bool inset=id>=FirstRelic;
                    if(id>=0&&!h.link)h.link=h.charm.gameObject.AddComponent<PendantLink>();
                    if(h.link){
                        h.link.ResetWeight(id);
                        h.link.enabled=id>=0;
                    }
                    if(h.inlaid!=inset){
                        h.charm.material=null;
                        if(h.surface)Destroy(h.surface);
                        h.surface=null;
                        h.inlaid=inset;
                    }
                    if(inset&&!h.surface){
                        if(!cut)cut=Resources.Load<Shader>(BagRelief.Folder+"CharmCut");
                        if(cut&&cut.isSupported)h.surface=new Material(cut){hideFlags=HideFlags.HideAndDontSave};
                    }
                }
                h.socket.enabled=true;
                h.socket.color=id<0?new Color(1,.94f,.78f,.87f):new Color(.66f,.43f,.22f);
                if(id>=0){
                    var sprite=trinket[id];
                    h.charm.material=h.surface=BagAura.Surface(sprite,Tone[id],id,h.surface);
                    h.charm.rectTransform.pivot=new Vector2(.5f,id>=FirstRelic?.918f:.9f);
                    h.charm.rectTransform.anchoredPosition=Vector2.zero;
                    float size=CharmHeight(i,id);
                    h.charm.sprite=sprite;
                    h.charm.rectTransform.sizeDelta=new Vector2(size*sprite.rect.width/sprite.rect.height,size);
                    h.weight=id>=FirstRelic?Weight[id-FirstRelic]:id is 2 or 3 or 8 or 11 or 16 or 22 ? 1.33f:id is 0 or 5 or 17 or 21?.73f:1;
                }else h.weight=1;
                if(change){
                    h.cool=0;
                    h.speed=0;
                    h.swing=root.reduceMotion ? 0 : (i%2==0?6.5f:-6.5f);
                }
            }
            Refresh(0);
        }

        void Part(Texture2D tex,string label,float y1,float y2,float topY,float density)
        {
            float y=Mathf.Max(0,tex.height-(y2-topY)*density);
            float h=Mathf.Min((y2-y1)*density,tex.height-y);
            var p=costume[label];
            Object.Destroy(p.sprite);
            p.sprite=Sprite.Create(tex,new Rect(0,y,tex.width,h),Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
            p.sprite.name=look.id+"."+label;
            p.x=240-tex.width/density*.5f;
            p.y=y1;p.w=tex.width/density;p.h=y2-y1;
        }

        Image[] walls;
        Vector3 homeScale;
        Vector2 homePosition;
        bool fitted;

        // Open silhouettes measured in the prefab's local space. Keep the parent slot
        // free for battle, sorting and travel. Scale graphics and input areas together.
        internal void FitRun(string id)
        {
            (int width,int top,int bottom) bounds=id switch {
                "hero" => (530,-82,720),
                "clock" => (471,-4,709),
                "spell" => (476,-17,712),
                "lucia" => (500,-29,722),
                "fury" => (508,-32,727),
                "shade" => (501,-38,713),
                "loom"    => (486,   6,730),
                "bell"    => (480, -24,694),
                "eclipse" => (493, -30,690),
                "hour"    => (562,-62,748),
                "theatre" => (706,-155,775),
                "bern"    => (558,-88,688),
                "light"   => (661,-134,721),
                "dark"    => (605,-124,723),
                "myth"    => (685,-146,760),
                "cosmos"  => (563, -92,750),
                "witch"   => (653,-172,724),
                _=>default
            };
            if(bounds.width==0)return;
            // The base silhouette runs from y=2 to y=682. Allow eight units per side
            // for wing tips so wide skins retain as much usable grid space as possible.
            float scale=Mathf.Min((TalkingBag.OpenWidth+16)/bounds.width,680f/(bounds.bottom-bounds.top));
            var frame=(RectTransform)bag.transform;
            homeScale=frame.localScale;
            homePosition=frame.anchoredPosition;
            float pivot=frame.rect.yMax;
            float centre=(bounds.top+bounds.bottom)*.5f;
            float offset=pivot-342f+(centre-pivot)*scale;
            frame.localScale=new Vector3(homeScale.x*scale,homeScale.y*scale,homeScale.z);
            frame.anchoredPosition=homePosition+Vector2.up*(offset*homeScale.y);
            fitted=true;
        }

        void ReleaseLook()
        {
            relief?.Dispose();relief=null;
            bag.Wear(null);
            costume?.Dispose();costume=null;
            if(gaze){Destroy(gaze);gaze=null;}
            look=null;
        }

        internal void Unmount()
        {
            if(fitted){
                var frame=(RectTransform)bag.transform;
                frame.localScale=homeScale;
                frame.anchoredPosition=homePosition;
                fitted=false;
            }
            if(look==null)return;
            ReleaseLook();
            if(inlay)inlay.enabled=false;
            if(detail)detail.enabled=false;
            foreach(var h in hinges)if(h!=null)h.mount.gameObject.SetActive(false);
            var pose=bag.FittingPose;
            pose.Sway=null;
            pose.SplitFittings=pose.SeparateMedal=false;
            pose.ShoulderSpan=224;
            foreach(var image in walls){
                image.maskable=true;
                image.RecalculateClipping();
            }
            enabled=false;
        }

        internal void Mount(BagLook design,int[] slots)
        {
            // Bellows retracts the leather. Only bypass its stencil, never the item viewport.
            if(walls==null){
                var masked=new System.Collections.Generic.List<Image>();
                foreach(var wall in bag.body.GetComponentsInChildren<BagLeather>(true)){
                    var image=wall.GetComponent<Image>();
                    if(image.maskable)masked.Add(image);
                }
                walls=masked.ToArray();
            }
            if(!enabled||look==null)foreach(var image in walls){
                image.maskable=false;
                image.RecalculateClipping();
            }
            enabled=true;
            if(!sound)sound=bag.gameObject.AddComponent<BagAcoustics>();
            sound.Wear(root,design.id);
            if(look!=design){
                ReleaseLook();
                gesture=0;
                ringUntil=0;
                look=design;
                if(detail)detail.enabled=false;
                if(BagWardrobeParts.Built(look.id)){
                    if(!detail)detail=BagWardrobeParts.Make(bag);
                    detail.Fit(look.id);
                    if(inlay)detail.transform.SetSiblingIndex(inlay.transform.GetSiblingIndex());
                }
                if(look.Articulated){
                    var panel=Resources.Load<Texture2D>(look.Art);
                    relief=BagRelief.Create(bag,look,panel);
                    if(picked!=null&&relief!=null&&!bag.Folded&&!root.reduceMotion)Sound(BagAcoustics.Cue.Open);
                }
                if(look.id!="base" && relief==null){
                    costume=new StoryLeather(look.Custom?"bread":look.id);
                    if(look.Custom){
                        var tex=Resources.Load<Texture2D>(look.Art);
                        float d=(look.button-look.strip)/401.4f;
                        float y=228.6f-look.strip/d;
                        // One density across all pieces. The hem and flap both overlap the wall by the source seam allowance.
                        // The eclipse cap has a 42 px seam allowance above the rail. Lift the
                        // complete cap, keeping the iris, inventory and action on their prefab anchors.
                        float cap=look.id=="eclipse" ? y-42/d : y;
                        // Leave the lower wing tips on the flap. The material reveals
                        // the rounded hem as the pocket slides underneath.
                        var covered=BagWardrobeParts.Built(look.id)?Resources.Load<Texture2D>(BagLook.Path+"Wardrobe/shell_"+look.id):tex;
                        Part(covered,"flap",cap,look.id switch { "survivor"=>247.6f, "eclipse"=>327f, _=>282f },cap,d);
                        Part(tex,"wall",246,585.6f,y,d);
                        Part(tex,"foot",584f,y+tex.height/d,y,d);
                        if(look.id!="survivor"){
                            gaze=BagGaze.Make(look.id,tex,d,cap);
                            rhythm=new BagAura.Rhythm(look.id);
                            var iris=bag.face.iris.sprite;
                            gaze.SetTexture("_Iris",iris.texture);
                            gaze.SetVector("_EyeUV",UnityEngine.Sprites.DataUtility.GetOuterUV(iris));
                        }
                    }
                    bag.Wear(costume);
                    if(look.Custom){
                        foreach(var g in new[]{bag.face.bed,bag.face.iris,bag.face.lid,bag.face.jaw,bag.joints[4].GetComponent<Image>(),bag.joints[7].GetComponent<Image>()})g.enabled=false;
                        top=bag.face.transform.Find("bag-face").GetComponent<Image>();
                        top.material=gaze;
                    }
                }
                // Wear rebuilds the leather. Attach only after that replacement.
                // Half-width at the underside of each flap, in inventory coordinates.
                // Keep the hinge covered even when the pocket below it is narrower.
                bag.FittingPose.ShoulderSpan=look.id switch {
                    "survivor" or "void" or "eclipse"=>240,
                    "loom" or "sun" or "dragon" or "left" or "hero" or "fury"=>229,
                    "scale" or "wood" or "stars" or "letter" or "spell"=>220,
                    _=>224
                };
                bag.FittingPose.SplitFittings=look.id is "bread" or "release" or "hunger";
                bag.FittingPose.SeparateMedal=true;
                if(!look.Articulated&&!inlay)inlay=BagFiligree.Make(bag);
                if(inlay)inlay.Wear(look);
                impulse=0;
                bag.FittingPose.Sway=look.id=="survivor" ? null : new BagSway(look.id);
                folded=bag.Folded;lastShift=bag.body.rect.height;
            }
            Accessories(slots);
        }

        internal void Tug(float power=1)
        {
            if(gesture>=.96f)gesture=0;
            impulse+=power;
            if(!root.reduceMotion)bag.FittingPose.Sway?.Nudge(power);
            ringUntil=motionTime+.55f;
        }
        void LateUpdate()=>Advance(Time.unscaledDeltaTime);
        internal void Advance(float elapsed)
        {
            if(!bag||look==null)return;
            float dt=Mathf.Min(elapsed,.05f);
            motionTime+=dt;
            sound.Step(dt);
            float vowel=picked==null ? bag.face.Pose.mouth : sound.Aperture;
            if(gaze)gaze.SetFloat("_Vowel",vowel);
            else if(relief==null&&sound.Aperture>.01f&&look.id!="survivor"&&look.id!="release"){
                var f=bag.face;
                f.jaw.sprite=f.mouth[Mathf.RoundToInt(sound.Aperture*(f.mouth.Length-1))];
            }
            if(look.id=="bern"&&relief!=null){
                relief.Tick(elapsed,root.reduceMotion,bag.face.Pose,vowel);
                if(relief.StrikeBell&&!root.reduceMotion){
                    const int bell=51-FirstRelic;
                    if(!tones[bell])tones[bell]=Resources.Load<AudioClip>(BagRelief.Folder+"charm51");
                    root.PlayAccent(tones[bell],.25f);
                    nextNote=motionTime+.73f;
                }
                Refresh(dt);
                return;
            }
            Refresh(dt);
            if(inlay&&inlay.enabled)inlay.Tick(dt,root.reduceMotion,vowel);
            if(detail)detail.Step(dt,root.reduceMotion);
            relief?.Tick(elapsed,root.reduceMotion,bag.face.Pose,vowel);
        }
        void Refresh(float dt)
        {
            gesture=root.reduceMotion?1:Mathf.Min(1,gesture+dt*(look.id=="eclipse" ? .46f : 1f));
            if(gaze)BagAura.Step(gaze,gesture,root.reduceMotion,TalkingBag.FoldTravel-bag.body.rect.height,ref rhythm,dt);
            var pose=bag.face.Pose;
            if(gaze)gaze.SetVector("_Focus",new Vector4(pose.gaze.x,pose.gaze.y,pose.blink,pose.magnify));
            float movement=(bag.body.rect.height-lastShift)/339.6f;
            lastShift=bag.body.rect.height;
            if(folded!=bag.Folded){folded=bag.Folded;Tug(folded?-1.4f:1.25f);}
            float strongest=0;
            int tone=-1,source=-1;
            for(int i=0;i<look.pins.Length;i++){
                var h=hinges[i];
                var home=look.pins[i];
                if(look.id=="watch"&&i<2){
                    // Catch the real eyelet on the wall. As the pleat closes it disappears
                    // under the bronze wing, so its bail is carried up to the wing tip.
                    float tuck=Mathf.Clamp01((TalkingBag.FoldTravel-bag.body.rect.height)/92f);
                    home.y=Mathf.Lerp(251.2f,212,tuck);
                }
                if(look.id=="bern"&&relief!=null)home+=relief.ShoulderOffset(i);
                var anchor=bag.PinPoint(home);
                // Only the two close-set pairs on the mail and clock bags need smaller
                // hit boxes while folded. Never move the eyelets off the leather.
                if(picked!=null&&(look.id=="letter"||look.id=="watch")){
                    bool near=bag.body.rect.height<34;
                    var size=near?new Vector2(50,34):new Vector2(67,67);
                    if(h.mount.sizeDelta!=size){
                        h.mount.sizeDelta=size;
                        h.light.rectTransform.sizeDelta=Vector2.one*(near?31:48);
                    }
                }
                h.mount.anchoredPosition=new Vector2(anchor.x,-anchor.y);
                h.light.enabled=selected==i;
                if(h.light.enabled)h.light.color=new Color(1,.94f,.52f,root.reduceMotion?.9f:.78f+.19f*Mathf.Sin(motionTime*4));
                float side=(i%2==0?1:-1);
                float prior=h.swing;
                float neutral=0;
                if(root.reduceMotion){h.speed=h.swing=0;}
                else{
                    float freq=10f/Mathf.Sqrt(h.weight);
                    float rate=1.47f+i*.11f;
                    float idle=1.7f*Mathf.Sin(motionTime*rate+i*1.7f);
                    if(h.inlaid){
                        // The ring moves as the leather breathes. Listen at the local low point.
                        prior-=1.7f*Mathf.Sin((motionTime-dt)*rate+i*1.7f);
                        neutral=idle;
                    }
                    if(look.id=="bern"&&relief!=null)idle+=relief.ChainPull(i);
                    h.speed+=side*(impulse*107+movement*(i>1?119:33))/h.weight;
                    int steps=Mathf.Max(1,Mathf.CeilToInt(dt*100));
                    float step=dt/steps;
                    for(int j=0;j<steps;j++){
                        h.speed+=((idle-h.swing)*freq*freq-h.speed*5.4f)*step;
                        h.swing+=h.speed*step;
                    }
                }
                if(h.id>=0&&dt>0&&!root.reduceMotion){
                    int k=Tone[h.id];
                    h.cool-=dt;
                    float velocity=Mathf.Abs(h.speed);
                    // Match the energy of heavier pendants to the same single chime threshold.
                    float strike=h.inlaid ? velocity*Mathf.Sqrt(h.weight) : velocity;
                    if(prior*(h.swing-neutral)<=0&&strike>30f&&h.cool<=0){
                        h.cool=.46f;
                        float score=velocity*(selected==i?2:1);
                        if(score>strongest){strongest=score;tone=k;source=h.id;}
                    }
                }
                if(h.id>=0)BagAura.Tilt(h.surface,h.swing,h.speed,motionTime,root.reduceMotion);
                float angle=Mathf.Clamp(h.swing,-12f,12f);
                if(look.id=="letter"&&h.id>=0&&i!=1&&hinges[i==0?2:0].id>=0){
                    // Two straps share a seam. The upper drop fans out as the flap closes.
                    float tuck=1-Mathf.SmoothStep(0,1,bag.body.rect.height/90f);
                    angle+=tuck*(i==0?-24f:12f);
                }
                h.charm.rectTransform.localRotation=Quaternion.Euler(0,0,angle);
                if(h.id>=0&&h.link){
                    h.link.Step(dt,angle,h.speed,h.weight,root.reduceMotion);
                    if(h.surface&&h.surface.shader==cut)
                        h.surface.SetVector(Enamel,new Vector4(h.id-FirstRelic,h.link.Catch,h.speed/100,0));
                }
            }
            afterPose?.Invoke();
            if(tone>=0&&motionTime>=nextNote&&motionTime<ringUntil){
                nextNote=motionTime+.73f;
                if(source>=FirstRelic){
                    int index=source-FirstRelic;
                    if(!tones[index])tones[index]=Resources.Load<AudioClip>(BagRelief.Folder+"charm"+source);
                    float measured=Mathf.Lerp(.082f,.144f,Mathf.InverseLerp(24,160,strongest));
                    root.PlayAccent(tones[index],measured);
                }else{
                    float loud=tone is 0 or 2?.14f:.21f;
                    if(!look.Articulated)loud*=Mathf.Lerp(.43f,1.07f,Mathf.InverseLerp(24,155,strongest));
                    root.PlayAccent(chimes[tone],loud);
                }
            }
            impulse=0;
        }
        void OnDestroy()
        {
            if(bag && bag.FittingPose!=null){
                bag.FittingPose.Sway=null;
                bag.FittingPose.SplitFittings=false;
                bag.FittingPose.SeparateMedal=false;
            }
            if(picked==null && trinket!=null){
                foreach(var sprite in trinket)if(sprite)Destroy(sprite);
                if(hoop)Destroy(hoop);
            }
            if(inlay)Destroy(inlay.gameObject);
            if(detail)Destroy(detail.gameObject);
            relief?.Dispose();relief=null;
            foreach(var h in hinges)if(h!=null && h.surface)Destroy(h.surface);
            costume?.Dispose();if(gaze)Destroy(gaze);
        }
    }

    // The small bail turns on the fixed ring. A second joint just above the ornament
    // lets the metal weight lag behind the short chain, without pulling the ring loose.
    internal sealed class PendantLink : BaseMeshEffect
    {
        float angle,velocity;
        int shape;
        bool applied;
        internal float Catch => angle;
        internal void ResetWeight(int index)
        {
            shape=index;
            velocity=angle=0;
            applied=false;
            if(graphic)graphic.SetVerticesDirty();
        }
        internal void Step(float dt,float chain,float speed,float weight,bool still)
        {
            float last=angle;
            if(still)velocity=angle=0;
            else{
                // Coupled angular spring. The lower fitting settles after a heavy charm.
                float w=23f/Mathf.Sqrt(weight);
                int samples=Mathf.Max(1,Mathf.CeilToInt(dt*120));
                float h=dt/samples;
                for(int i=0;i<samples;i++){
                    float slack=shape switch {
                        0 or 1 or 5 or 13 or 17 or 21=>.051f,
                        2 or 3 or 8 or 11 or 16 or 22=>.024f,
                        24 or 31=>.047f,
                        _=>.035f
                    };
                    float trail=Mathf.Clamp(-speed*slack,-4,4);
                    velocity+=((trail-angle)*w*w-velocity*14f)*h;
                    angle+=velocity*h;
                }
                angle=Mathf.Clamp(angle,-12f-chain,12f-chain);
            }
            if(!applied||Mathf.Abs(last-angle)>.0001f){
                graphic.SetVerticesDirty();
                applied=true;
            }
        }
        // Height of the first free joint below each brass loop, measured on
        // the atlas. The bail stays flush against its socket.
        static readonly float[] Ends={
            .204f,.267f,.254f,.284f, .265f,.253f,.236f,.267f,
            .225f,.264f,.271f,.342f, .236f,.223f,.243f,.264f,
            .31f,.321f,.281f,.273f, .304f,.308f,.303f,.270f,
            .245f,.254f,.259f,.244f,.267f,.237f,.285f,.25f,.256f,.29f,
            363f/1024,354f/1024,0.22474f,0.22384f,0.22653f,0.22653f,0.23013f,0.23102f,0.22294f,0.22294f,0.22115f,0.22115f,0.21576f,0.21576f,0.26405f,0.27539f,.24f,.28f
        };
        public override void ModifyMesh(VertexHelper m)
        {
            if(!IsActive()||m.currentVertCount!=4||(uint)shape>=(uint)Ends.Length||Mathf.Abs(angle)<.002f)return;
            UIVertex v=default;
            m.PopulateUIVertex(ref v,0);
            Vector2 low=v.uv0;
            m.PopulateUIVertex(ref v,2);
            Vector2 high=v.uv0;
            var rect=graphic.rectTransform.rect;
            float joint=Ends[shape],hinge=rect.yMax-rect.height*joint;
            m.Clear();
            for(int y=0;y<5;y++){
                float s=y switch{0=>0,1=>joint-.042f,2=>joint,3=>joint+.042f,_=>1};
                float radians=Mathf.Deg2Rad*angle*Mathf.SmoothStep(0,1,(s-joint+.042f)/.084f);
                float sin=Mathf.Sin(radians),cos=Mathf.Cos(radians);
                float dy=rect.yMax-s*rect.height-hinge;
                for(int x=0;x<2;x++){
                    float dx=x==0?rect.xMin:rect.xMax;
                    v.position=new Vector3(dx*cos-dy*sin,hinge+dx*sin+dy*cos);
                    v.uv0=new Vector2(x==0?low.x:high.x,Mathf.LerpUnclamped(high.y,low.y,s));
                    m.AddVert(v);
                }
                if(y==0)continue;
                int a=2*y;
                m.AddTriangle(a-2,a-1,a+1);
                m.AddTriangle(a+1,a,a-2);
            }
        }
    }
}
