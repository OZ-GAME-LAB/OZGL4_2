using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using System.Linq;
namespace GameLab.UI
{
    public static class UiValidation
    {
        public const string Path="Assets/00.Scenes/Test/etc/DEV_UIManagement.unity";
        public static int Inspect(List<string> errors)
        {
            var guids=AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/02.Prefabs/UI"});
            var seen=new HashSet<string>();
            foreach(var guid in guids){
                var path=AssetDatabase.GUIDToAssetPath(guid);
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if(!prefab){errors.Add(path);continue;}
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
                foreach(var c in prefab.GetComponentsInChildren<UiControl>(true))
                    if(!c.frame||!c.visual||!c.button||!c.label||!c.style)errors.Add(path+" 버튼 "+c.name);
                foreach(var panel in prefab.GetComponentsInChildren<UiPanel>(true))
                    if(panel.widgets.Any(w=>!w.anchor||!w.graphic||w.texts.Any(t=>!t)))errors.Add(path+" 표시 요소");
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
