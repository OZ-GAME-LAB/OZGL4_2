using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using System;
using System.Linq;
using System.Collections.Generic;
using TMPro;
using Object=UnityEngine.Object;
using static UnityEngine.Mathf;

namespace GameLab.UI {
    // The caller grants rewards. This view only consumes a snapshot, including on skip.
    public sealed class CodexCeremony : IDisposable {
        public sealed class Assets {
            public Texture2D room, cover, liner, clasp, compass;
            public Shader curtain, codex, sky, dial, gleam, patina;
            public ItemTooltip tooltip;
            public InventoryLibrary inventory;
            public Action<ItemTooltip,BagEntry,RectTransform> inspect;
            public AudioClip draw, release, facet, settle, pages, wake, armor, jewel;
        }
        readonly UiRoot root;
        readonly Assets assets;
        readonly Queue<ItemAppearance[]> pending=new();
        readonly List<Material> owned=new();
        readonly Action<GameObject,GameObject,Action> present;
        readonly List<Setting> settings=new();
        sealed class Setting {
            public RectTransform pivot;
            public CanvasGroup copy;
            public TMP_Text label;
            public RawImage ring,icon;
            public InventoryMeshView render;
            public Image fallback;
            public ItemAppearance item,lit;
            public Vector2 gaze;
            public float radius, size, x, offset, tilt, focus;
            public bool struck;
        }
        internal const int PageSize=4;
        const float Strike=1.95f;
        GameObject panel;
        RectTransform stage;
        CanvasGroup cover, heading, pageNumber;
        RawImage cloth, stamp, large;
        CodexVolume volume;
        ItemTooltip tip;
        Setting hovered;
        public int HoverId=>hovered?.item.item.Data.id??0;
        public ItemTooltip Description=>tip;
        ItemAppearance[] items;
        float time,leaving,lockout;
        int page, soundStep;
        bool closing, more, reduced;
        int Pages=>(items.Length+PageSize-1)/PageSize;
        float Last=>Strike+settings[^1].offset;
        const float OpeningRate=1.52f;
        public bool Ready=>panel&&!closing&&(reduced?time>=.16f:time>=Last+.67f);
        public bool Active=>panel || pending.Count>0;
        public int Page=>page;
        public bool Fits=>settings.All(s=>!s.label.isTextOverflowing&&!s.label.isTextTruncated&&s.label.textInfo.lineCount==1);
        public bool Models=>settings.All(s=>s.render?s.render.Visible:s.fallback&&s.fallback.sprite);
        public CodexCeremony(UiRoot ui,Assets resources,Action<GameObject,GameObject,Action> modal=null) {
            root=ui;assets=resources;
            present=modal??((view,button,back)=>root.OpenModal(view,button));
        }
        public void Enqueue(IEnumerable<ItemAppearance> rewards) {
            var seen=new HashSet<int>();
            var row=rewards?.Where(a=>a?.item&&seen.Add(a.item.Data.id)).ToArray();
            if(row!=null&&row.Length>0)pending.Enqueue(row);
        }
        static Color C(string hex,float a=1){
            ColorUtility.TryParseHtmlString("#"+hex,out Color value); value.a=a;return value;
        }
        static RectTransform Box(Transform parent,string name,float x,float y,float w,float h) {
            var rt=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            rt.SetParent(parent,false);
            rt.sizeDelta=new Vector2(w,h);rt.anchoredPosition=new Vector2(x,y);
            return rt;
        }
        static CanvasGroup Group(Transform parent,string name,float y=0) =>
            Box(parent,name,0,y,1920,1080).gameObject.AddComponent<CanvasGroup>();
        static Image Plate(Transform parent,float x,float y,float w,float h,Color color,float angle=0){
            var r=Box(parent,"Gold",x,y,w,h);
            r.localRotation=Quaternion.Euler(0,0,angle);
            var p=r.gameObject.AddComponent<Image>();p.raycastTarget=false;p.color=color;
            return p;
        }
        static void Rules(Transform parent,float y,float gap,float length,float intensity=1) {
            foreach(int dir in new[]{-1,1}){
                for(int j=0;j<24;j++)
                    Plate(parent,dir*(gap+length*(j+.5f)/24),y,length/24+.1f,1.5f,C("f9ce80",(.79f-j*.032f)*intensity));
                Plate(parent,dir*(gap-7),y,6,6,C("ffe3a4",intensity),45);
                Plate(parent,dir*(gap+9),y,3,3,C("f6ba57",intensity),45);
                Plate(parent,dir*(gap+length*.73f),y,3.5f,3.5f,C("e8ba78",.81f*intensity),45);
            }
        }
        TMP_Text Text(Transform parent,string value,float y,float height,float width,float size,bool title,Color col,float spacing=0){
            TMP_Text Copy(float dy,Color ink) {
                var t=Box(parent,value,0,y+dy,width,height).gameObject.AddComponent<TextMeshProUGUI>();
                t.raycastTarget=false;
                var fonts=root.style.typography;
                t.font=title?fonts.title:fonts.body;
                t.text=value;t.alignment=TextAlignmentOptions.Center;
                t.fontSize=size;t.enableAutoSizing=true;t.fontSizeMax=size;t.fontSizeMin=size*.67f;
                t.characterSpacing=spacing;
                t.textWrappingMode=TextWrappingModes.NoWrap;t.overflowMode=TextOverflowModes.Truncate;
                t.color=ink;
                return t;
            }
            Copy(-2.8f,C("0c0307",.92f));
            var text=Copy(0,col);
            if(title) {
                text.enableVertexGradient=true;
                text.colorGradient=new VertexGradient(Color.white,Color.white,C("ffd49c"),C("ffd49c"));
            }
            return text;
        }
        RawImage Effect(Transform parent,string name,Texture texture, Shader shader,float w,float h,float y=0) {
            var image=Box(parent,name,0,y,w,h).gameObject.AddComponent<RawImage>();
            image.raycastTarget=false;image.texture=texture;
            if(shader){
                var m=new Material(shader){hideFlags=HideFlags.DontSave};
                image.material=m;owned.Add(m);
            }
            return image;
        }
        static string Type(ItemRecord d){
            string type=d.category switch {ItemCategory.Weapon=>"무기",ItemCategory.Gem=>"보석",ItemCategory.Armor=>"방어",ItemCategory.Support=>"보조",ItemCategory.Consumable=>"소모품",_=>"이벤트"};
            bool tier=d.WeaponTier>0||d.category is ItemCategory.Gem or ItemCategory.Armor or ItemCategory.Support;
            return tier?type+"  ·  "+((int)d.tier+1)+"티어":type;
        }
        void Open() {
            reduced=root.reduceMotion;
            time=more?Strike-.17f:0;
            lockout=.25f;
            leaving=0;closing=false;soundStep=more?5:0;
            var size=root.popupLayer.rect.size;
            var rect=Box(root.popupLayer,"Item unlock",0,0,size.x,size.y);
            panel=rect.gameObject;
            cover=panel.AddComponent<CanvasGroup>();
            var shield=panel.AddComponent<Image>();shield.color=Color.clear;
            stage=Box(rect,"Silk",0,0,1920,1080);
            stage.localScale=Vector3.one*Min(size.x/1920,size.y/1080);
            float fill=Max(size.x/1920,size.y/1080)/stage.localScale.x;
            cloth=Effect(stage,"Night",assets.room,assets.curtain,1920*fill,1080*fill);
            var book=Effect(stage,"Volume",null,null,1920,1080);
            volume=new CodexVolume(book,assets.codex,assets.cover,assets.liner,assets.clasp);
            large=Effect(stage,"Interstellar light",null,assets.sky,1920,1080);
            var row=items.Skip(page*PageSize).Take(PageSize).ToArray();
            int count=row.Length;
            bool solo=count==1;
            float spacing=count switch {2=>604,3=>488,_=>382};
            float rad=count switch {1=>250,2=>202,3=>177,_=>158};
            for(int n=0;n<count;n++){
                var art=row[n];
                var record=art.item.Data;
                var s=new Setting{item=art,x=(n-(count-1)*.5f)*spacing,radius=rad,offset=solo?0:.105f+n*.217f};
                settings.Add(s);
                s.pivot=Box(stage,record.displayName,s.x,37,spacing,600);
                s.ring=Effect(s.pivot,"Relic light",null,assets.dial,5.6f*rad,5.6f*rad);
                s.size=rad*(record.category switch {ItemCategory.Gem=>1.36f,ItemCategory.Armor=>1.45f,_=>1.65f});
                if(art.model){
                    var bounds=art.model.bounds.size;
                    if(bounds.x>bounds.y*3.2f){s.tilt=34;s.size=1.82f*rad;}
                    if(bounds.y>bounds.x*3.2f){s.tilt=-30;s.size=1.82f*rad;}
                }
                if(art.model&&art.modelMaterial){
                    s.lit=art;
                    // Never change the actual inventory material. This light belongs to the book.
                    if(!solo&&assets.patina&&art.modelMaterial.HasProperty("_SurfaceTex")){
                        var surface=new Material(assets.patina){hideFlags=HideFlags.DontSave};
                        owned.Add(surface);
                        foreach(string prop in new[]{"_MainTex","_NormalTex","_SurfaceTex"})
                            if(art.modelMaterial.HasProperty(prop)&&art.modelMaterial.GetTexture(prop))
                                surface.SetTexture(prop,art.modelMaterial.GetTexture(prop));
                        s.lit=new ItemAppearance{ item=art.item,model=art.model,modelMaterial=surface };
                    }
                    s.icon=Effect(s.pivot,"Relic",null,assets.gleam,s.size,s.size);
                    s.render=s.icon.gameObject.AddComponent<InventoryMeshView>();
                }else{
                    s.fallback=Plate(s.pivot,0,0,s.size,s.size,Color.white);
                    s.fallback.sprite=art.sprite;s.fallback.preserveAspect=true;
                }
                s.copy=Group(s.pivot,"Caption");
                float cy=solo?-282:-rad-143;
                int fs=solo?65:count==4?42:47;
                int ss=solo?27:22;
                string category=Type(record);
                Text(s.copy.transform,category,cy,43,300,ss,false,C("f7ca84"),7);
                if(solo)Rules(s.copy.transform,cy,category.Length>4?105:57,118,.9f);
                float line=solo?870:spacing-16;
                if((n==0||n==count-1)&&count>=3)line=count==4?274:338;
                s.label=Text(s.copy.transform,record.displayName,cy+(solo?-70:54),88,line,fs,true,C("fffae6"),2);
            }
            heading=Group(stage,"Header",360);
            Text(heading.transform,"아이템 해금",0,88,560,56,true,C("ffefc4"),10);
            Rules(heading.transform,0,219,344);
            stamp=Effect(stage,"Compass",assets.compass,assets.gleam,300,300);
            pageNumber=null;
            if(Pages>1){
                pageNumber=Group(stage,"Page",-428);
                Text(pageNumber.transform,(page+1)+"  /  "+Pages,0,40,260,22,false,C("edcc91"),4);
            }
            present(panel,panel,Advance);
        }
        static float S(float t){t=Clamp01(t);return t*t*(3-2*t);}
        static float Damp(float t,float coefficient)=>Exp(-Max(0,t)*coefficient);
        static Vector2 V(float x,float y)=>new Vector2(x,y);
        static void Alpha(Graphic g,float a){g.color=new Color(1,1,1,Clamp01(a));}
        void Render(){
            float outT=S(leaving/(reduced?.15f:.42f));
            float fade=reduced?outT:S((leaving-.07f)/.21f);
            float t=reduced?Last+1.52f:time;
            float drop=t-Strike;
            float shot=more?4.67f:reduced?5.23f:t;
            float shock=S((shot-1.53f)/.37f)*Damp(shot-1.90f,3.29f);
            float waiting=S(t/.28f);
            float phase=reduced?0:t;
            cover.alpha=waiting*(1-S((leaving-.14f)/.28f));
            if(page+1<Pages)cover.alpha=waiting;
            if(reduced)cover.alpha=S(time/.16f)*(1-outT);
            int nextCount=closing&&!reduced?Clamp(items.Length-(page+1)*PageSize,0,PageSize):0;
            volume.Frame(shot,fade,settings.Count,nextCount,Clamp01(leaving/.42f));
            large.material.SetVector("_Lights",volume.Lights);
            large.material.SetVector("_Hinge",volume.Hinge);
            float elapsed=Max(0,shot-Strike);
            float roomTime=shot-elapsed+6f*(1-Exp(-elapsed/6f));
            cloth.material.SetVector("_Clock",new Vector4(roomTime,0,0,shock));
            large.material.SetVector("_Moment",new Vector4(shot,shock,settings.Count==1?1:0,settings.Count));
            var accents=Vector4.zero;
            for(int k=0;k<settings.Count;k++)accents[k]=S(settings[k].focus);
            large.material.SetVector("_Accents",accents);
            float reveal=S((drop-.02f)/.63f);
            stamp.rectTransform.sizeDelta=Vector2.one*(82+94*(1-reveal));
            stamp.rectTransform.anchoredPosition=V(0,449-56*(1-reveal));
            stamp.rectTransform.localRotation=Quaternion.Euler(0,0,95*(1-reveal));
            stamp.material.SetVector("_Glint",new Vector4(drop*1.36f-.2f,0,0,0));
            Alpha(stamp,reveal*(1-fade));
            heading.alpha=S((drop-.07f)/.56f)*(1-fade);
            ((RectTransform)heading.transform).anchoredPosition=V(0,358+16*(1-heading.alpha));
            foreach(var s in settings){
                float local=drop-s.offset;
                bool solo=settings.Count==1;
                float on=S((local+.02f)/.22f)*(1-fade);
                float e=Max(0,local);
                float spring=1-.87f*Damp(e,5.56f)*Cos(5.74f*e);
                float kick=S((local+.02f)/.095f)*Damp(local-.095f,4.7f);
                float seed=s.offset*5.6f;
                float drift=phase*1.44f+seed;
                int id=s.item.item.Data.id;
                bool gem=s.item.item.Data.category==ItemCategory.Gem,guard=s.item.item.Data.category==ItemCategory.Armor;
                float anchor=solo?76:88;
                float clearance=solo?0:settings.Count==4?18:settings.Count==3?11:7;
                float height=solo?225:s.radius+26;
                s.pivot.anchoredPosition=V(s.x,anchor+outT*12);
                s.pivot.localScale=Vector3.one*(1-(reduced?0:.14f*fade));
                s.ring.material.SetVector("_Moment",new Vector4(phase+seed,kick,e,solo?0:1));
                s.ring.material.SetVector("_Lens",new Vector4(s.radius,.85f,height/s.radius,seed));
                s.ring.material.SetVector("_Aura",!solo?new Vector4(1,.71f,.39f,s.focus):gem?new Vector4(.27f,.93f,.99f,1):
                    guard?new Vector4(1,.51f,.21f,1):
                    id==11034?new Vector4(1,.65f,.26f,1):
                    id==11024?new Vector4(.56f,.69f,1,1):
                    new Vector4(.81f,.89f,1,1));
                Alpha(s.ring,S((local+.11f)/.21f)*(1-fade));
                float lift=Damp(e,4.5f)*Cos(e*(guard?4.2f:5.9f));
                if(!solo)lift=Damp(e,guard?5.95f:gem?4.85f:5.32f)*Cos(e*(guard?4.85f:gem?6.55f:5.92f));
                float focus=solo?s.focus:S(s.focus);
                Vector2 pos=V(0,(solo?(guard?4:9):guard?2.3f:gem?4.6f:3.2f)*Sin(drift)+clearance-(height+clearance)*lift+(solo?9:12)*focus);
                if(s.render){
                    float twist=Damp(e,4.35f);
                    float yaw=(gem?26:guard?8:16)*(solo?1:.56f)*Sin(drift*.86f)-(gem?174:guard?43:113)*twist;
                    float pitch=(guard?2:7)*(solo?1:.6f)*Cos(drift)-(id==11034?284:31)*twist;
                    if(!solo){
                        float turn=guard?3.3f:gem?8.3f:5.4f;
                        yaw-=s.gaze.x*turn;
                        pitch+=s.gaze.y*turn*.63f;
                        if(s.lit!=s.item){
                            s.lit.modelMaterial.SetVector("_Light",new Vector4(phase+seed,e,focus,gem?1:0));
                            s.lit.modelMaterial.SetVector("_Eye",new Vector4(s.gaze.x,s.gaze.y,0,guard?1:0));
                        }
                    }
                    var pose=Quaternion.Euler(pitch,yaw,s.tilt+3*Sin(drift*.79f)-(guard?9:30)*twist);
                    s.render.Show(s.lit,pose,s.size*spring*(1+.05f*focus),false,new Color(1,1,1,on));
                    s.icon.rectTransform.anchoredPosition=pos;
                    float shine=Repeat(e,solo?3.6f:9f)*(gem?.95f:1.4f)-.64f;
                    s.icon.material.SetVector("_Glint",new Vector4(shine,kick,Cos(drift),solo?0:1));
                }else{
                    Alpha(s.fallback,on);s.fallback.rectTransform.anchoredPosition=pos;s.fallback.rectTransform.localScale=Vector3.one*spring;
                }
                s.copy.alpha=S((local-.24f)/.43f)*(1-fade);
                ((RectTransform)s.copy.transform).anchoredPosition=V(0,-17*(1-s.copy.alpha));
            }
            if(pageNumber){
                pageNumber.alpha=S((t-Last-.36f)/.26f)*(1-fade);
                if(hovered!=null&&tip&&tip.panel.anchoredPosition.y<-140)pageNumber.alpha=0;
            }
        }
        void Sound(){
            if(closing)return;
            if(reduced){if(soundStep<3){root.Play(assets.facet);soundStep=3;}return;}
            if(soundStep==0){root.Play(assets.draw);soundStep++;}
            if(soundStep==1&&time>=.57f){root.Play(assets.wake);soundStep++;}
            if(soundStep==2&&time>=.83f){root.Play(root.style.sounds.awardClasp);soundStep++;}
            if(soundStep==3&&time>=1.01f){root.Play(assets.pages);soundStep++;}
            if(soundStep==4&&time>=Strike-.087f){root.Play(assets.release);soundStep++;}
            for(int j=0;j<settings.Count;j++){
                var s=settings[j];
                if(!s.struck&&time>=Strike+s.offset+.065f){
                    var kind=s.item.item.Data.category;
                    var clip=j==settings.Count-1?assets.settle:kind switch{
                        ItemCategory.Gem=>assets.jewel, ItemCategory.Armor=>assets.armor, _=>assets.facet};
                    root.Play(clip);s.struck=true;
                }
            }
        }
        void Hover(Vector2? cursor,float dt){
            Setting next=null;
            Vector2 aim=Vector2.zero;
            if(Ready&&cursor.HasValue){
                var canvas=stage.GetComponentInParent<Canvas>();
                var camera=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
                if(RectTransformUtility.ScreenPointToLocalPointInRectangle(stage,cursor.Value,camera,out var pt)){
                    foreach(var s in settings){
                        var p=pt-s.pivot.anchoredPosition;
                        float halfWidth=settings.Count==1?268:Min(s.pivot.rect.width*.5f,s.radius+46);
                        if(Abs(p.x)<=halfWidth&&p.y<=s.radius&&p.y>=-s.radius-171){
                            aim=Vector2.ClampMagnitude(p/s.radius,1f);
                            next=s;break;
                        }
                    }
                }
            }
            foreach(var s in settings){
                s.focus=MoveTowards(s.focus,s==next?1f:0f,reduced?1:dt*7);
                s.gaze=Vector2.Lerp(s.gaze,!reduced&&s==next?aim:Vector2.zero,1-Exp(-dt*14));
            }
            if(next==hovered)return;
            hovered=next;
            if(next==null){if(tip)tip.Hide();return;}
            if(!tip){
                // Isolate the card from the bag's LateUpdate, which hides normal tips during a modal.
                tip=Object.Instantiate(assets.tooltip,stage,false);
                tip.enabled=false;
                if(!tip.TryGetComponent<CanvasGroup>(out var group))group=tip.gameObject.AddComponent<CanvasGroup>();
                group.interactable=group.blocksRaycasts=false;
            }
            var item=new BagItem(0,next.item.item,Vector2Int.zero);
            var entry=assets.inventory.Present(item,root.reduceMotion);
            tip.panel.gameObject.SetActive(true);
            assets.inspect(tip,entry,next.pivot);
            tip.panel.SetAsLastSibling();
            var size=tip.panel.rect.size;
            // Use the space below the names if the card fits there without hiding another relic.
            float top=88-next.radius-143-31;
            float lowerScale=Min(1,(top+517)/size.y);
            if(settings.Count>1&&lowerScale>=.88f){
                tip.panel.localScale=Vector3.one*lowerScale;
                tip.panel.anchoredPosition=V(next.x,top-size.y*lowerScale*.5f);
                return;
            }
            float scale=Min(1,940f/size.y);
            tip.panel.localScale=Vector3.one*scale;
            var half=size*(.5f*scale);
            float side=next.x>0?-1:1;
            float x=next.x+side*(next.radius+half.x+20);
            tip.panel.anchoredPosition=V(Clamp(x,-932+half.x,932-half.x),Min(48,510-half.y));
        }
        public void Advance(){
            if(!panel||closing||lockout>0)return;
            lockout=.2f;
            if(!Ready){
                time=Last+1.1f;soundStep=5;
                foreach(var s in settings)s.struck=true;
                root.Play(assets.settle);return;
            }
            Dismiss();
        }
        void Dismiss(){
            closing=true;
            if(page+1<Pages)root.Play(root.style.sounds.pageTurn);
        }
        static bool Pressed(){
            if(Keyboard.current?.anyKey.wasPressedThisFrame==true||UnityEngine.InputSystem.Pointer.current?.press.wasPressedThisFrame==true)return true;
            var mouse=Mouse.current;
            if(mouse!=null&&(mouse.rightButton.wasPressedThisFrame||mouse.middleButton.wasPressedThisFrame||
                mouse.backButton.wasPressedThisFrame||mouse.forwardButton.wasPressedThisFrame))return true;
            if(Gamepad.current!=null)foreach(var input in Gamepad.current.allControls)
                if(input is ButtonControl button&&button.wasPressedThisFrame)return true;
            return false;
        }
        public void Tick(float dt)=>Tick(dt,UnityEngine.InputSystem.Pointer.current?.position.ReadValue(),Pressed());
        public void Tick(float dt,Vector2? cursor,bool press){
            if(!root){Dispose();return;}
            if(!panel){
                if(root.CapturesGameInput||pending.Count==0)return;
                items=pending.Dequeue();page=0;more=false;Open();
            }
            if(!panel.activeInHierarchy){Release();return;}
            lockout-=dt;
            // Only accelerate the binding and page turns. Keep the relics' idle motion at 1x.
            float extra=Min(Max(0,Strike-time)/OpeningRate,dt)*(OpeningRate-1);
            time+=dt+(reduced||more?0:extra);
            if(press)Advance();
            Hover(cursor,dt);
            if(closing)leaving+=dt;
            Sound();Render();
            if(closing&&leaving>=(reduced?.15f:.42f)){
                Release();
                if(++page<Pages){more=true;Open();Render();}
            }
        }
        void Release(){
            if(panel){
                if(root&&panel.activeInHierarchy&&root.HasModal)root.CloseModal();
                Object.Destroy(panel);panel=null;
            }
            tip=null;hovered=null;
            volume?.Dispose();volume=null;
            foreach(var m in owned)Object.Destroy(m);
            owned.Clear();settings.Clear();
        }
        public void Dispose(){Release();pending.Clear();}
    }
}
