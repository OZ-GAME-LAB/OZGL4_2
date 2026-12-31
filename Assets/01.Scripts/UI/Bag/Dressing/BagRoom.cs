using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using static GameLab.UI.BagAdornment;
using Mark = GameLab.UI.BagEngraving.Mark;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        UiControl wardrobe;
        BagRoom room;
        internal Func<string> readOutfit=BagCloset.Load;
        internal Action<string> writeOutfit=BagCloset.Save;
        internal BagCloset EndlessOutfit {get;private set;}
        internal GameObject DressingButton=>wardrobe?wardrobe.gameObject:null;

        void AddDressing()
        {
            if(ui.Current!="title"){
                if(wardrobe)wardrobe.gameObject.SetActive(false);
                return;
            }
            var sample=Widget("control_j-btn_1");
            if(!wardrobe){
                var copy=Instantiate(sample.anchor,sample.anchor.parent,false);
                copy.name="Bag dressing";
                wardrobe=copy.GetComponentInChildren<UiControl>(true);
                wardrobe.Clicked+=_=>EnterDressing();
            }
            // UiWidget.Apply brings even the full-screen backdrop to the front on each visit.
            wardrobe.transform.SetAsLastSibling();
            wardrobe.gameObject.SetActive(true);
            foreach(var t in wardrobe.GetComponentsInChildren<TMP_Text>(true))if(t.name!="Shortcut")t.text="가방 꾸미기";
            wardrobe.command="dressing";
            wardrobe.Refresh();
            var place=sample.anchor.anchoredPosition;
            ((RectTransform)wardrobe.transform).anchoredPosition=place;
            for(int i=1;i<=3;i++)Widget("control_j-btn_"+i).anchor.anchoredPosition=place+Vector2.down*(95*i);
        }
        // RunSession.Start records the opening loadout before any runs. Use
        // a detached inventory so a preview cannot spend or move real items.
        internal BagInventory DressingInventory(int mode)
        {
            var preview=new BagInventory{MaxWidth=Bag.MaxWidth,MaxHeight=Bag.MaxHeight,ExpansionBatch=Bag.ExpansionBatch};
            if(mode==2)preview.ResetGrid(6,4);
            else if(mode==3)preview.ResetGrid(5,5);
            else preview.ResetGrid(initialCells);
            foreach(var gear in initialItems)preview.TryAddAt(gear.data,gear.cell,out _);
            if(mode==1)preview.GrantExpansion(preview.ExpansionBatch);
            return preview;
        }

        internal void EnterDressing()
        {
            if(ui.Current!="title"||Root.HasModal||Root.IsBlocked)return;
            if(!room){
                var prefab=Resources.Load<BagRoomArt>(BagLook.Path+"Room").dressing;
                room=Instantiate(prefab,Root.popupLayer,false);
                room.Bind(this);
            }
            room.Show();
        }
    }

    internal sealed partial class BagRoom : MonoBehaviour
    {
        UiRoot root;
        RunSession run;
        const float SeatX=1298, SeatY=810;
        [SerializeField] RectTransform page,cards,hooks,stage,modeGem;
        [SerializeField] RectTransform[] flourish=new RectTransform[2];
        [SerializeField] TMP_Text skinText,charmText,skinCount,charmCount,category;
        [SerializeField] TMP_Text battleLabel,replyLabel,nameLabel,caption,status,foldLabel,capacityText,saveText;
        [SerializeField] BagTrim tabGlow,tabRule,modeGlow,battleRule,shade,contact,sky;
        [SerializeField] BagEngraving foldIcon,replyIcon,savedMark;
        [SerializeField] Button save,remove,restore,home,back,previous,next,recall,reply,battle,fold,clasp;
        [SerializeField] Button capacity,closeSizes,closeLeave,stay,discard;
        [SerializeField] Image saveButton,ghost,skinTab,charmTab,tabGem;
        [SerializeField] Sprite normal,subdued;
        [SerializeField] TMP_Text[] sizeLabels=new TMP_Text[4];
        [SerializeField] Image[] pinButtons=new Image[4],pinArt=new Image[4],pinTags=new Image[4],tagFill=new Image[4];
        [SerializeField] BagTrim[] pinRims=new BagTrim[4];
        [SerializeField] Button[] tagButtons=new Button[4];
        [SerializeField] TMP_Text[] pinNumbers=new TMP_Text[4],tagNumbers=new TMP_Text[4];
        [SerializeField] ScrollRect scroll;
        [SerializeField] Scrollbar rail;
        [SerializeField] TalkingBag bag;
        Sprite[] charms;
        Sprite ring;
        BagAdornment rig;
        BagCloset draft;
        FitInfo frame;
        string saved,wearing;
        bool inBattle,jewelry,changed;
        int draggedOver=-1,sizeMode,pin,quip;
        float shadowClock;

        internal void Bind(RunSession owner)
        {
            run=owner;root=owner.ui.root;
            var replay=category.gameObject.AddComponent<Button>();
            replay.targetGraphic=category;
            replay.onClick.AddListener(()=>{if(!jewelry)run.ReplayBagAward(Current);});
            var hint=caption.gameObject.AddComponent<Button>();
            hint.targetGraphic=caption;
            hint.transition=Selectable.Transition.None;
            hint.onClick.AddListener(()=>{
                if (hintId == null) return;
                caption.text=run.BagRequirement(hintId,true);
                caption.raycastTarget=false;
                hint.interactable=false;
            });
            skinCount.text=BagLook.All.Length.ToString();
            charmCount.text=BagLook.Trinkets.Length.ToString();
            LoadCharms(out charms,out ring);
            rig=bag.gameObject.AddComponent<BagAdornment>();
            rig.bag=bag;rig.root=root;rig.trinket=charms;rig.hoop=ring;rig.picked=SelectPin;
            rig.afterPose=FollowPins;
            scroll.onValueChanged.AddListener(_=>Locator());
            back.onClick.AddListener(()=>{root.PlayButton();Leave();});
            closeSizes.onClick.AddListener(Dismiss);
            closeLeave.onClick.AddListener(Dismiss);
            stay.onClick.AddListener(Dismiss);
            discard.onClick.AddListener(()=>{Dismiss();root.CloseModal();});
            capacity.onClick.AddListener(()=>{
                root.PlayButton();
                root.OpenModal(closeSizes.gameObject,sizeLabels[sizeMode].transform.parent.gameObject);
            });
            clasp.onClick.AddListener(Fold);
            save.onClick.AddListener(()=>{root.PlayButton();Save();});
            recall.onClick.AddListener(()=>{jewelry=false;ChangeLook(Array.IndexOf(BagLook.All,BagLook.ById(wearing)));});
            previous.onClick.AddListener(()=>Cycle(-1));
            next.onClick.AddListener(()=>Cycle(1));
            skinTab.GetComponent<Button>().onClick.AddListener(()=>Tab(false));
            charmTab.GetComponent<Button>().onClick.AddListener(()=>Tab(true));
            home.onClick.AddListener(()=>{root.PlayButton();CenterBag(Array.IndexOf(BagLook.All,Current));});
            remove.onClick.AddListener(()=>{root.PlayButton();Attach(pin,-1);});
            restore.onClick.AddListener(Defaults);
            reply.onClick.AddListener(Speak);
            battle.onClick.AddListener(PreviewBattle);
            fold.onClick.AddListener(Fold);
            for(int i=0;i<sizeLabels.Length;i++){
                int mode=i;
                sizeLabels[i].transform.parent.GetComponent<Button>().onClick.AddListener(()=>{Dismiss();View(mode);});
            }
            for(int i=0;i<pinButtons.Length;i++){
                int k=i;
                pinButtons[i].GetComponent<Button>().onClick.AddListener(()=>SelectPin(k));
                tagButtons[i].onClick.AddListener(()=>SelectPin(k));
            }
        }
        void Dismiss()=>root.DismissModal();
        void Leave()
        {
            if(ghost.gameObject.activeSelf){CancelDrag();return;}
            if(!changed){root.DismissModal();return;}
            root.OpenModal(closeLeave.gameObject,stay.gameObject);
        }
        void Cancel()
        {
            if(ghost.gameObject.activeSelf){CancelDrag();return;}
            if(jewelry){Tab(false);return;}
            Leave();
        }
        void Cycle(int step)
        {
            int n=BagLook.All.Length;
            int i=Array.IndexOf(BagLook.All,Current);
            do { i=(i+step+n)%n; } while(!run.CanUseBag(BagLook.All[i].id) && BagLook.All[i]!=Current);
            ChangeLook(i);
        }

        BagLook Current=>BagLook.ById(draft.selected);

        static Color C(string s){ColorUtility.TryParseHtmlString("#"+s,out var c);return c;}
        static void Place(RectTransform r,float x,float y,float w,float h)
        {
            r.anchorMin=r.anchorMax=new Vector2(0,1);
            r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=new Vector2(x,-y);
            r.sizeDelta=new Vector2(w,h);
        }
        static RectTransform Area(Transform p,string label,float x,float y,float w,float h)
        {
            var obj=new GameObject(label,typeof(RectTransform));
            var r=(RectTransform)obj.transform;r.SetParent(p,false);Place(r,x,y,w,h);return r;
        }
        static Image Ink(Transform p,float x,float y,float w,float h,string color)
        {
            var i=ImageAt(p,"Ink",w,h);Place(i.rectTransform,x,y,w,h);i.color=C(color);return i;
        }
        static BagTrim Trim(Transform p,BagTrim.Style style,float x,float y,float w,float h,string color)
        {
            var host=Area(p,style.ToString(),x,y,w,h).gameObject;
            host.AddComponent<CanvasRenderer>();
            var g=host.AddComponent<BagTrim>();
            g.raycastTarget=false;g.color=C(color);g.style=style;return g;
        }
        TMP_Text Label(Transform p,string s,float x,float y,float w,float h,float size,string color="F4DEBB",bool heading=false,TextAlignmentOptions align=TextAlignmentOptions.Center)
        {
            var fonts=root?root.style.typography:null;
#if UNITY_EDITOR
            if(!fonts)fonts=UnityEditor.AssetDatabase.LoadAssetAtPath<UITypography>("Assets/03.Data/UI/UITypography.asset");
#endif
            return Caption(Area(p,"Text",x,y,w,h),s,heading?fonts.title:fonts.body,size,color,align);
        }

        static TMP_Text Caption(RectTransform r,string s,TMP_FontAsset font,float size,string color,TextAlignmentOptions align)
        {
            var text=r.gameObject.AddComponent<TextMeshProUGUI>();
            text.font=font;
            text.fontSize=size;text.color=C(color);text.text=s;text.alignment=align;
            text.raycastTarget=false;text.textWrappingMode=TextWrappingModes.NoWrap;
            text.enableAutoSizing=false;text.fontSizeMin=size*.8f;text.fontSizeMax=size;
            return text;
        }

        static Button Click(Image hit,Action fn=null)
        {
            hit.raycastTarget=true;
            var button=hit.gameObject.AddComponent<Button>();
            button.targetGraphic=hit;
            var palette=button.colors;
            palette.normalColor=Color.white;
            palette.highlightedColor=palette.selectedColor=new Color(1,1,.93f);
            palette.pressedColor=new Color(.75f,.65f,.5f);
            palette.disabledColor=new Color(.72f,.68f,.63f,.92f);
            palette.fadeDuration=.075f;
            button.colors=palette;
            if(fn!=null)button.onClick.AddListener(()=>fn());
            return button;
        }
        static void Hover(Button button,BagTrim glint)
        {
            var palette=button.colors;
            palette.normalColor=palette.disabledColor=new Color(1,1,1,0);
            palette.selectedColor=new Color(1,.79f,.48f,.085f);
            palette.highlightedColor=new Color(1,.90f,.76f,.22f);
            palette.pressedColor=new Color(.96f,.73f,.33f,.32f);
            // Assign the new target with transitions off. Otherwise the button's
            // previous palette starts a white tween as soon as the target changes.
            button.transition=Selectable.Transition.None;
            button.colors=palette;
            button.targetGraphic=glint;
            glint.canvasRenderer.SetColor(palette.normalColor);
            button.transition=Selectable.Transition.ColorTint;
        }
        static BagEngraving Engrave(Transform parent,Mark icon,float x,float y,float size,string color="EFC887")
        {
            var p=Area(parent,icon.ToString(),x,y,size,size);
            p.gameObject.AddComponent<CanvasRenderer>();
            var g=p.gameObject.AddComponent<BagEngraving>();
            g.raycastTarget=false;g.Icon=icon;g.color=C(color);return g;
        }
        static void Gem(Transform parent,float x,float y,float size,string color)
        {
            Ink(parent,x,y,size,size,color).rectTransform.localEulerAngles=Vector3.forward*45;
        }
        void Line(Transform parent,float x,float y,float w,float alpha=1)
        {
            Trim(parent,BagTrim.Style.Rule,x,y+1.5f,w,1.6f,"070305CB");
            var t=Trim(parent,BagTrim.Style.Rule,x,y,w,1.5f,"E6AF6B");
            var c=t.color;c.a=alpha;t.color=c;
        }
        void Fit()
        {
            if(!page)return;
            var size=((RectTransform)transform).rect.size;
            page.localScale=Vector3.one*Mathf.Min(size.x/1920,size.y/1080);
        }
        void OnRectTransformDimensionsChange()=>Fit();

        static RawImage Texture(Transform p,Texture2D sheet,float x,float y,float w,float h)
        {
            var t=Area(p,"Illustration",x,y,w,h).gameObject.AddComponent<RawImage>();
            t.texture=sheet;t.raycastTarget=false;return t;
        }

        void View(int mode)
        {
            Populate(mode);
            if(bag.Folded)Fold();
            else rig.Sound(BagAcoustics.Cue.Open);
            inBattle=false;
            FoldCaption();SelectionInfo();
        }
        void Populate(int mode)
        {
            sizeMode=mode;
            var preview=run.DressingInventory(mode);
            var library=run.ui.inventory.library;
            var items=preview.Items.Select(item=>library.Present(item,root.reduceMotion)).ToArray();
            bag.grid.Present(preview.OpenCells,preview.ExpansionCandidates(),items,preview.UsedCount);
            bag.mana.Display(mode==3?8:3,mode==3?10:5);
            bag.SetAction(mode==1?$"0 / {preview.SelectionTarget}칸 선택":"턴 종료",mode==1?"":"Space");
        }
        internal void Show()
        {
            draft=run.StartingOutfit();saved=JsonUtility.ToJson(draft);
            pin=quip=0;jewelry=inBattle=false;wearing=draft.selected;cards.anchoredPosition=Vector2.zero;
            frame=FitInfo.For(Current.id);
            root.OpenModal(gameObject,back.gameObject,Cancel);
            Fit();
            bag.Configure(true,new Rect(0,0,290,65),"","턴 종료","Space",true,true);
            bag.grid.FitAllCells=true;
            Populate(0);
            if(!bag.grid.TryGetComponent<CanvasGroup>(out var block))block=bag.grid.gameObject.AddComponent<CanvasGroup>();
            block.blocksRaycasts=false;
            bag.action.button.interactable=true;bag.action.Refresh();
            if(!bound){
                bag.ask.onClick.AddListener(Speak);
                bag.action.button.onClick.AddListener(Speak);
                // The fitting copy owns its fold sound. The gameplay prefab keeps its default listener.
                // The invisible flap hit area sits behind the moving eyelets on the fitting copy.
                bag.fold.transform.SetAsFirstSibling();
                bag.fold.onClick=new Button.ButtonClickedEvent();
                bag.fold.onClick.AddListener(Fold);
                bag.FoldOffset+=RestOnTable;
                bound=true;
            }
            // The standard bag restores its story leather on enable. Refit even when
            // the player reopens the room on exactly the same selection.
            rig.look=null;
            Draw();
            int index=Array.IndexOf(BagLook.All,Current);
            CenterBag(index);
            Locator();
        }
        bool bound;
        void OnDisable()
        {
            dragPointer=null;
            if(ghost)ghost.gameObject.SetActive(false);
            draggedOver=-1;
        }
        void Update()
        {
            if(!bag||draft==null||run.ShowingBagAward)return;
            ScrollShelf(Time.unscaledDeltaTime);
            if(pinFlash>0){
                pinFlash=Still?0:Mathf.Max(0,pinFlash-Time.unscaledDeltaTime);
                float light=Mathf.Sin(Mathf.PI*pinFlash/.48f);
                for(int i=0;i<pinRims.Length;i++){
                    float pulse=i==pin && jewelry ? light : 0;
                    pinRims[i].rectTransform.localScale=Vector3.one*(1+.06f*pulse);
                    tagNumbers[i].rectTransform.localScale=Vector3.one*(1+.23f*pulse);
                }
            }
            if(sky.enabled==root.reduceMotion)sky.enabled=!root.reduceMotion;
            if(sky.enabled&&(shadowClock+=Time.unscaledDeltaTime)>=1f/30){
                sky.seconds+=shadowClock;shadowClock=0;
                sky.SetVerticesDirty();
            }
            if(closeLeave.gameObject.activeSelf||closeSizes.gameObject.activeSelf||ghost.gameObject.activeSelf)return;
            if(Keyboard.current?.bKey.wasPressedThisFrame==true)Fold();
        }
        void RestOnTable(float travel)
        {
            if(!stage||frame.width==0)return;
            float t=Mathf.Clamp01(travel/TalkingBag.FoldTravel);
            // Follow the hem at every point on the bag's own easing curve, including a reversal.
            float height=Mathf.Lerp(frame.opened,frame.folded,t);
            float zoom=Mathf.Min(714/frame.width,Mathf.Lerp(632,579,t)/height);
            stage.localScale=Vector3.one*zoom;
            stage.anchoredPosition=new Vector2(SeatX,-SeatY+(frame.hem-travel)*zoom);
            float width=Mathf.Min(867,frame.width*zoom*1.28f);
            shade.rectTransform.sizeDelta=new Vector2(width,122);
            contact.rectTransform.sizeDelta=new Vector2(width*.78f,58);
        }
        void Fold(){
            if(!bag.Folded)inBattle=false;
            bag.SetFolded(!bag.Folded,true,false);
            rig.Sound(bag.Folded?BagAcoustics.Cue.Close:BagAcoustics.Cue.Open);
            FoldCaption();SelectionInfo();
        }
        void PreviewBattle(){
            inBattle=!inBattle;
            if(bag.Folded){
                bag.SetFolded(false,true,false);
                FoldCaption();
            }else if(!root.reduceMotion)bag.React(inBattle?BagReaction.Guard:BagReaction.Open,false);
            rig.Sound(inBattle?BagAcoustics.Cue.Enter:BagAcoustics.Cue.Leave);
            rig.Tug(inBattle?1.20f:-.78f);
            if(Current.id!="survivor"){
                Vector2 guard=GuardPoint(Current.id);
                bag.face.Look(inBattle?guard:Vector2.zero,.69f);
            }
            SelectionInfo();
        }
        internal static Vector2 GuardPoint(string id)=>id switch {
                    "theatre"=>new Vector2(-.56f,-.51f),
                    "bern"=>new Vector2(.65f,-.46f),
                    "hour"=>new Vector2(.53f,-.61f),
                    "left" or "hero" or "wood" or "hunger"=>new Vector2(-.84f,-.13f),
                    "dragon" or "fury" or "scale" or "void"=>new Vector2(.34f,.64f),
                    "stars" or "spell" or "moon" or "lucia" or "bell" or "shade"=>new Vector2(.52f,-.64f),
                    _=>new Vector2(.77f,-.12f)
                };
        void FoldCaption()
        {
            bool closed=bag.Folded;
            foldLabel.text=closed?"펼치기":"접기";
            foldIcon.Icon=closed?Mark.Unfold:Mark.Fold;
            foldIcon.rectTransform.anchoredPosition=new Vector2(closed?38:49,-37);
            foldLabel.rectTransform.anchoredPosition=new Vector2(closed?110:121,-36);
            bag.action.gameObject.SetActive(!closed);
            clasp.gameObject.SetActive(closed);
            capacityText.text=closed||sizeMode==0?"수납칸":sizeLabels[sizeMode].text;
            for(int i=0;i<sizeLabels.Length;i++)
                sizeLabels[i].color=C(i==sizeMode&&!closed?"FFF1CA":"D7BA99");
            modeGlow.enabled=!closed;
            modeGem.gameObject.SetActive(!closed);
            modeGlow.rectTransform.anchoredPosition=new Vector2(103,-39-56*sizeMode);
            modeGem.anchoredPosition=new Vector2(178,-39-56*sizeMode);
        }
        void Save()
        {
            if (!changed) return;
            if (run.OutfitRequirement(draft) != null) { Status(); return; }
            string text=JsonUtility.ToJson(draft);
            try{run.SaveLook(text);}
            catch(PlayerPrefsException){
                status.text="저장하지 못했어요";
                saveText.text="다시 저장";
                return;
            }
            saved=text;wearing=draft.selected;
            Status();DrawShelf();
            rig.Tug(.55f);
        }
        void Status()
        {
            changed=saved!=JsonUtility.ToJson(draft);
            status.text=BagLook.ById(wearing).title;
            var requirement=run.OutfitRequirement(draft);
            saveText.text=requirement??(changed?"무한 모드에 저장":"저장됨");
            savedMark.gameObject.SetActive(!changed);
            saveText.rectTransform.anchoredPosition=new Vector2(changed?160.5f:177,-36);
            saveButton.sprite=changed && requirement==null?normal:subdued;
            save.interactable=changed && requirement==null;
            saveText.color=C(changed?"FFF0CC":"DBC3AA");
        }
        void Speak()
        {
            // A tap on the mouth while dressing should not replace the current slot label.
            if(jewelry)Tab(false);
            SelectionInfo();
            var words=Current.quips;
            int next=(quip+1)%words.Length;
            if (!Reply(rig,next)) return;
            quip=next;
            caption.text=words[quip];
        }

        // Both views use the same voice, response and focus point for a given line.
        internal static bool Reply(BagAdornment model,int next)
        {
            if(!model.Sound((BagAcoustics.Cue)((int)BagAcoustics.Cue.Reply+next)))return false;
            var look=model.look;
            model.Tug(look.id=="survivor"?.32f:.88f);
            if(look.id=="survivor")return true;
            (float x,float y,float hold)=look.id switch {
                "theatre"=>(.64f,-.51f,.73f),
                "bern"=>(.72f,-.42f,.76f),
                "hour"=>(-.22f,-.55f,.71f),
                "base"=>(-.81f,.44f,.53f), "bread"=>(-.58f,.71f,.6f),
                "release"=>(.8f,.16f,.83f), "hunger"=>(-.67f,-.12f,.72f),
                "void"=>(.66f,-.57f,.61f), "bin"=>(-.48f,-.82f,.41f),
                "fury" or "dragon"=>(-.46f,.52f,.66f), "wood"=>(.59f,-.83f,.78f),
                "spell" or "stars"=>(.82f,-.59f,.72f), "shroom"=>(-.87f,.18f,.5f),
                "oven"=>(-.63f,-.72f,.48f), "loom"=>(-.82f,.60f,.46f),
                "shade" or "bell"=>(.07f,-.89f,.77f), "hero" or "left"=>(-.94f,-.01f,.66f),
                "oak"=>(-.56f,-.68f,.64f), "lucia" or "moon"=>(-.78f,-.45f,.77f),
                "scale"=>(.68f,.48f,.56f), "sun"=>(.79f,.33f,.47f),
                "letter"=>(-.79f,-.28f,.57f), "clock" or "watch"=>(.19f,-.86f,.58f),
                "eclipse"=>(-.31f,-.83f,.72f), _=>(.35f,.7f,.46f)
            };
            if(next==2&&!look.Articulated){x*=-.62f;y*=-.71f;}
            model.bag.face.Look(new Vector2(x,y),hold);
            return true;
        }

        // The award borrows only the folded fitting model. Nothing in the saved outfit is touched.
        internal TalkingBag CreateAwardBag(Transform parent) => Instantiate(bag,parent,false);

        internal static (float zoom,float hem) AwardFit(BagLook look)
        {
            var f=FitInfo.For(look.id);
            if(look.id=="bern")return (.688f*(look.button-look.strip)/401.4f,f.hem);
            return (Mathf.Min((look.Grade==0?673:look.Grade==1?692:725)/f.width,565/f.folded),f.hem);
        }

        void Tab(bool accessories)
        {
            root.PlayButton();
            jewelry=accessories;Draw();
            Reveal(Array.IndexOf(BagLook.All,Current));
        }
        float pinFlash;
        void SelectPin(int index)
        {
            if(index<0||index>=draft.Slots.Length)return;
            if(index!=pin && !Still)pinFlash=.48f;
            pin=index;Tab(true);
        }
        void Pick(int i)
        {
            if(jewelry){Attach(pin,i);return;}
            ChangeLook(i);
        }
        void Attach(int index,int i)
        {
            if(index<0||index>=draft.Slots.Length)return;
            if(!run.CanUseCharm(i)){
                Locked(run.SecretCharm(i)?"숨겨진 장식":BagLook.Trinkets[i],run.CharmHint(i),null);
                return;
            }
            pin=index;
            draft.Attach(pin,i);
            Draw();
            rig.Tug();
        }
        void Defaults()
        {
            if(!Current.initial.All(run.CanUseCharm))return;
            Array.Copy(Current.initial,draft.Slots,draft.Slots.Length);
            root.PlayButton();Draw();Reveal(Array.IndexOf(BagLook.All,Current));rig.Tug();
        }
        void ChangeLook(int i)
        {
            var look=BagLook.All[i];
            if(!run.CanUseBag(look.id)){
                Locked(run.SecretBag(look.id)?"숨겨진 가방":look.title,run.BagRequirement(look.id),look.id);
                return;
            }
            draft.selected=look.id;
            quip=pin=0;inBattle=jewelry=false;
            Draw();Reveal(i);
            if(!rig.Sound(bag.Folded?BagAcoustics.Cue.Close:BagAcoustics.Cue.Open,true))
                root.PlayButton();
        }

        void UpdatePins()
        {
            var slots=draft.Slots;
            hooks.gameObject.SetActive(jewelry);
            for(int k=0;k<pinButtons.Length;k++){
                bool live=jewelry&&k<slots.Length;
                pinButtons[k].gameObject.SetActive(live);
                tagButtons[k].gameObject.SetActive(live);
                if(!live)continue;
                bool lit=k==(draggedOver>=0?draggedOver:pin);
                int ornament=slots[k];
                var rim=pinRims[k];
                if(rim.lit!=lit){rim.lit=lit;rim.SetVerticesDirty();}
                var image=pinArt[k];
                image.sprite=ornament<0?ring:charms[ornament];
                image.rectTransform.sizeDelta=ornament<0?Vector2.one*29:new Vector2(52,67);
                pinTags[k].color=C(lit?"EDBF78":"2C190E");
                pinNumbers[k].color=C(lit?"2B180C":"F1C782");
                tagFill[k].color=C(lit?"934817":"21140AEC");
                tagNumbers[k].color=C(lit?"FFFFFF":"FFEDD1");
            }
            rig.selected=jewelry?(draggedOver>=0?draggedOver:pin):-1;
            FollowPins();
        }
        void FollowPins()
        {
            if(!jewelry||rig.look==null)return;
            // Use the rendered socket, including the tuck under the bronze lip and the idle pose.
            var look=rig.look;
            float tight=1-Mathf.SmoothStep(0,1,bag.body.rect.height/73);
            float scale=stage.localScale.x;
            for(int i=0;i<look.pins.Length;i++){
                var socket=rig.Socket(i);
                if(!socket)continue;
                var rootPoint=page.InverseTransformPoint(socket.position);
                float relation=(look.id=="watch"||look.id=="letter"&&i!=1)?tight:0;
                float side=i%2==0?-1:1;
                float offset=Mathf.Lerp(45,37,relation);
                if(look.id=="watch"&&i>=2)offset=Mathf.Lerp(offset,-38,relation);
                float k=Mathf.Clamp(scale,.95f,1.36f);
                float gap=Mathf.Max(offset*scale,35*k);
                if(offset<0)gap=offset*scale;
                float extra=i>=2?11:-11;
                var t=(RectTransform)tagButtons[i].transform;
                t.localScale=Vector3.one*(k*(1-.12f*relation));
                t.localPosition=new Vector3(rootPoint.x+side*gap,rootPoint.y-extra*relation*k,0);
            }
        }
        static bool IsEnding(BagLook look)=>look.id is "bread" or "release" or "hunger" or "survivor";
        string hintId;
        void Locked(string title,string words,string id)
        {
            root.PlayButton();
            hintId=id;
            category.text=id==null?"잠긴 장식":IsEnding(BagLook.ById(id))?"스토리":"무한 모드";
            category.raycastTarget=category.GetComponent<Button>().interactable=false;
            nameLabel.text=title;
            PositionFlourishes();
            caption.text=words;
            caption.raycastTarget=caption.GetComponent<Button>().interactable=run.OptionalHint(id);
            caption.enableAutoSizing=true;
            caption.fontSizeMin=14;
            caption.fontSizeMax=words.Length>32?18:bag.Folded?24:21;
            caption.fontSize=caption.fontSizeMax;
        }

        void PositionFlourishes()
        {
            float half=Mathf.Min(265,nameLabel.GetPreferredValues(nameLabel.text).x/2);
            float y=nameLabel.rectTransform.anchoredPosition.y-2;
            for(int i=0;i<2;i++)flourish[i].anchoredPosition=new Vector2(SeatX+(i==0?-1:1)*(half+74),y);
        }

        void SelectionInfo()
        {
            hintId=null;
            caption.raycastTarget=caption.GetComponent<Button>().interactable=false;
            caption.enableAutoSizing=false;
            var look=Current;
            int item=draft.Slots[pin];
            bool quiet=look.id is "release" or "survivor";
            replyLabel.text=quiet?"살펴보기":"말 걸기";
            replyIcon.Icon=quiet?Mark.Eye:Mark.Say;
            replyLabel.rectTransform.anchoredPosition=new Vector2(quiet?109:121,-36);
            replyIcon.rectTransform.anchoredPosition=new Vector2(quiet?30:42,-37);
            battleLabel.text=inBattle?"돌아오기":"전투 반응";
            battleLabel.color=C(inBattle?"FFD074":"F4DEBF");
            battleRule.enabled=inBattle;
            bool replay=run.CanReplay(look.id);
            if(jewelry){
                var sourceId=run.CharmSource(item);
                var owner=item<0?null:Array.Find(BagLook.All,b=>b.id==sourceId);
                category.text=owner==null?"장식":Array.IndexOf(look.initial,item)>=0
                    ?"기본 장식":owner.title+" · 기본 장식";
                nameLabel.text=item<0?"빈 고리":BagLook.Trinkets[item];
                caption.text=look.title+"   ·   "+(pin+1)+"번 고리";
            }else{
                category.text=!replay ? "이전 차림" :
                    look.GradeName+(IsEnding(look)?"  ·  "+look.group+" 엔딩":"")+"     획득 연출 보기  ›";
                nameLabel.text=look.title;
                caption.text=look.quips[quip%look.quips.Length];
            }
            category.raycastTarget=!jewelry && replay;
            category.GetComponent<Button>().interactable=category.raycastTarget;
            if(category.raycastTarget){
                // 제목 폭은 유지하고 연출 안내와 양쪽 여백만 클릭할 수 있게 한다.
                var rect=category.rectTransform;
                var exit=(RectTransform)back.transform;
                float limit=exit.anchoredPosition.x+exit.rect.xMin-rect.anchoredPosition.x-12;
                float half=Mathf.Min(limit,category.GetPreferredValues(category.text).x*.5f+12);
                float inset=Mathf.Max(0,rect.rect.width*.5f-half);
                category.raycastPadding=new Vector4(inset,0,inset,0);
            }
            bool closed=bag.Folded,source=closed&&category.text.Length>0;
            category.gameObject.SetActive(source);
            float cy=closed?(source?126:95):65;
            nameLabel.fontSize=closed?52:40;
            nameLabel.rectTransform.anchoredPosition=new Vector2(SeatX,-cy);
            PositionFlourishes();
            caption.fontSize=closed?24:21;
            caption.rectTransform.anchoredPosition=new Vector2(SeatX,closed?-cy-61:-108);
            UpdatePins();
        }
        void Draw()
        {
            if(dragPointer.HasValue)CancelDrag();
            draggedOver=-1;
            skinText.color=C(jewelry?"B7B1A6":"FFF0CA");skinCount.color=C(jewelry?"B7B1A6":"FFD78A");
            charmText.color=C(!jewelry?"B7B1A6":"FFF0CA");charmCount.color=C(!jewelry?"B7B1A6":"FFD78A");
            float center=jewelry?334.5f:169.5f;
            tabGlow.rectTransform.anchoredPosition=new Vector2(center,-236);
            tabRule.rectTransform.anchoredPosition=tabGem.rectTransform.anchoredPosition=new Vector2(center,-249);
            restore.gameObject.SetActive(jewelry);
            remove.interactable=draft.Slots[pin]>=0;
            restore.interactable=!draft.Slots.SequenceEqual(Current.initial);
            foreach(var action in new[]{remove,restore}){
                action.GetComponentInChildren<TMP_Text>(true).color=C(action.interactable?"EED2A8":"9C886B");
                action.GetComponentInChildren<BagEngraving>(true).color=C(action.interactable?"EFC887":"967F62");
            }
            frame=FitInfo.For(Current.id);
            rig.Mount(Current,draft.Slots);
            RestOnTable(TalkingBag.FoldTravel-bag.body.rect.height);
            FoldCaption();SelectionInfo();Status();DrawShelf();
        }
        int NearPin(PointerEventData e)
        {
            var camera=e.pressEventCamera;
            int nearest=-1;
            float best=61*stage.lossyScale.x;
            for(int i=0;i<Current.pins.Length;i++){
                if(RectTransformUtility.RectangleContainsScreenPoint(pinButtons[i].rectTransform,e.position,camera)
                    ||RectTransformUtility.RectangleContainsScreenPoint((RectTransform)tagButtons[i].transform,e.position,camera))return i;
                float d=Vector2.Distance(RectTransformUtility.WorldToScreenPoint(camera,rig.Socket(i).position),e.position);
                if(d<best){best=d;nearest=i;}
            }
            return nearest;
        }
        int? dragPointer;
        void CancelDrag()
        {
            dragPointer=null;
            ghost.gameObject.SetActive(false);draggedOver=-1;
            UpdatePins();
        }
        internal void BeginDrag(int id,PointerEventData e)
        {
            if(dragPointer.HasValue||!jewelry||id<0||id>=charms.Length||!run.CanUseCharm(id))return;
            dragPointer=e.pointerId;
            Drag(id,e);
        }
        internal void Drag(int id,PointerEventData e)
        {
            // The input module keeps sending pointer moves after Escape until the button is released.
            if(dragPointer!=e.pointerId||!jewelry)return;
            ghost.sprite=charms[id];ghost.gameObject.SetActive(true);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(page,e.position,e.pressEventCamera,out var point);
            ghost.rectTransform.localPosition=point;
            int near=NearPin(e);
            if(draggedOver!=near){draggedOver=near;UpdatePins();}
        }
        internal void Drop(int id,PointerEventData e)
        {
            if(dragPointer!=e.pointerId)return;
            dragPointer=null;
            bool drop=jewelry&&ghost.gameObject.activeSelf;
            ghost.gameObject.SetActive(false);
            draggedOver=-1;
            if(!drop)return;
            int near=NearPin(e);
            if(near>=0)Attach(near,id);
            else UpdatePins();
        }
        void OnDestroy(){if(bag)bag.FoldOffset-=RestOnTable;if(rig)rig.afterPose=null;if(charms!=null)foreach(var s in charms)if(s)Destroy(s);if(ring)Destroy(ring);}
    }

    internal sealed class CharmDrag : MonoBehaviour,IBeginDragHandler,IDragHandler,IEndDragHandler
    {
        internal BagRoom room;
        internal int charm;
        public void OnBeginDrag(PointerEventData e){e.eligibleForClick=false;room.BeginDrag(charm,e);}
        public void OnDrag(PointerEventData e)=>room.Drag(charm,e);
        public void OnEndDrag(PointerEventData e)=>room.Drop(charm,e);
    }
}
