#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine.SceneManagement;
using OZGL4.Monsters.Knights;

// 빌드용 씬 사본에만 참조를 직렬화한다.
internal sealed class KnightBuildLink : IProcessSceneWithReport
{
    public int callbackOrder => 0;
    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (report == null) return;
        foreach (var root in scene.GetRootGameObjects())
        foreach (var demo in root.GetComponentsInChildren<BattleDemo>(true))
        {
            if (demo.Knights) continue;
            var catalog = AssetDatabase.LoadAssetAtPath<KnightCatalog>(BattleDemo.KnightCatalogPath);
            if (!catalog) throw new BuildFailedException("기사 카탈로그 누락");
            var binding = new SerializedObject(demo);
            binding.FindProperty("knightCatalog").objectReferenceValue = catalog;
            binding.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
#endif
