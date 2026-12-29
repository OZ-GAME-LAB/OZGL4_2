using UnityEditor;
using UnityEngine;

namespace GameLab.UI
{
    // Only the Play instance is changed. No overrides are recorded on PF_Title or the active scene.
    public static class TitleVistaPreview
    {
        const string Menu = "GameLab/UI/타이틀 시안/";
        const string Folder = "Assets/05.Art/UI/Title/Vistas/";

        static UiBackdrop previewEdge;

        [MenuItem(Menu + "호숫가",false,100)] static void Lake() => Select("Lakeside");
        [MenuItem(Menu + "달샘",false,101)] static void Spring() => Select("Moonwell");
        [MenuItem(Menu + "호숫가 정지 화면",false,102)] static void Still() => Select(null);

        [MenuItem(Menu + "호숫가",true)]
        [MenuItem(Menu + "달샘",true)]
        [MenuItem(Menu + "호숫가 정지 화면",true)]
        static bool Available() => EditorApplication.isPlaying && FindRoad();

        static UnityEngine.UI.RawImage FindRoad()
        {
            var title = Object.FindFirstObjectByType<TitleMenu>();
            if (!title) return null;
            var image = title.transform.Find("Trail/background_scene_0/Horizon/Road");
            return image && image.gameObject.activeInHierarchy ? image.GetComponent<UnityEngine.UI.RawImage>() : null;
        }

        static void Select(string design)
        {
            if (!EditorApplication.isPlaying) return;
            var road = FindRoad();
            if (!road) return;
            var vista = road.GetComponent<TitleVista>();
            var embers = road.transform.parent.parent.Find("Embers");
            if (design == null)
            {
                if (vista) vista.Show(null);
                if (embers) embers.gameObject.SetActive(false);
                if (previewEdge && previewEdge.gameObject == road.gameObject) previewEdge.enabled = false;
                return;
            }
            var source = AssetDatabase.LoadAssetAtPath<Material>(Folder + design + ".mat");
            if (!source || !source.shader || !source.shader.isSupported)
            {
                Debug.LogError("타이틀 배경 머티리얼을 확인하세요. " + design);
                return;
            }
            if (!vista) vista = road.gameObject.AddComponent<TitleVista>();
            vista.Show(source);
            if (embers) embers.gameObject.SetActive(design == "Moonwell");
            // The inactive title frame already defines how the room extends beyond 16:9.
            // Only attach the missing modifier on the live Road and leave authored effects alone.
            if (!road.TryGetComponent<UiBackdrop>(out _))
            {
                var title = road.GetComponentInParent<TitleMenu>();
                var frame = title.transform.Find("Trail/room_journey_0/Frame");
                if (frame && frame.TryGetComponent<UiBackdrop>(out var edge) && edge.edgeFade)
                {
                    previewEdge = road.gameObject.AddComponent<UiBackdrop>();
                    previewEdge.edgeFade = edge.edgeFade;
                    road.SetAllDirty();
                }
            }
            if (previewEdge && previewEdge.gameObject == road.gameObject) previewEdge.enabled = true;
        }
    }
}
