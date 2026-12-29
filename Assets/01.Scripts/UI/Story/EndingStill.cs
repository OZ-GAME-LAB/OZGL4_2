using GameLab.Illustrations;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 기존 결과창의 Epilogue만 바꾼다. 우정과 해방은 이야기 컷과 같은 원화와 구도를 쓴다.
    public sealed class EndingStill : MaskableGraphic
    {
        const string ArtRoot = "GameLab/EndingArt/";
        const string Source = "_Source";
        UiRoot root;
        string illustration;
        float left, aspect;
        Texture shown;
        LiveIllustration view;
        bool ready, reduced;
        double elapsed;

        internal string Ending { get; private set; }
        public override Texture mainTexture => shown ? shown : Texture2D.whiteTexture;

        internal void Show(string ending)
        {
            Release();
            Ending=ending;
            (illustration,left)=ending switch {
                "clear" => ("Summit", 0f),
                "bread" => ("Loaf", .135f),
                "release" => ("Linen", .16f),
                "hunger" => ("Predator", 0f),
                "survivor" => ("Quill", 0f),
                _ => (null, 0f)
            };
            transform.parent.gameObject.SetActive(illustration!=null);
            if (!Application.isPlaying && illustration!=null) UseStill();
            SetAllDirty();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            root=GetComponentInParent<UiRoot>();
        }

        protected override void OnDisable()
        {
            Release();
            base.OnDisable();
        }

        void Release()
        {
            ready=false;
            shown=null;
            view?.Dispose();
            view=null;
        }

        void UseStill()
        {
            shown=Ending switch {
                "bread" => StoryArt.Load("Backdrops/bothEnds"),
                "release" => StoryArt.Load("Backdrops/vowRepaired"),
                _ => Resources.Load<Texture2D>(ArtRoot+illustration+"Still")
            };
            if (!shown) transform.parent.gameObject.SetActive(false);
            else aspect=(float)shown.width/shown.height;
            SetAllDirty();
        }

        void Begin(double now)
        {
            if (reduced || SystemInfo.graphicsShaderLevel<40 || !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGB32))
            {
                UseStill();
                return;
            }

            var material=Resources.Load<Material>(ArtRoot+illustration);
            if (material && material.shader && material.shader.isSupported)
            {
                var original=material.GetTexture(Source);
                bool light=SystemInfo.graphicsMemorySize is >0 and <=2048 || Application.targetFrameRate is >0 and <=30;
                view=LiveIllustration.Open(illustration,material,original,new Rect(0,0,1,1),light);
                // 우정 원화는 임포트 시 2:1이 된다. 렌더 타깃으로 교체해도 원래의 잘림을 유지한다.
                aspect=(float)original.width/original.height;
                shown=view.Frame(now,true,false);
                SetAllDirty();
            }
            else UseStill();
        }

        void LateUpdate()
        {
            if (!Application.isPlaying || illustration==null) return;
            bool reduce=root && root.reduceMotion;
            try
            {
                // 같은 프레임에 일반 클리어 직후 엔딩이 지정된다. 마지막으로 선택된 그림만 연다.
                if (!ready || reduce!=reduced)
                {
                    Release();
                    reduced=reduce;
                    ready=true;
                    elapsed=0;
                    Begin(elapsed);
                    return;
                }
                if (view==null) return;
                bool pause=root && (root.IsBlocked || root.HasModal);
                // 타이틀과 같은 캡처 간격을 사용해 녹화 중에도 펜촉과 먹선이 일정한 속도로 움직인다.
                elapsed+=Time.captureDeltaTime>0 ? Time.captureDeltaTime : Time.unscaledDeltaTime;
                view.Frame(elapsed,!pause || !view.Surface.IsCreated(),false);
            }
            catch (System.Exception e)
            {
                Release();
                ready=true;
                UseStill();
                Debug.LogWarning($"결과 삽화 {illustration} 정지 화면 사용. {e.Message}",this);
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (!shown) return;
            var rect=rectTransform.rect;
            float width=Mathf.Max(rect.width*(1-left),rect.height*aspect);
            float v=.5f*rect.height*aspect/width;
            if (left==0)
            {
                PaintWide(vh,rect,width,v,Ending=="survivor");
                return;
            }

            void Column(float at, float brightness)
            {
                float x=rect.xMin+rect.width*at;
                float u=Mathf.Max(0,at-left)*rect.width/width;
                Color32 col=new Color(1,1,1,brightness);
                int i=vh.currentVertCount;
                vh.AddVert(new Vector3(x,rect.yMin),col,new Vector2(u,.5f-v));
                vh.AddVert(new Vector3(x,rect.yMax),col,new Vector2(u,.5f+v));
                if(i==0)return;
                vh.AddTriangle(i-2,i-1,i+1);
                vh.AddTriangle(i+1,i,i-2);
            }
            Column(0,0);Column(.27f,0);Column(.36f,.04f);Column(.43f,.22f);
            Column(.51f,.80f);Column(.58f,1);Column(1,1);
        }

        // 왼쪽 문구 뒤만 그늘을 둔다. 오른쪽 절반은 원화가 그대로 보인다.
        static void PaintWide(VertexHelper vh,Rect rect,float width,float v,bool ledger)
        {
            const int side=16;
            for(int row=0;row<=side;row++)
            {
                float y=(float)row/side;
                for(int col=0;col<=side+1;col++)
                {
                    float x=col>side?1:col*.5f/side;
                    float line=x<.22f?Mathf.Lerp(.52f,.57f,x/.22f):
                        x<.34f?Mathf.Lerp(.57f,.46f,(x-.22f)/.12f):
                        Mathf.Lerp(.46f,1,(x-.34f)/.16f);
                    float distance=new Vector2((x-.17f)/.28f,(y-.47f)/.43f).magnitude;
                    float alpha=line*Mathf.Lerp(.21f,1,distance);
                    if (ledger)
                    {
                        // 손이 오른쪽으로 옮겨 가면 밝은 종이가 대사와 기록 뒤에 나타난다.
                        float across=Mathf.InverseLerp(.12f,.24f,x)*Mathf.InverseLerp(.50f,.375f,x);
                        float down=Mathf.InverseLerp(.17f,.38f,y)*Mathf.InverseLerp(.77f,.57f,y);
                        alpha*=Mathf.SmoothStep(1,.17f,across*down);
                    }
                    var xy=rect.min+Vector2.Scale(rect.size,new Vector2(x,y));
                    vh.AddVert(xy,new Color(1,1,1,alpha),new Vector2(x*rect.width/width,.5f+(2*y-1)*v));
                    if (col==0 || row==0) continue;
                    int i=vh.currentVertCount-1;
                    vh.AddTriangle(i-side-3,i-1,i);
                    vh.AddTriangle(i,i-side-2,i-side-3);
                }
            }
        }
    }
}
