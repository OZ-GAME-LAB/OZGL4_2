#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

namespace GameLab.UI
{
    internal sealed partial class BagRoom
    {
        internal static void BakeAwardView()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new System.InvalidOperationException();
            const string file = Textures + "BagAward.prefab";
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var obj = new GameObject("BagAward", typeof(RectTransform), typeof(CanvasGroup), typeof(Image), typeof(Button));
                SceneManager.MoveGameObjectToScene(obj,scene);
                obj.SetActive(false);
                var rect = (RectTransform)obj.transform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                obj.GetComponent<Image>().color = Color.black;
                var view = obj.AddComponent<BagAwardView>();
                view.advance = obj.GetComponent<Button>();
                view.advance.targetGraphic = obj.GetComponent<Image>();
                view.advance.transition = Selectable.Transition.None;
                view.player = obj.AddComponent<VideoPlayer>();
                view.player.playOnAwake = false;
                view.player.waitForFirstFrame = true;
                view.player.renderMode = VideoRenderMode.APIOnly;
                view.player.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
                view.player.audioOutputMode = VideoAudioOutputMode.AudioSource;
                view.player.controlledAudioTrackCount = 1;
                view.sound = obj.AddComponent<AudioSource>();
                view.sound.playOnAwake = false;
                view.player.SetTargetAudioSource(0,view.sound);

                var page = view.page = Area(rect,"Award",0,0,1920,1080);
                page.anchorMin = page.anchorMax = Vector2.one*.5f;
                view.picture = Area(page,"Film",960,540,1920,1080).gameObject.AddComponent<RawImage>();
                view.picture.raycastTarget = false;
                var room = Required<BagRoom>(PrefabPath);
                var ribbon = Area(page,"Charms",446,661,514,50);
                view.heading = ribbon.gameObject.AddComponent<CanvasGroup>();
                room.Label(ribbon,"함께 얻은 장식",257,25,246,48,24,"E0BB81");
                foreach (int side in new[]{-1,1})
                {
                    var line = Trim(ribbon,BagTrim.Style.Filament,257+side*183,25,134,1.5f,"BF9357");
                    line.rectTransform.localScale = new Vector3(-side,1,1);
                    Gem(ribbon,257+side*111,25,7,"D6AF75");
                }
                for(int i=0;i<view.medals.Length;i++)
                {
                    var card = Area(page,"Charm "+(i+1),446+(i-1)*259,783,256,260);
                    view.medals[i] = card.gameObject.AddComponent<CanvasGroup>();
                    Trim(card,BagTrim.Style.Pool,128,130,224,206,"B6803E38");
                    Trim(card,BagTrim.Style.Socket,128,130,118,118,"FFFFFF").radius = 2;
                    view.icons[i] = Ink(card,128,130,88,102,"FFFFFF");
                    view.icons[i].preserveAspect = true;
                    view.names[i] = room.Label(card,"",128,229,254,50,27,"FFF1D3");
                }
                view.prompt = room.Label(page,"확인",960,1008,420,52,25,"F6DCAC");
                Trim(page,BagTrim.Style.Filament,832,1010,119,1.5f,"DAAB74");
                Trim(page,BagTrim.Style.Filament,1088,1010,119,1.5f,"DAAB74").rectTransform.localScale = new Vector3(-1,1,1);
                var saved = PrefabUtility.SaveAsPrefabAsset(obj,file,out bool ok);
                if (!ok || !saved || !saved.GetComponent<BagAwardView>())
                    throw new System.InvalidOperationException(file);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
#endif
