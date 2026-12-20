using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 한 회차에서 여러 화면이 같은 원화와 표정 프레임을 공유한다.
    internal sealed class StoryLeather : IDisposable
    {
        [Serializable] internal sealed class Piece
        {
            public string label;
            public float x,y,w,h;
            public int ox,oy,tw,th;
            [NonSerialized] public Sprite sprite;
        }

        [Serializable] sealed class Sheet
        {
            public BagFace.Contour eye;
            public Piece[] pieces;
        }

        readonly Dictionary<string,Piece> parts = new();
        internal readonly Sprite[] lids = new Sprite[17], jaws = new Sprite[15];
        internal readonly BagFace.Contour contour;
        internal readonly Material irisTone,hide;
        internal readonly bool sewn;
        readonly bool matchSocket;
        Material socket;
        internal Piece this[string id] => parts[id];

        internal StoryLeather(string key)
        {
            matchSocket=key is "bread1" or "bread" or "release1" or "release";
            sewn=key=="release";
            string path = "GameLab/Story/Leather/" + (sewn?"bread1":key);
            if(sewn){
                var tint=Resources.Load<Shader>("GameLab/Story/VowHide");
                if(tint && tint.isSupported)
                    hide=new Material(tint){name="Vow Leather",hideFlags=HideFlags.HideAndDontSave};
            }
            var source = Resources.Load<Texture2D>(path);
            var sheet = JsonUtility.FromJson<Sheet>(Resources.Load<TextAsset>(path+"Map").text);
            contour = sheet.eye;
            float tone=key switch{"release1"=>-.27f,"hunger1"=>.28f,"hunger"=>1f,_=>0f};
            if(tone!=0){
                var shader=Resources.Load<Shader>("GameLab/Story/StoryIris");
                if(shader && shader.isSupported){
                    irisTone=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
                    irisTone.SetFloat("_Tone",tone);
                }
            }
            foreach(var p in sheet.pieces)
            {
                // 변형 시트의 홍채에는 윗눈꺼풀까지 그려져 있다. 움직이는 눈알은 기본 프리팹에서 가져온다.
                if(p.label=="iris"){parts.Add(p.label,p);continue;}
                var rect = new Rect(p.ox,source.height-p.oy-p.th,p.tw,p.th);
                p.sprite = Sprite.Create(source,rect,Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
                p.sprite.name = key + "." + p.label;
                parts.Add(p.label,p);
            }
            for(int i=0;i<lids.Length;i++) lids[i]=parts["lid"+i].sprite;
            for(int i=0;i<jaws.Length;i++) jaws[i]=parts["jaw"+i].sprite;
        }

        // 덮개 원화에서 눈동자를 지운 자리에 직선 경계가 있다. 기존 눈 바탕을
        // 변형된 눈꼬리에 맞추고, 홍채와 눈꺼풀은 계속 같은 리그가 움직인다.
        internal Material Socket(Sprite bed,BagFace.Contour source)
        {
            if(!matchSocket || !bed || source==null || source.span<=0)return null;
            if(socket)return socket;
            var shader=Resources.Load<Shader>("GameLab/Story/StorySocket");
            if(!shader || !shader.isSupported)return null;
            socket=new Material(shader){name="Story Eye Bed",hideFlags=HideFlags.HideAndDontSave};
            socket.SetVector("_Window",new Vector4(contour.left,contour.span,source.left,source.span));
            socket.SetVector("_Frame",UnityEngine.Sprites.DataUtility.GetOuterUV(bed));
            var bounds=new Vector4[17];
            for(int i=0;i<bounds.Length;i++){
                int src=Mathf.RoundToInt((source.top.Length-1)*(i/16f));
                int dst=Mathf.RoundToInt((contour.top.Length-1)*(i/16f));
                bounds[i]=new Vector4(contour.top[dst],contour.bottom[dst],source.top[src],source.bottom[src]);
            }
            socket.SetVectorArray("_Contour",bounds);
            return socket;
        }

        public void Dispose()
        {
            if(socket)UnityEngine.Object.Destroy(socket);
            if(hide)UnityEngine.Object.Destroy(hide);
            foreach(var p in parts.Values) if(p.sprite) UnityEngine.Object.Destroy(p.sprite);
            parts.Clear();
            if(irisTone)UnityEngine.Object.Destroy(irisTone);
        }
    }

    public sealed partial class TalkingBag
    {
        // 상점/재련/전투에서 각자 가진 프리팹의 초기 배치를 보존한다.
        sealed class Original
        {
            internal readonly BagFace.Contour contour;
            internal readonly Sprite[] lids,jaws;
            internal readonly Material irisMaterial,bedMaterial;
            readonly List<(Image image,Sprite sprite,Vector2 size,Vector2 pos,Vector2 pivot,bool enabled,Material material)> saved=new();
            internal Original(TalkingBag bag)
            {
                contour=bag.face.eye;
                irisMaterial=bag.face.iris.material;
                bedMaterial=bag.face.bed.material;
                lids=bag.face.lids;
                jaws=bag.face.mouth;
                foreach(var im in bag.rig.GetComponentsInChildren<Image>(true))
                {
                    var r=im.rectTransform;
                    saved.Add((im,im.sprite,r.sizeDelta,r.anchoredPosition,r.pivot,im.enabled,im.material));
                }
            }
            internal void Restore(BagFace face)
            {
                foreach(var v in saved)
                {
                    var r=v.image.rectTransform;
                    v.image.enabled=v.enabled;
                    v.image.material=v.material;
                    v.image.sprite=v.sprite;
                    r.sizeDelta=v.size;
                    r.pivot=v.pivot;
                    r.anchoredPosition=v.pos;
                }
                face.iris.material=irisMaterial;
                face.bed.material=bedMaterial;
                face.eye=contour;
                face.lids=lids;
                face.mouth=jaws;
            }
        }

        Original original;
        StoryLeather worn;

        internal void Wear(StoryLeather next)
        {
            if(worn==next || leather==null)return;
            EndReflection();
            leather.Reset();
            original??=new Original(this);
            if(worn!=null)original.Restore(face);
            worn=next;
            if(next!=null)
            {
                // 한 장에서 이어지는 덮개, 주름, 밑단을 기존 가죽 변형기에 다시 물린다.
                foreach(var im in rig.GetComponentsInChildren<Image>(true)) im.enabled=false;
                void Place(Image img,string label,float top=0)
                {
                    var p=next[label];
                    var r=img.rectTransform;
                    img.enabled=true;
                    img.sprite=p.sprite;
                    if(next.hide && label!="medal" && label!="key")img.material=next.hide;
                    r.sizeDelta=new Vector2(p.w,p.h);
                    r.anchoredPosition=new Vector2(p.x+p.w*r.pivot.x,top-p.y-p.h*(1-r.pivot.y));
                }
                Place(face.transform.Find("bag-face").GetComponent<Image>(),"flap");
                Place(body.Find("wall-center").GetComponent<Image>(),"wall",246f);
                Place(footer.Find("clasp").GetComponent<Image>(),"foot",585.6f);
                Place(joints[7].GetComponent<Image>(),"medal");
                Place(joints[4].GetComponent<Image>(),"key");

                face.eye=next.contour;
                face.lids=next.lids;
                face.mouth=next.jaws;
                var eye=next["lid0"];
                var bed=face.bed.rectTransform;
                bed.sizeDelta=new Vector2(eye.w,eye.h);
                bed.anchoredPosition=new Vector2(eye.x+eye.w*.5f,-eye.y-eye.h*.5f);
                var cover=next.Socket(face.bed.sprite,original.contour);
                if(cover){
                    face.bed.material=cover;
                    face.bed.enabled=true;
                }
                face.lid.enabled=face.iris.enabled=true;
                if(next.hide)face.lid.material=next.hide;
                face.lid.rectTransform.sizeDelta=bed.sizeDelta;
                face.lid.rectTransform.anchoredPosition=new Vector2(eye.w,-eye.h)*.5f;
                face.iris.material=next.irisTone?next.irisTone:original.irisMaterial;
                float diameter=Mathf.Min(next["iris"].w,next["iris"].h);
                face.iris.rectTransform.sizeDelta=Vector2.one*diameter;
                Place(face.jaw,"jaw0");
            }
            leather=new BagDeformation(this);
            leather.SetFold(FoldTravel-body.rect.height);
            FitSeam();
            face.ShowMeal(face.Pose,Stitched?0:face.Pose.mouth);
            ApplyPose(root && root.reduceMotion);
        }
    }
}
