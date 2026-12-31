#if UNITY_EDITOR
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using A=TMPro.TextAlignmentOptions;

namespace GameLab.UI
{
    internal static class PanelOrnaments
    {
        internal static void Slice(Image frame,string name,float scale)
        {
            var path="Assets/05.Art/UI/Leather/"+name+"Panel.asset";
            var sprite=AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if(!sprite || sprite.border==Vector4.zero)throw new System.InvalidOperationException(path);
            frame.sprite=sprite;
            frame.type=Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier=1/scale;
        }

        internal static RoadShade[] Wings(Transform parent,float x,float y,float length,float gap,string hex)
        {
            ColorUtility.TryParseHtmlString("#"+hex,out var tint);
            var rays=new RoadShade[2];
            for(int i=0;i<2;i++){
                int side=i==0?-1:1;
                var host=new GameObject("Gilt rule",typeof(RectTransform));
                SceneManager.MoveGameObjectToScene(host,parent.gameObject.scene);
                var line=rays[i]=host.AddComponent<RoadShade>();
                line.raycastTarget=false;
                line.start=tint;line.end=new Color(tint.r,tint.g,tint.b,0);
                var r=line.rectTransform;
                r.SetParent(parent,false);
                r.anchorMin=r.anchorMax=Vector2.up;
                r.anchoredPosition=new Vector2(x+side*(gap+length/2),-y);
                r.sizeDelta=new Vector2(length,1.6f);
                if(side<0)r.localRotation=Quaternion.Euler(0,0,180);
                var gem=new GameObject("Point",typeof(RectTransform)).AddComponent<Image>();
                gem.raycastTarget=false;gem.color=tint;
                gem.rectTransform.SetParent(r,false);
                gem.rectTransform.sizeDelta=new Vector2(4.3f,4.3f);
                gem.rectTransform.anchoredPosition=new Vector2(-length/2,0);
                gem.rectTransform.localRotation=Quaternion.Euler(0,0,45);
            }
            return rays;
        }
    }

    public sealed partial class MemoryLoom
    {
        const string Folder="Assets/05.Art/UI/";
        const string Path="Assets/02.Prefabs/UI/08_Title/PF_MemoryLoom.prefab";
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Preview(){
            if(SceneManager.GetActiveScene().path!="Assets/00.Scenes/Test/jeonchanwoo/DEV_UIIntegration.unity")return;
            var ui=FindFirstObjectByType<UiShowcase>(FindObjectsInactive.Include);
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(Path);
            if(!ui || !ui.root || !ui.root.popupLayer || !asset) return;
            if(ui.GetComponent<OZGL4.Growth.GrowthBootstrap>())return;
            if(ui.root.popupLayer.GetComponentInChildren<MemoryLoom>(true)) return;
            Bind(ui,asset.GetComponent<MemoryLoom>(),new MemoryDraft());
        }

        public static string Bake(){
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new System.InvalidOperationException();
            var scene=EditorSceneManager.NewPreviewScene();
            try{
                var obj=new GameObject("PF_MemoryLoom",typeof(RectTransform));
                SceneManager.MoveGameObjectToScene(obj,scene);
                var view=obj.AddComponent<MemoryLoom>();
                view.Build(scene);
                var asset=PrefabUtility.SaveAsPrefabAsset(obj,Path,out var success);
                return success&&asset?"Baked "+Path:"Save failed";
            }finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
        static void Place(RectTransform r,float x,float y,float w,float h){
            r.anchorMin=r.anchorMax=Vector2.up;r.pivot=Vector2.one*.5f;
            r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);
        }
        static void Full(RectTransform r){
            r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;
        }
        RectTransform Box(Transform parent,string label,float x,float y,float w,float h){
            var go=new GameObject(label,typeof(RectTransform));
            SceneManager.MoveGameObjectToScene(go,parent.gameObject.scene);
            var rect=(RectTransform)go.transform;rect.SetParent(parent,false);Place(rect,x,y,w,h);return rect;
        }
        RectTransform Center(Transform parent,string label){
            var r=Box(parent,label,0,0,1920,1080);
            r.anchorMin=r.anchorMax=Vector2.one*.5f;return r;
        }
        Image Fill(Transform p,float x,float y,float w,float h,string hex){
            var pic=Box(p,"Ink",x,y,w,h).gameObject.AddComponent<Image>();
            pic.color=Ink(hex);pic.raycastTarget=false;return pic;
        }
        BagTrim Trim(Transform p,BagTrim.Style type,float x,float y,float w,float h,string hex){
            var node=Box(p,type.ToString(),x,y,w,h).gameObject;
            node.AddComponent<CanvasRenderer>();
            var t=node.AddComponent<BagTrim>();
            t.style=type;t.color=Ink(hex);t.raycastTarget=false;
            return t;
        }
        void Line(Transform p,float x,float y,float w,string hex="C995546D"){
            Trim(p,BagTrim.Style.Rule,x,y,w,1.5f,hex);
        }
        RawImage Art(Transform p,string path,float x,float y,float w,float h){
            var t=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+path+".png");
            if(!t)throw new System.InvalidOperationException(path);
            var im=Box(p,t.name,x,y,w,h).gameObject.AddComponent<RawImage>();
            im.texture=t;im.raycastTarget=false;return im;
        }
        TMP_Text Label(Transform p,string text,float x,float y,float w,float h,float size,string hex="FFF1D4",bool serif=false,A alignment=A.Center){
            // 제목체와 본문체의 한글 중심선 보정
            var t=Box(p,string.IsNullOrEmpty(text)?"Value":text,x,y+(serif?Mathf.Round(size*.065f):0),w,h).gameObject.AddComponent<TextMeshProUGUI>();
            t.font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Folder+"Fonts/"+(serif?"Title":"Body")+".asset");
            t.color=Ink(hex);t.alignment=alignment switch {A.Left=>A.MidlineLeft,A.Right=>A.MidlineRight,A.Center=>A.Midline,_=>alignment};t.raycastTarget=false;t.textWrappingMode=TextWrappingModes.NoWrap;
            t.enableAutoSizing=true;t.fontSizeMax=size;t.fontSizeMin=size*.73f;t.fontSize=size;t.text=text;return t;
        }
        static Button Click(Graphic g){
            g.raycastTarget=true;
            var b=g.gameObject.AddComponent<Button>();b.targetGraphic=g;
            var colors=b.colors;colors.normalColor=new Color(.79f,.79f,.79f,1);
            colors.highlightedColor=new Color(1,.96f,.85f,1);colors.selectedColor=new Color(.89f,.84f,.8f,1);
            colors.disabledColor=new Color(.48f,.46f,.43f,.78f);
            colors.pressedColor=new Color(.64f,.64f,.64f,1);colors.colorMultiplier=1.27f;colors.fadeDuration=.085f;b.colors=colors;return b;
        }
        Button Command(Transform p,string name,string pattern,float x,float y,float w,float h,float font,out TMP_Text text){
            var g=Fill(p,x,y,w,h,"FFFFFF");
            g.name=name;
            g.sprite=AssetDatabase.LoadAssetAtPath<Sprite>(Folder+"Controls/Kit2"+pattern+".png");
            if(!g.sprite)throw new System.InvalidOperationException(pattern);
            g.type=Image.Type.Sliced;
            g.pixelsPerUnitMultiplier=.84f;
            text=Label(g.transform,name,w/2,h/2,w-24,h-4,font);
            var button=Click(g);
            if(!pattern.StartsWith("ring."))g.gameObject.AddComponent<ButtonSurface>().caption=text;
            return button;
        }
        Tab Menu(Transform p,string line,float x,float y,float w,float h,float size){
            var field=Trim(p,BagTrim.Style.Pool,x,y,w,h,"C48A4008");field.name=line;
            var light=Box(field.transform,"Selected",w/2,h/2,w,h);
            Trim(light,BagTrim.Style.Pool,w*.5f,h*.76f,w*1.08f,h*.91f,"FFB74435");
            Line(light,w*.5f,h-1,382,"FDD48AFF");
            Fill(light,w*.5f,h-1,6,6,"FFE3A3").rectTransform.localRotation=Quaternion.Euler(0,0,45);
            PanelOrnaments.Wings(light,w/2,h/2,73,96,"E1B475AD");
            var text=Label(field.transform,line,w/2,h*.5f-3,w-8,h-5,size,"FEEAC7",true);
            return new Tab{button=Click(field),text=text,highlight=light.gameObject};
        }
        CanvasGroup Shade(string name,string hex){
            var shade=Fill(transform,0,0,0,0,hex);shade.name=name;shade.raycastTarget=true;Full(shade.rectTransform);
            return shade.gameObject.AddComponent<CanvasGroup>();
        }
        TitleRelief Metal(Transform parent,TitleRelief.Shape shape,float x,float y,float w,float h)
        {
            var g=Box(parent,shape.ToString(),x,y,w,h).gameObject.AddComponent<TitleRelief>();
            g.raycastTarget=false;g.shape=shape;return g;
        }
        static readonly string[] headings={"전투 능력","모험 준비"};
        void MakeTabs()
        {
            tabs=new Tab[headings.Length];
            for(int i=0;i<tabs.Length;i++)
                tabs[i]=Menu(board,headings[i],279+484*i,65,468,80,30);
            Fill(board,521,64,1.3f,30,"E6B56562");
        }
        void Build(Scene scene)
        {
            Full((RectTransform)transform);
            homeToast=Box(transform,"Applied",0,0,550,77).gameObject;
            var toast=(RectTransform)homeToast.transform;toast.anchorMin=toast.anchorMax=Vector2.one*.5f;toast.anchoredPosition=new Vector2(0,-427);
            Trim(toast,BagTrim.Style.Pool,275,38,770,122,"0D0707FF");
            caption=Label(toast,"",275,37,542,60,26,"FFE3A3");
            homeToast.SetActive(false);
            room=Shade("Permanent upgrades","08081AFF");
            page=Center(room.transform,"Atelier");
            Art(page,"Growth/Workshop",960,540,1920,1081).gameObject.AddComponent<RoomBackdrop>();
            Metal(page,TitleRelief.Shape.Night,960,540,1920,1080);
            motes=Metal(page,TitleRelief.Shape.Motes,960,540,1920,1080);
            Art(page,"Leather/compass",152,99,84,84);
            Label(page,"무한 모드",359,66,282,42,22,"F0C885",false,A.Left);
            Label(page,"영구 강화",399,115,362,79,47,"FFF1D8",true,A.Left);
            trial=Label(page,"미리보기",531,118,154,47,21,"D5BA91").gameObject;
            back=BagRoom.BackLink(page,"타이틀로",99);

            Trim(page,BagTrim.Style.Pool,389,944,800,114,"0F0805EB");
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02.Prefabs/UI/02_TalkingBag/PF_TalkingBag.prefab");
            var copy=(GameObject)PrefabUtility.InstantiatePrefab(asset,scene);
            library=AssetDatabase.LoadAssetAtPath<InventoryLibrary>("Assets/03.Data/UI/InventoryLibrary.asset");
            bag=copy.GetComponent<TalkingBag>();
            bag.grid.itemPrefab=AssetDatabase.LoadAssetAtPath<BagItemView>("Assets/02.Prefabs/UI/10_Bag/PF_InventoryItem.prefab");
            var br=(RectTransform)copy.transform;
            br.SetParent(page,false);Place(br,389,575,480,691.2f);br.localScale=Vector3.one*(511f/480);
            if(!copy.TryGetComponent<CanvasGroup>(out var guard))guard=copy.AddComponent<CanvasGroup>();
            guard.blocksRaycasts=false;guard.interactable=false;copy.SetActive(true);

            board=Box(page,"Embroidery",1265,576,1042,922);
            Line(board,521,105,1110);
            MakeTabs();
            var p=Box(board,"Upgrades",521,461,1042,922);
            weave=Metal(p,TitleRelief.Shape.Weave,521,193,1100,100);
            for(int i=0;i<2;i++)sections[i]=Box(p,headings[i],521,461,1042,922).gameObject;
            for(int i=0;i<rows.Length;i++)MakeRow(i);
            hoop=Box(p,"Embroidery hoop",232,496,397,397);
            Trim(hoop,BagTrim.Style.Pool,198,198,640,602,"D882323E");
            Art(hoop,"Growth/Hoop",198.5f,198.5f,397,397);
            patch=Art(hoop,"Growth/Embroidery",198,197,242,242);
            patch.uvRect=new Rect(0,2f/3,1f/3,1f/3);
            patch.material=AssetDatabase.LoadAssetAtPath<Material>(Folder+"Title/ScreenLogo.mat");
            twinkle=Metal(hoop,TitleRelief.Shape.Hoop,198,198,364,364);
            detail=Box(p,"Upgrade effect",521,461,1042,922).gameObject.AddComponent<CanvasGroup>();
            var info=detail.transform;
            Line(info,604,337,94);Line(info,882,337,94);
            level=Label(info,"",743,337,185,41,21,"F1C37E");
            namePlate=Label(info,"",743,387,519,75,46,"FFF1D7",true);
            description=Label(info,"",743,454,525,49,22,"F8EADB");
            Trim(info,BagTrim.Style.Band,743,550,540,90,"090917E8");
            Line(info,743,505,540);Line(info,743,596,540);
            line=Box(info,"Values",743,550,512,90).gameObject;
            Label(line.transform,"현재",134,22,211,35,20,"CEBDA9");
            Label(line.transform,"다음 단계",378,22,211,35,20,"EBC079");
            const float valueY=59;
            before=Label(line.transform,"",134,valueY,220,45,33);
            after=Label(line.transform,"",378,valueY,220,45,33,"FFDB91");
            Label(line.transform,"→",256,valueY,73,51,33,"D2A064");
            current=Label(info,"",743,550,475,66,25,"F7D596");
            dec=Command(p,"−","ring.56.56",563,657,58,58,27,out _);
            inc=Command(p,"한 단계 추가","secondary.320.74",743,657,292,66,23,out price);
            Place(price.rectTransform,101,33,173,49);
            cost=Box(inc.transform,"Cost",230,33,112,56).gameObject;
            Fill(cost.transform,0,28,1,24,"CA9D6BA8");
            Icon(cost.transform,11,24,28,32);
            fee=Label(cost.transform,"",65,28,44,39,23,"FFD89C");

            Line(board,521,724,1074,"E6BD8199");
            var pocket=Box(board,"Thread balance",232,790,460,54);
            var group=pocket.gameObject.AddComponent<HorizontalLayoutGroup>();
            group.childAlignment=TextAnchor.MiddleCenter;
            group.childControlWidth=true;
            group.childControlHeight=group.childForceExpandWidth=group.childForceExpandHeight=false;
            group.spacing=17;
            Icon(pocket,11,0,0,45);
            var size=pocket.GetChild(0).gameObject.AddComponent<LayoutElement>();
            size.preferredWidth=size.minWidth=45;
            Label(pocket,"재봉실",0,0,84,46,23,"E1C59E");
            wallet=Label(pocket,"",0,0,105,46,26,"FFF1D4");
            pending=Label(pocket,"",0,0,163,46,26,"FFDC94");
            undo=Click(Label(board,"변경 취소",574,790,148,69,23,"E2CDB2"));
            apply=Command(board,"적용하기","action.278.74",835,790,302,69,26,out applyText);
            Place(applyText.rectTransform,151,34.5f,149,52);
            totalCost=Box(apply.transform,"Total",220,34.5f,108,55).gameObject;
            Fill(totalCost.transform,4,27.5f,1.2f,27,"FFD18B88");
            Icon(totalCost.transform,11,34,27.5f,36);
            totalPrice=Label(totalCost.transform,"",77,27.5f,56,43,24,"FFDC94");
            totalCost.SetActive(false);
            stitch=AssetDatabase.LoadAssetAtPath<AudioClip>(Folder+"Audio/Items/gleam.wav");
            turn=AssetDatabase.LoadAssetAtPath<AudioClip>(Folder+"Audio/SoftClasp.wav");
            room.gameObject.SetActive(false);
            MakeDialog();
        }
    }
}
#endif
