using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using System.Linq;
namespace GameLab.UI
{
    public static class UiValidation
    {
        public const string Path="Assets/00.Scenes/Test/jeonchanwoo/DEV_UIManagement.unity";
        static readonly Vector2 FullHD=new Vector2(1920,1080);
        static bool DesignLayer(RectTransform layer)=>layer && layer.rect.size==FullHD &&
            layer.anchoredPosition==Vector2.zero && layer.localScale==Vector3.one;
        static bool FullViewport(RectTransform layer)=>layer && layer.anchorMin==Vector2.zero &&
            layer.anchorMax==Vector2.one && layer.offsetMin==Vector2.zero && layer.offsetMax==Vector2.zero;
        public static int Inspect(List<string> errors)
        {
            var guids=AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/02.Prefabs/UI"});
            var seen=new HashSet<string>();
            var shared=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02.Prefabs/UI/01_Common/PF_ItemCard.prefab")?.GetComponent<BattleItemTip>();
            if(!shared) errors.Add("공용 아이템 카드 원본 누락");
            foreach(var guid in guids){
                var path=AssetDatabase.GUIDToAssetPath(guid);
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if(!prefab){errors.Add(path);continue;}
                foreach(var desk in prefab.GetComponentsInChildren<InventoryDesk>(true)){
                    if(!desk.landing || !desk.landing.TryGetComponent<CanvasRenderer>(out _))
                        errors.Add(path+" 전리품 착지 효과와 렌더러 연결 확인");
                }
                foreach(var tip in prefab.GetComponentsInChildren<ItemTooltip>(true)){
                    using var serialized=new SerializedObject(tip);
                    var card=serialized.FindProperty("card").objectReferenceValue as BattleItemTip;
                    if(!tip.panel || !card || !card.transform.IsChildOf(tip.panel) ||
                        PrefabUtility.GetCorrespondingObjectFromOriginalSource(card)!=shared)
                        errors.Add(path+" 아이템 툴팁 원본 참조");
                }
                foreach(var hud in prefab.GetComponentsInChildren<BattleHud>(true)){
                    using var fields=new SerializedObject(hud);
                    var band=hud.traveller ? hud.traveller.GetComponentInChildren<BattleRibbon>(true) : null;
                    if(!band || band.raycastTarget || band.transform.parent!=hud.traveller ||
                        !hud.lifeTrail || hud.lifeTrail.childCount!=2 ||
                        hud.lifeTrail.GetComponent<UnityEngine.UI.Graphic>().color.a<1)
                        errors.Add(path+" 모험가 체력바와 배경 연결 확인");
                    if(hud.panel && hud.panel.screenId=="battle"){
                        var card=fields.FindProperty("itemTip").objectReferenceValue as BattleItemTip;
                        if(!card || !card.transform.IsChildOf(hud.transform) ||
                            PrefabUtility.GetCorrespondingObjectFromOriginalSource(card)!=shared)
                            errors.Add(path+" 전투 아이템 카드 원본 참조");
                    }
                    var cue=hud.itemCue;
                    if(!cue || !cue.remnant || cue.bag!=hud.panel.bag || cue.raycastTarget || cue.remnant.raycastTarget)
                        errors.Add(path+" 전투 아이템 연출 참조 또는 입력 차단");
                    else if(!cue.steel || !cue.brace || !cue.arcane || !cue.elixir)
                        errors.Add(path+" 전투 아이템 사용음 누락");
                }
                foreach(var face in prefab.GetComponentsInChildren<BagFace>(true)){
                    var motion=face.timing;
                    if(!motion || !motion.idleVoice || !motion.emptyVoice || !motion.hurtVoice || !motion.strapVoice || !motion.blink)
                        errors.Add(path+" 가방 반응음 누락");
                    foreach(var part in new[]{face.lid,face.iris,face.jaw}){
                        if(!part || !part.TryGetComponent<BagExpressionMesh>(out var mesh) || !mesh.enabled || mesh.Face!=face)
                            errors.Add(path+" 눈·지퍼 표정 연결 누락");
                    }
                }
                if(prefab.TryGetComponent<UiRoot>(out var root)){
                    var scaler=root.GetComponent<UnityEngine.UI.CanvasScaler>();
                    if(!scaler || scaler.uiScaleMode!=UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize ||
                       scaler.screenMatchMode!=UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand ||
                       scaler.referenceResolution!=FullHD ||
                       !Mathf.Approximately(scaler.referencePixelsPerUnit,120f) ||
                       !DesignLayer(root.screens) || !DesignLayer(root.tooltipLayer) || !DesignLayer(root.dragLayer) ||
                       !FullViewport(root.popupLayer) || !FullViewport(root.transitions))
                        errors.Add(path+" 캔버스와 기준 화면 크기 불일치");
                }
                foreach(var t in prefab.GetComponentsInChildren<Transform>(true)){
                    if(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)>0)errors.Add(path+" / "+t.name);
                    if(!PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)||prefab==t.gameObject)continue;
                    if(!PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject))errors.Add(path+" 원본 유실 "+t.name);
                    var mods=PrefabUtility.GetPropertyModifications(t.gameObject);
                    if(mods==null)continue;
                    seen.Clear();
                    foreach(var m in mods){
                        if(!m.target||!seen.Add(m.target.GetInstanceID()+m.propertyPath))errors.Add(path+" 중복 또는 유실 "+t.name+" / "+m.propertyPath);
                        if(t.name=="PF_TalkingBag"&&m.target.name!=t.name)errors.Add(path+" 가방 내부 덮어쓰기 "+m.propertyPath);
                    }
                }
                foreach (var finish in prefab.GetComponentsInChildren<ButtonFinish>(true))
                {
                    if (!finish.palette || (!finish.frame && !finish.trim) ||
                        (finish.trim && finish.trim.raycastTarget))
                        errors.Add(path + " 버튼 연결 " + finish.name);
                }
                if (root && (!root.TryGetComponent<KeyboardFocus>(out var focus) || !focus.marker ||
                    focus.marker.GetComponentsInChildren<UnityEngine.UI.Graphic>(true).Any(g => g.raycastTarget)))
                    errors.Add(path + " 키보드 포커스");
                foreach(var c in prefab.GetComponentsInChildren<UiControl>(true))
                    if(!c.frame||!c.visual||!c.button||!c.label||!c.style)errors.Add(path+" 버튼 "+c.name);
                foreach(var panel in prefab.GetComponentsInChildren<UiPanel>(true)){
                    if(((RectTransform)panel.transform).sizeDelta!=FullHD)
                        errors.Add(path+" 화면 크기가 1920×1080과 다름");
                    if(panel.widgets.Any(w=>!w.anchor||!w.graphic||w.texts.Any(t=>!t)))errors.Add(path+" 표시 요소");
                }
                foreach(var obj in prefab.GetComponentsInChildren<MonoBehaviour>(true)){
                    if(!obj)continue;
                    var properties=new SerializedObject(obj);
                    var it=properties.GetIterator();
                    while(it.Next(true)){
                        if(it.propertyType==SerializedPropertyType.ObjectReference&&!it.objectReferenceValue&&it.objectReferenceInstanceIDValue!=0)
                            errors.Add(path+" 누락 "+obj.name+" / "+it.propertyPath);
                    }
                    properties.Dispose();
                }
            }
            if(shared){
                using var serialized=new SerializedObject(shared);
                var pair=serialized.FindProperty("firstPair");
                if(pair.arraySize!=2 || !pair.GetArrayElementAtIndex(0).objectReferenceValue ||
                    !pair.GetArrayElementAtIndex(1).objectReferenceValue) errors.Add("공용 카드 하단 문구 참조");
            }
            var scene=UnityEngine.SceneManagement.SceneManager.GetSceneByPath(Path);
            if(scene.isLoaded){
                foreach(var ui in scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<UiShowcase>(true))){
                    if(!ui.display) continue;
                    var sample=ui.display.GetComponentInChildren<ItemTooltip>(true);
                    if(!sample) { errors.Add("관리 씬 아이템 툴팁 예시 누락"); continue; }
                    using var properties=new SerializedObject(sample);
                    if(!ui.inventory || !properties.FindProperty("sampleItem").objectReferenceValue ||
                        properties.FindProperty("sampleLibrary").objectReferenceValue!=ui.inventory.library ||
                        PrefabUtility.GetPropertyModifications(sample.gameObject)?.Any(m=>!m.target)==true)
                        errors.Add("관리 씬 툴팁 예시의 아이템과 프리팹 연결 확인");
                }
            }
            foreach(var dep in AssetDatabase.GetDependencies(Path,true))
                if(dep.StartsWith("Assets/ThirdParty/"))errors.Add("공급사 의존성 "+dep);
            return guids.Length;
        }
        [MenuItem("GameLab/UI/참조 검사")]
        public static void Run(){
            var errors=new List<string>();int count=Inspect(errors);
            if(errors.Count>0)Debug.LogError(string.Join("\n",errors.Distinct()));
            else Debug.Log($"UI 프리팹 {count}개 검사 통과");
        }
    }
}
