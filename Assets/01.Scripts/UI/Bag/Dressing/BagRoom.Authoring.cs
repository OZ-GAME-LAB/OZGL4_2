#if UNITY_EDITOR
using System;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Mark = GameLab.UI.BagEngraving.Mark;

namespace GameLab.UI
{
    internal sealed partial class BagRoom
    {
        internal const string PrefabPath="Assets/02.Prefabs/UI/08_Title/PF_BagRoom.prefab";
        const string ArtPath="Assets/05.Art/UI/Resources/GameLab/Dressing/Room.asset";
        const string Original="Assets/02.Prefabs/UI/02_TalkingBag/PF_TalkingBag.prefab";

        static T Required<T>(string path) where T:UnityEngine.Object
        {
            var item=AssetDatabase.LoadAssetAtPath<T>(path);
            return item?item:throw new InvalidOperationException(path);
        }

        // Author the fixed room once. The live collection is populated by BagShelf.
        internal static void Bake()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)throw new InvalidOperationException();
            var data=Required<BagRoomArt>(ArtPath);
            if(EditorUtility.IsDirty(data))throw new InvalidOperationException(ArtPath);
            if(data.dressing&&AssetDatabase.GetAssetPath(data.dressing)!=PrefabPath)throw new InvalidOperationException("Different dressing room");
            var scene=EditorSceneManager.NewPreviewScene();
            try{
                var obj=new GameObject("PF_BagRoom",typeof(RectTransform),typeof(CanvasGroup));
                SceneManager.MoveGameObjectToScene(obj,scene);
                obj.SetActive(false);
                var view=obj.AddComponent<BagRoom>();
                view.Build(scene,data);
                var prefab=PrefabUtility.SaveAsPrefabAsset(obj,PrefabPath,out bool ok);
                if(!ok||!prefab||!prefab.TryGetComponent<BagRoom>(out var room)||!room.bag||!room.save||!room.bag.grid.itemPrefab)
                    throw new InvalidOperationException(PrefabPath);
                var source=new SerializedObject(data);
                source.FindProperty(nameof(BagRoomArt.dressing)).objectReferenceValue=room;
                source.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssetIfDirty(data);
            }finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
        static Sprite FindArt(string name)=>Required<Sprite>("Assets/05.Art/UI/Controls/"+name+".png");


        const string Textures="Assets/05.Art/UI/Resources/GameLab/Dressing/";

        internal static Button BackLink(Transform owner,string label,float y) =>
            Link(owner,label,Mark.Back,1701,y,190,38,25);

        static Button Link(Transform owner,string label,Mark icon,float x,float y,float w,float inset,float size=24)
        {
            var hit=Ink(owner,x,y,w,74,"FFFFFF00");hit.name=label;
            var t=hit.transform;
            Engrave(t,icon,inset,37,27);
            float start=inset+24;
            var fonts=Required<UITypography>("Assets/03.Data/UI/UITypography.asset");
            Caption(Area(t,"Text",(w+start)/2,36,w-start,54),label,fonts.body,size,"F4DEBF",TextAlignmentOptions.Left);
            var b=Click(hit);
            Hover(b,Trim(t,BagTrim.Style.Pool,w/2,43,w*1.18f,98,"F8BE70"));
            return b;
        }
        Button Side(float x,bool right)
        {
            var pad=Ink(page,x,504,64,102,"00000000");
            pad.name=right?"다음 가방":"이전 가방";
            Trim(pad.transform,BagTrim.Style.Pool,32,51,102,142,"080309DE");
            var arrow=Engrave(pad.transform,Mark.Previous,32,51,44,"FFDF9E");
            if(right)arrow.rectTransform.localScale=new Vector3(-1,1,1);
            var b=Click(pad);
            Hover(b,Trim(pad.transform,BagTrim.Style.Pool,32,51,92,136,"FFB754"));
            return b;
        }
        void MainHeading()
        {
            // Resolve the same artwork, caption baselines, font weights and scale as the bag screen.
            var data=Required<UiExamples>("Assets/03.Data/UI/Showcase/UiExamples.asset").Resolve("bag");
            var layout=Array.Find(data.layout,w=>w.key=="panel_j-header_0");
            var src=Required<UiPanel>("Assets/02.Prefabs/UI/02_TalkingBag/PF_Bag.prefab").Find(layout.key);
            var bar=Area(page,"Heading",0,0,1,1);
            var header=new UiWidget{
                key=layout.key,anchor=bar,graphic=Ink(bar,0,0,1,1,"FFFFFF"),
                texts=new[]{Label(bar,"",0,0,1,1,20),Label(bar,"",0,0,1,1,47)}
            };
            header.Apply(layout,Required<UiStyle>("Assets/03.Data/UI/UiStyle.asset"));
            header.anchor.localScale=src.anchor.localScale;
            header.texts[0].text="무한 모드 전용";
            header.texts[1].text="가방 꾸미기";
            Trim(page,BagTrim.Style.Pool,1701,64,232,72,"090812A3");
            back=BackLink(page,"돌아가기",64);
        }

        void Build(Scene scene,BagRoomArt art)
        {
            var full=(RectTransform)transform;
            full.anchorMin=Vector2.zero;full.anchorMax=Vector2.one;full.offsetMin=full.offsetMax=Vector2.zero;
            var bg=gameObject.AddComponent<Image>();bg.color=C("060610");
            page=Area(full,"Observatory",0,0,1920,1080);
            page.anchorMin=page.anchorMax=page.pivot=Vector2.one*.5f;page.anchoredPosition=Vector2.zero;
            Texture(page,Required<Texture2D>(Textures+"observatory.png"),960,540,1920,1080).gameObject.AddComponent<RoomBackdrop>();
            thumbs=Required<Texture2D>(Textures+"portraits.png");
            compass=art.compass;
            Trim(page,BagTrim.Style.Wash,960,162,1920,324,"06081499");
            Trim(page,BagTrim.Style.Wash,960,949,1920,262,"080610E8").rectTransform.localEulerAngles=Vector3.forward*180;
            Trim(page,BagTrim.Style.Veil,504,540,1008,1080,"FFFFFF");
            Trim(page,BagTrim.Style.Pool,1298,48,1440,428,"07091AC7");
            sky=Trim(page,BagTrim.Style.Sky,960,540,1920,1080,"FFFFFF");
            shade=Trim(page,BagTrim.Style.Pool,SeatX,SeatY,895,114,"040208FF");
            contact=Trim(page,BagTrim.Style.Pool,SeatX,SeatY,665,54,"040104FF");
            MainHeading();
            previous=Side(838,false);next=Side(1758,true);
            stage=Area(page,"Fitting",SeatX,556,480,691.2f);
            var copy=(GameObject)PrefabUtility.InstantiatePrefab(Required<GameObject>(Original),scene);
            bag=copy.GetComponent<TalkingBag>();
            bag.grid.itemPrefab=Required<BagItemView>("Assets/02.Prefabs/UI/10_Bag/PF_InventoryItem.prefab");
            var rt=(RectTransform)copy.transform;
            rt.SetParent(stage,false);Place(rt,240,345.6f,480,691.2f);rt.localScale=Vector3.one;
            copy.SetActive(true);
            PrefabUtility.RecordPrefabInstancePropertyModifications(bag.grid);
            PrefabUtility.RecordPrefabInstancePropertyModifications(rt);

            var seal=Ink(bag.actionSlot,120,25.2f,212,50,"FFFFFF00");
            seal.name="나침반";
            var emblem=seal.transform;
            Line(emblem,58,25,49,.86f);Line(emblem,154,25,49,.86f);
            Gem(emblem,77,25,5,"E2B26F");Gem(emblem,135,25,5,"E2B26F");
            Texture(emblem,compass,106,25,45,45);
            clasp=Click(seal);
            Hover(clasp,Trim(emblem,BagTrim.Style.Pool,106,25,212,82,"FFBE63"));
            Navigation();Collection();Details();Responses();SaveBar();Dialogs();
            ghost=Ink(page,0,0,84,112,"FFFFFF");
            ghost.preserveAspect=true;ghost.gameObject.SetActive(false);
        }
        void Navigation()
        {
            Line(page,410,249,646,.84f);
            tabGlow=Trim(page,BagTrim.Style.Pool,169.5f,236,257,90,"F8AD4332");
            tabRule=Trim(page,BagTrim.Style.Rule,169.5f,249,183,3,"FFE1A4");
            tabGem=Ink(page,169.5f,249,8,8,"FFDA93");tabGem.rectTransform.localEulerAngles=Vector3.forward*45;
            skinTab=Ink(page,169.5f,214,165,78,"FFFFFF00");skinTab.name="가방";
            charmTab=Ink(page,334.5f,214,165,78,"FFFFFF00");charmTab.name="장식";
            void Heading(Image tab,int count,out TMP_Text title,out TMP_Text number){
                var p=tab.transform;
                title=Label(p,tab.name,64,37,73,58,29,"FFF0CF",true);
                number=Label(p,count.ToString(),119,41,43,42,22,"EDBE7D");
                Hover(Click(tab),Trim(p,BagTrim.Style.Pool,82.5f,52,207,80,"FFBC69"));
            }
            Heading(skinTab,BagLook.All.Length,out skinText,out skinCount);
            Heading(charmTab,BagLook.Trinkets.Length,out charmText,out charmCount);
            Ink(page,252,215,1,26,"D6AA697B");
            home=Link(page,"선택한 가방",Mark.Locate,640,214,185,41,21);
            restore=Link(page,"기본 장식으로",Mark.Reset,638,214,190,28,21);
        }

        void Collection()
        {
            var window=Area(page,"Window",ShelfX+ShelfWidth*.5f,553,ShelfWidth,ShelfHeight);
            var hit=window.gameObject.AddComponent<Image>();hit.color=Color.clear;
            window.gameObject.AddComponent<RectMask2D>();
            cards=Area(window,"Collection",0,0,ShelfWidth,ShelfHeight);
            cards.anchorMin=cards.anchorMax=cards.pivot=new Vector2(0,1);
            bagList=cards;
            charmList=Area(window,"Charms",0,0,ShelfWidth,ShelfHeight);
            charmList.anchorMin=charmList.anchorMax=charmList.pivot=new Vector2(0,1);
            charmList.anchoredPosition=Vector2.zero;
            charmList.gameObject.SetActive(false);
            scroll=window.gameObject.AddComponent<ScrollRect>();
            scroll.viewport=window;scroll.content=cards;scroll.horizontal=false;scroll.vertical=true;
            scroll.movementType=ScrollRect.MovementType.Clamped;scroll.inertia=true;
            var track=Ink(page,729,553,28,564,"180D0A00");track.name="Scroll";track.raycastTarget=true;
            trackLine=Ink(track.transform,14,282,1.5f,553,"E2B37066").rectTransform;
            var thumb=Ink(track.transform,14,282,5,84,"D6A763");thumb.raycastTarget=true;
            for(int n=0;n<2;n++){
                var x=Ink(thumb.transform,0,0,10,10,"F9D28B").rectTransform;
                x.anchorMin=x.anchorMax=new Vector2(.5f,n);
                x.anchoredPosition=new Vector2(0,n==0?6:-6);x.localEulerAngles=Vector3.forward*45;
            }
            rail=track.gameObject.AddComponent<Scrollbar>();
            rail.targetGraphic=thumb;rail.handleRect=thumb.rectTransform;
            thumb.rectTransform.offsetMin=new Vector2(11.5f,0);thumb.rectTransform.offsetMax=new Vector2(-11.5f,0);
            rail.direction=Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar=rail;
        }
        void Details()
        {
            hooks=Area(page,"Hooks",410,321,646,116);
            Line(hooks,323,116,646,.65f);
            Label(hooks,"고리",28,57,56,49,23,"E3CB9F",true);
            remove=Link(hooks,"빼기",Mark.Remove,598,58,96,19,22);
            for(int i=0;i<pinButtons.Length;i++){
                var hit=pinButtons[i]=Ink(hooks,109+i*90,58,78,78,"29180FCE");
                hit.name="고리 "+(i+1);
                var rim=pinRims[i]=Trim(hit.transform,BagTrim.Style.Socket,39,39,78,78,"FFFFFF");
                rim.radius=2;
                pinArt[i]=Ink(hit.transform,39,37,52,67,"FFFFFF");pinArt[i].preserveAspect=true;
                pinTags[i]=Ink(hit.transform,66,66,25,25,"29170E");
                pinNumbers[i]=Label(hit.transform,(i+1).ToString(),66,65,28,29,17,"FFDA98",true);
                Hover(Click(hit),Trim(hit.transform,BagTrim.Style.Pool,39,39,130,128,"FFD989"));
                var node=Ink(page,0,0,46,46,"FFFFFF00");node.name="고리 표시 "+(i+1);
                var box=tagFill[i]=Ink(node.transform,23,23,30,30,"29170EEB");
                box.rectTransform.localEulerAngles=Vector3.forward*45;
                Trim(box.transform,BagTrim.Style.Hairline,15,15,30,30,"FFE6AA");
                tagNumbers[i]=Label(node.transform,(i+1).ToString(),23,22,36,34,18,"FFF0CC",true);
                tagButtons[i]=Click(node);
                Hover(tagButtons[i],Trim(node.transform,BagTrim.Style.Pool,23,23,90,90,"FFD67B"));
            }
            category=Label(page,"",SeatX,74,683,37,21,"F1CA88");
            nameLabel=Label(page,"",SeatX,124,534,75,52,"FFF2D4",true);
            caption=Label(page,"",SeatX,185,713,47,24,"F4E4CD");
            for(int i=0;i<2;i++){
                var line=flourish[i]=Area(page,"Title filigree",SeatX,126,104,32);
                if(i==1)line.localScale=new Vector3(-1,1,1);
                Trim(line,BagTrim.Style.Filament,52,16,104,1.5f,"FFCF7D");
                Gem(line,96,16,15,"D2AE6F");Gem(line,96,16,13,"192035");Gem(line,96,16,9,"E9C07B");
                Gem(line,77,16,8,"172036");Gem(line,77,16,5,"F1CB91");
            }
        }
        void Responses()
        {
            var strip=Area(page,"Responses",SeatX,969,787,90);
            Trim(strip,BagTrim.Style.Pool,393,45,1150,175,"060615E6");
            Line(strip,393,0,787,.88f);Line(strip,393,90,787,.88f);
            foreach(float x in new[]{220.5f,378.5f,572.5f})Ink(strip,x,45,1.4f,23,"E6B2718F");
            reply=Link(strip,"말 걸기",Mark.Say,134,45,173,43);
            replyLabel=reply.GetComponentInChildren<TMP_Text>(true);
            replyIcon=reply.GetComponentInChildren<BagEngraving>(true);
            fold=Link(strip,"펼치기",Mark.Unfold,299.5f,45,158,38);
            foldLabel=fold.GetComponentInChildren<TMP_Text>(true);
            foldIcon=fold.GetComponentInChildren<BagEngraving>(true);
            battle=Link(strip,"전투 반응",Mark.Swords,475.5f,45,194,42);
            battleLabel=battle.GetComponentInChildren<TMP_Text>(true);
            battleRule=Trim(strip,BagTrim.Style.Rule,475.5f,90,199,3,"FFDA86");
            var cap=Ink(strip,656,45,167,74,"FFFFFF00");
            cap.name="수납칸";
            capacityText=Label(cap.transform,"수납칸",72,36,103,50,24,"F4DEBF");
            Engrave(cap.transform,Mark.Chevron,130,37,23);
            capacity=Click(cap);
            Hover(capacity,Trim(cap.transform,BagTrim.Style.Pool,84,42,195,95,"FFCA83"));
        }
        void SaveBar()
        {
            Line(page,410,862,646,.84f);
            var marker=Ink(page,244,938,314,99,"FFFFFF00");marker.name="저장한 가방";
            Engrave(marker.transform,Mark.Bookmark,19,49,35,"ACDECF");
            Label(marker.transform,"저장한 가방",177,26,252,36,20,"E6BF8F",false,TextAlignmentOptions.Left);
            status=Label(marker.transform,"",177,65,252,47,26,"FFEDC9",true,TextAlignmentOptions.Left);
            recall=Click(marker);
            Hover(recall,Trim(marker.transform,BagTrim.Style.Pool,133,54,363,135,"FFBF6D"));
            saveButton=Ink(page,572.5f,938,321,74,"FFFFFF");
            saveButton.name="Save";saveButton.sprite=normal=FindArt("Kit2action.300.74");
            subdued=FindArt("Kit2muted.415.74");
            saveText=Label(saveButton.transform,"무한 모드에 저장",160.5f,36,300,62,25,"FFF0CC",true);
            savedMark=Engrave(saveButton.transform,Mark.Check,108,37,25,"FFDEA0");
            save=Click(saveButton);
            saveButton.gameObject.AddComponent<ButtonSurface>().caption=saveText;
            Hover(save,Trim(saveButton.transform,BagTrim.Style.Pool,160,37,396,86,"FFC35D"));
        }
        RectTransform Screen(string title,string tint,out Button outside)
        {
            var hit=Ink(page,960,540,1920,1080,tint);
            hit.name=title;hit.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups=true;
            outside=Click(hit);
            outside.transition=Selectable.Transition.None;
            outside.navigation=new Navigation{mode=UnityEngine.UI.Navigation.Mode.None};
            return hit.rectTransform;
        }
        void Dialogs()
        {
            var list=Screen("수납 상태","00000000",out closeSizes);
            var pane=Ink(list,1567,756,206,246,"131321FC").transform;
            Trim(pane,BagTrim.Style.Socket,103,123,206,246,"FFFFFF");
            string[] modes={"기본 수납","가방 성장","24칸","25칸"};
            for(int i=0;i<modes.Length;i++){
                var item=Ink(pane,103,39+i*56,185,56,"FFFFFF00");item.name=modes[i];
                sizeLabels[i]=Label(item.transform,modes[i],92,27,150,46,23,"DFC29D");
                Hover(Click(item),Trim(item.transform,BagTrim.Style.Pool,92,35,222,83,"FFCA7C"));
            }
            modeGlow=Trim(pane,BagTrim.Style.Pool,103,39,205,78,"ECAD514A");
            modeGem=Ink(pane,178,39,9,9,"ECC786").rectTransform;modeGem.localEulerAngles=Vector3.forward*45;
            list.gameObject.SetActive(false);
            MakeLeave();
        }
        void MakeLeave()
        {
            var leave=Screen("나가기 확인","04030BAC",out closeLeave);
            var box=Ink(leave,960,540,806,398,"FFFAF5");
            box.raycastTarget=true;
            // Leave the centre strip open between the two 300 px borders at 120 reference PPU.
            PanelOrnaments.Slice(box,"Exit",.54f);
            box.gameObject.AddComponent<OrnamentedFrame>().centerPixels=new Vector2(206,0);
            Trim(box.transform,BagTrim.Style.Pool,403,143,615,228,"49396544");
            PanelOrnaments.Wings(box.transform,403,229,184,8,"E7B47392");
            Ink(box.transform,403,229,6,6,"EFC989").rectTransform.localEulerAngles=Vector3.forward*45;
            Label(box.transform,"변경한 내용이 있어.",403,116,620,78,37,"FFF0D5",true);
            Label(box.transform,"지금 돌아가면 저장하지 않은 꾸미기가 사라져.",403,183,675,62,24,"ECDCCE");
            Button Command(string words,float x,Sprite face){
                var hit=Ink(box.transform,x,285,300,74,"FFFFFF");hit.name=words;hit.sprite=face;
                var caption=Label(hit.transform,words,150,36,277,54,23,"FFF0CA");
                var btn=Click(hit);Hover(btn,Trim(hit.transform,BagTrim.Style.Pool,150,36,418,103,"FFB855"));
                hit.gameObject.AddComponent<ButtonSurface>().caption=caption;
                return btn;
            }
            discard=Command("저장하지 않고 나가기",245,FindArt("Kit2secondary.278.74"));
            stay=Command("계속 꾸미기",561,normal);
            leave.gameObject.SetActive(false);
        }
    }
}
#endif
