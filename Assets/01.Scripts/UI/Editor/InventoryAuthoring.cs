using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object = UnityEngine.Object;

namespace GameLab.UI
{
    // The checked-in prefabs and library are the single source for the showcase.
    public static class InventoryAuthoring
    {
        public const string PanelPath="Assets/02.Prefabs/UI/99_Showcase/PF_InventoryDesk.prefab";
        const string ItemPath="Assets/02.Prefabs/UI/99_Showcase/PF_InventoryItem.prefab";
        public const string LibraryPath="Assets/03.Data/UI/Showcase/InventoryLibrary.asset";
        const string Art="Assets/05.Art/UI/Inventory2D/";
        static RectTransform Box(Transform parent,string name,float x,float y,float w,float h)
        {
            var t=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            t.SetParent(parent,false);
            t.gameObject.layer=LayerMask.NameToLayer("UI");
            UiWidget.Place(t,new Rect(x,y,w,h));
            return t;
        }
        public static void AddRadiance(Image icon)
        {
            if(icon.GetComponentInChildren<InventoryRadiance>(true))return;
            var light=Box(icon.transform,"Enhancement",0,0,1,1);
            light.anchorMin=Vector2.zero;
            light.anchorMax=Vector2.one;
            light.offsetMin=light.offsetMax=Vector2.zero;
            light.gameObject.AddComponent<InventoryRadiance>().raycastTarget=false;
            light.gameObject.SetActive(false);
        }

        public static void ConfigureMat(Image mat)
        {
            mat.type=Image.Type.Sliced;
            mat.pixelsPerUnitMultiplier=mat.sprite.rect.height/mat.rectTransform.rect.height;
            // Keep the fasteners on all four sides round when the sorting area changes size.
            var trim=mat.GetComponent<OrnamentedFrame>();
            if(!trim)trim=mat.gameObject.AddComponent<OrnamentedFrame>();
            trim.centerPixels=new Vector2(88,164);
        }

        public static void ConfigureLinks(InventoryDesk desk)
        {
            const string path=Art+"InventoryLinks.mat";
            var shader=AssetDatabase.LoadAssetAtPath<Shader>(Art+"InventoryLinks.shader");
            if(!shader || ShaderUtil.ShaderHasError(shader))throw new Exception("Inventory link shader");
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!material){
                material=new Material(shader);
                AssetDatabase.CreateAsset(material,path);
            }
            if(!desk.links)
                desk.links=Box(desk.transform,"Link light",0,0,1,1).gameObject.AddComponent<InventoryLinks>();
            if(!desk.links.TryGetComponent<CanvasRenderer>(out _))
                desk.links.gameObject.AddComponent<CanvasRenderer>();
            var rect=desk.links.rectTransform;
            rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;
            rect.offsetMin=rect.offsetMax=Vector2.zero;
            desk.links.material=material;
            desk.links.raycastTarget=false;
            desk.links.enabled=false;
        }

        public static void ConfigureLining(Image frame,InventoryLibrary library)
        {
            frame.sprite=library.neutral;
            frame.material=AssetDatabase.LoadAssetAtPath<Material>(Art+"InventoryPocket.mat");
            if(!frame.GetComponent<InventoryLining>())frame.gameObject.AddComponent<InventoryLining>();
        }

        static void SetItemPrefab(UiShowcase show)
        {
            var grid=show.panels.First(p=>p.screenId=="bag").bag.grid;
            var prefab=AssetDatabase.LoadAssetAtPath<BagItemView>(ItemPath);
            if (!prefab) throw new FileNotFoundException(ItemPath);
            using var so=new SerializedObject(grid);
            so.FindProperty("itemPrefab").objectReferenceValue=prefab;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // 모델링 입력용. 라이브러리의 정면 스프라이트를 원본 픽셀 그대로 개별 파일로 내보낸다.
        public static void ExportSprites()
        {
            var output=Environment.GetEnvironmentVariable("GAMELAB_INVENTORY_OUTPUT");
            if(!Application.isBatchMode || string.IsNullOrEmpty(output))throw new InvalidOperationException();
            var library=AssetDatabase.LoadAssetAtPath<InventoryLibrary>(LibraryPath);
            Directory.CreateDirectory(output);
            foreach(var entry in library.entries){
                var data=entry.item.Data;
                if(data.category!=ItemCategory.Consumable && (int)data.tier!=0)continue;
                var sprite=entry.sprite;
                var rect=sprite.rect;
                var file=Path.Combine(output,data.id+".png");
                if(File.Exists(file))throw new IOException(file);
                var sheet=new Texture2D(2,2,TextureFormat.RGBA32,false);
                var texture=new Texture2D((int)rect.width,(int)rect.height,TextureFormat.RGBA32,false);
                try {
                    if(!sheet.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite.texture))))throw new IOException(sprite.name);
                    texture.SetPixels(sheet.GetPixels((int)rect.x,(int)rect.y,texture.width,texture.height));
                    texture.Apply();
                    File.WriteAllBytes(file,texture.EncodeToPNG());
                    Debug.Log("INVENTORY_SPRITE "+data.id+" "+data.displayName);
                } finally { Object.DestroyImmediate(sheet);Object.DestroyImmediate(texture); }
            }
        }

        public static void ConfigureTestBag(UiShowcase show)
        {
            if(show.gameObject.scene.path!=UiValidation.Path)throw new InvalidOperationException();
            var bag=new SerializedObject(show.testBag);
            bag.FindProperty("maxWidth").intValue=InventoryDesk.MaxSide;
            bag.FindProperty("maxHeight").intValue=InventoryDesk.MaxSide;
            int start=bag.FindProperty("startWidth").intValue*bag.FindProperty("startHeight").intValue;
            int step=bag.FindProperty("cellsPerLevel").intValue;
            bag.ApplyModifiedProperties();
            var level=new SerializedObject(show.testLevel);
            level.FindProperty("maxLevel").intValue=level.FindProperty("startLevel").intValue+
                (InventoryDesk.MaxSide*InventoryDesk.MaxSide-start)/step;
            level.ApplyModifiedProperties();
        }

        public static void Install()
        {
            if(!Application.isBatchMode)throw new InvalidOperationException("Batch only");
            var scene=EditorSceneManager.OpenScene(UiValidation.Path);
            var show=Object.FindFirstObjectByType<UiShowcase>();
            if(scene.path!=UiValidation.Path||!show||show.gameObject.scene!=scene)throw new InvalidOperationException();
            var lib=AssetDatabase.LoadAssetAtPath<InventoryLibrary>(LibraryPath);
            if (!lib) throw new FileNotFoundException(LibraryPath);
            var prefab = AssetDatabase.LoadAssetAtPath<InventoryDesk>(PanelPath);
            if (!prefab || prefab.library != lib || !prefab.viewport || !prefab.landing ||
                !prefab.discardPrompt || !prefab.promptOverflow || prefab.promptIcons == null ||
                prefab.promptIcons.Length != 5 || prefab.promptIcons.Any(icon => !icon))
                throw new InvalidOperationException("Incomplete inventory prefab: " + PanelPath);
            if(!show.inventory){
                var view=(GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject,show.panels.First(p=>p.screenId=="bag").transform);
                UiWidget.Place((RectTransform)view.transform,new Rect(644,110,868,700));
                view.SetActive(false);
                show.inventory=view.GetComponent<InventoryDesk>();
                var player=new GameObject("Inventory Test Player");
                show.testLevel=player.AddComponent<PlayerLevel>();
                show.testBag=player.AddComponent<PlayerBag>();
                show.startInInventory=false;
                show.loopOnPlay=true;
                EditorUtility.SetDirty(show);
            }
            ConfigureTestBag(show);
            SetItemPrefab(show);
            if(!EditorSceneManager.SaveScene(scene,UiValidation.Path))throw new IOException("Scene save failed");
            Debug.Log("INVENTORY_INSTALLED "+lib.entries.Length);
        }
    }
}
