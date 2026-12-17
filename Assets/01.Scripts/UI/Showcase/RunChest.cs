using System;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    [RequireComponent(typeof(RawImage))]
    public sealed class RunChest : MonoBehaviour
    {
        [Serializable]
        public sealed class Art
        {
            public GameObject model;
            public AnimationClip hinge;
            public Material cover;
        }
        public Art[] grades;
        public Material metal;
        public Image contact,lightPool;
        public Button skip;
        RawImage image;
        Art art;
        GameObject instance;
        MeshFilter[] parts;
        Material[][] surfaces;
        int grade;
        Vector2 center;
        float yaw,size;

        internal void Prepare(int tier,Vector2 position,float scale)
        {
            grade=Mathf.Clamp(tier,1,grades.Length)-1;
            art=grades[grade];
            center=position;
            size=scale;
            yaw=180+Mathf.Lerp(33,-33,Mathf.InverseLerp(-345,345,center.x));
            if(Mathf.Abs(center.x)<15)yaw=192;
            image=GetComponent<RawImage>();
            image.enabled=false;
            contact.enabled=false;
            lightPool.color=Color.clear;
            image.rectTransform.anchoredPosition=center;
            transform.localScale=Vector3.one*scale;
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            instance=Instantiate(art.model);
            instance.SetActive(false);
            parts=instance.GetComponentsInChildren<MeshFilter>(true);
            surfaces=Array.ConvertAll(parts,f=>f.GetComponent<MeshRenderer>().sharedMaterials);
        }

        static Vector4 Finish(string id,int tier)=>id switch {
            "Velvet"=>tier==1?new Vector4(.014f,.048f,.065f,.025f):new Vector4(.10f,.014f,.010f,.02f),
            "Seam"=>new Vector4(.031f,.010f,.006f,.04f),
            "Edge" when tier==1=>new Vector4(.52f,.57f,.59f,.61f),
            "Edge" when tier==0=>new Vector4(.36f,.147f,.04f,.48f),
            "Shade"=>new Vector4(.52f,.18f,.02f,.46f),
            "Gilt"=>new Vector4(1,.62f,.14f,.81f),
            _=>new Vector4(.94f,.43f,.051f,.74f)};

        const float BurnStart=1.14f,BurnDuration=.56f;
        internal const float Vanish=BurnStart+BurnDuration;

        internal void Paint(RunLootView view,float elapsed)
        {
            if(!instance || elapsed<0 || elapsed>1.96f)return;
            float drop=1-Mathf.Clamp01(elapsed/.245f);
            float burn=Mathf.Clamp01((elapsed-BurnStart)/BurnDuration);
            float bounce=Mathf.Sin(Mathf.Clamp01((elapsed-.245f)/.155f)*Mathf.PI);
            float warm=Mathf.Sin(Mathf.PI*Mathf.Clamp01((elapsed-.49f)/.75f));
            var source=new Vector4(center.x,center.y,1/size,size);
            lightPool.color=new Color(1,.60f,.145f,.35f*warm);
            lightPool.rectTransform.anchoredPosition=Vector2.up*(9+warm*11);
            view.Dust(source,(elapsed-.56f)/.47f,false,grade);
            view.Dust(source,(elapsed-1.18f)/.71f,true,grade);
            if(burn>=1)return;
            art.hinge.SampleAnimation(instance,Mathf.Clamp(elapsed-.19f,0,1.15f));
            var foot=RunLootView.Ground(center-Vector2.up*(51*size));
            var lift=RunLootView.Up*(drop*(2-drop)*140+bounce*11);
            var rotation=Quaternion.Euler(-42+11*drop,0,drop*5-bounce)*Quaternion.Euler(0,yaw+drop*9,0);
            var matrix=Matrix4x4.TRS(foot+lift,rotation,Vector3.one*(1960*size*RunLootView.Magnification(foot)));
            for(int i=0;i<parts.Length;i++){
                var f=parts[i];
                bool coins=f.name=="Coins";
                var pose=matrix*f.transform.localToWorldMatrix;
                for(int j=0;j<surfaces[i].Length;j++){
                    string id=surfaces[i][j].name;
                    bool cover=id=="Cover";
                    var style=new Vector4(cover?0:coins?3:1,.06f*warm,burn,warm);
                    view.Submit(f.sharedMesh,j,cover?art.cover:null,pose,style,source,Finish(id,grade));
                }
            }
        }

        void OnDisable()
        {
            if(instance)Destroy(instance);
            parts=null;
            surfaces=null;
        }
    }
}
