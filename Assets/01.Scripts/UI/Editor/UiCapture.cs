using UnityEngine;

namespace GameLab.UI
{
    public static class UiCapture
    {
        public static void Capture(UiRoot root, int width,int height,string file)
        {
            var canvas=root.GetComponent<Canvas>();
            var reference=root.GetComponent<UnityEngine.UI.CanvasScaler>().referenceResolution;
            var cameras=Object.FindObjectsByType<Camera>(FindObjectsSortMode.None);
            Camera cam=System.Array.Find(cameras,c=>c.enabled && c.gameObject.scene==root.gameObject.scene);
            var rt=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32);
            var size=cam.orthographicSize;var scale=canvas.scaleFactor;
            var previous=RenderTexture.active;
            var original=cam.targetTexture;
            var mode=canvas.renderMode;var wc=canvas.worldCamera;var distance=canvas.planeDistance;
            var copy=new Texture2D(width,height,TextureFormat.RGB24,false);
            try{
                cam.targetTexture=rt;canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=cam;
                canvas.planeDistance=1;
                cam.orthographicSize=PreviewArena.CameraSize((float)width/height);
                canvas.scaleFactor=Mathf.Min(width/reference.x,height/reference.y);
                Canvas.ForceUpdateCanvases();
                var hud=root.GetComponentInChildren<BattleHud>();
                if(hud)hud.ProjectAll();
                Canvas.ForceUpdateCanvases();
                cam.Render();
                RenderTexture.active=rt;
                copy.ReadPixels(new Rect(0,0,width,height),0,0);
                System.IO.File.WriteAllBytes(file,copy.EncodeToPNG());
            }finally{
                RenderTexture.active=previous;canvas.worldCamera=wc;canvas.planeDistance=distance;canvas.renderMode=mode;
                cam.orthographicSize=size;canvas.scaleFactor=scale;
                cam.targetTexture=original;RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(copy);
                Canvas.ForceUpdateCanvases();
                var hud=root.GetComponentInChildren<BattleHud>();
                if(hud)hud.ProjectAll();
            }
        }
    }
}
