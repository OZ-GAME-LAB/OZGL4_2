using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 코어 전류가 흐르는 동안 값이 바뀐 칸 위에 남은 전류를 잠깐 보여 준다.
    // 마나 보석 모양과 숫자를 함께 그려 발동 순서나 피해 숫자와 구분한다.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CurrentLevelView : MaskableGraphic
    {
        // 숫자 하나가 화면에 머무는 시간과 사라지는 데 걸리는 시간(초). 연출 속도와 관계없이 같다.
        const float Stay=1.15f, Fade=.25f;
        static readonly Color frame=new Color32(98,226,240,255);
        static readonly Color fill=new Color32(8,34,44,240);
        static readonly Color gem=new Color32(150,246,250,255);
        static readonly Color empty=new Color32(134,150,156,255);

        sealed class Tag
        {
            internal TMP_Text label;
            internal Vector2 at;
            internal int value;
            internal float born,scale,alpha;
            internal bool live;
        }

        readonly List<Tag> tags=new();
        TMP_Text model;
        float pitch,latest;
        bool still;

        // host 와 같은 좌표를 쓰는 표시 레이어를 만든다.
        internal static CurrentLevelView Attach(RectTransform host)
        {
            var view=new GameObject("Current level",typeof(RectTransform),typeof(CurrentLevelView)).GetComponent<CurrentLevelView>();
            var box=view.rectTransform;
            box.SetParent(host,false);
            box.pivot=host.pivot;
            box.anchorMin=Vector2.zero;
            box.anchorMax=Vector2.one;
            box.offsetMin=box.offsetMax=Vector2.zero;
            view.raycastTarget=view.maskable=false;
            var badge=Resources.Load<ManaCostBadge>("GameLab/ManaCostBadge");
            if(badge)view.model=badge.value;
            return view;
        }

        // at 을 중심으로 남은 전류를 띄운다. 같은 자리에 떠 있던 숫자는 새 값으로 바뀐다.
        // reduced 이면 움직임 없이 바로 나타나고 사라진다.
        internal void Show(Vector2 at,int value,float size,bool reduced)
        {
            if(!model)return;
            gameObject.SetActive(true);
            rectTransform.SetAsLastSibling();
            pitch=size;
            still=reduced;
            Tag tag=null;
            foreach(var other in tags)
                if(other.live && (other.at-at).sqrMagnitude<.01f*size*size){tag=other;break;}
            tag??=tags.Find(other=>!other.live);
            if(tag==null)
            {
                tag=new Tag{label=Instantiate(model,rectTransform,false)};
                tag.label.name="Current value";
                tag.label.raycastTarget=false;
                tag.label.enableAutoSizing=false;
                tag.label.alignment=TextAlignmentOptions.Midline;
                tag.label.fontStyle=FontStyles.Bold;
                tag.label.margin=Vector4.zero;
                var rect=tag.label.rectTransform;
                rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.one*.5f;
                rect.localRotation=Quaternion.identity;
                tags.Add(tag);
            }
            tag.live=true;
            tag.at=at;
            tag.value=value;
            tag.born=latest=Time.unscaledTime;
            tag.label.gameObject.SetActive(true);
            tag.label.SetText("{0}",value);
            Refresh();
        }

        // 떠 있는 숫자를 모두 바로 지운다.
        internal void HideAll()
        {
            foreach(var tag in tags)
            {
                tag.live=false;
                if(tag.label)tag.label.gameObject.SetActive(false);
            }
            if(gameObject.activeSelf)gameObject.SetActive(false);
        }

        void LateUpdate()=>Refresh();

        // 나타나고 사라지는 정도를 계산한다. 가장 최근 값만 밝게 두고 앞선 값은 흐리게 한다.
        void Refresh()
        {
            float now=Time.unscaledTime;
            bool any=false;
            foreach(var tag in tags)
            {
                if(!tag.live)continue;
                float age=now-tag.born;
                if(age>=Stay)
                {
                    tag.live=false;
                    tag.label.gameObject.SetActive(false);
                    continue;
                }
                any=true;
                float appear=still?1:Mathf.SmoothStep(0,1,age/.09f);
                float leave=still?1:1-Mathf.SmoothStep(0,1,(age-Stay+Fade)/Fade);
                float past=tag.born<latest?Mathf.Lerp(1,.58f,still?1:(now-latest)/.12f):1;
                tag.alpha=appear*leave*past;
                tag.scale=still?1:1+.24f*(1-Mathf.SmoothStep(0,1,age/.19f));
                var box=Size(tag);
                var text=tag.label.rectTransform;
                text.localPosition=tag.at+Vector2.right*(box.y*.36f*tag.scale);
                text.localScale=Vector3.one*tag.scale;
                text.sizeDelta=new Vector2(box.x-box.y*.72f,box.y);
                tag.label.fontSize=box.y*.76f;
                var ink=tag.value>0?Color.white:empty;
                ink.a=tag.alpha;
                tag.label.color=ink;
            }
            SetVerticesDirty();
            if(!any)gameObject.SetActive(false);
        }

        // 자릿수에 맞춘 표시 상자의 크기
        Vector2 Size(Tag tag)
        {
            float height=Mathf.Clamp(pitch*.3f,15,27);
            return new Vector2(height*(tag.value<10?1.62f:tag.value<100?2.05f:2.5f),height);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            foreach(var tag in tags)
            {
                if(!tag.live || tag.alpha<=0)continue;
                var box=Size(tag)*tag.scale;
                var edge=tag.value>0?frame:empty;
                Pill(mesh,tag.at,box+Vector2.one*(box.y*.2f),new Color(0,0,0,.5f*tag.alpha));
                Pill(mesh,tag.at,box,Tint(edge,tag.alpha));
                Pill(mesh,tag.at,box-Vector2.one*(box.y*.15f),Tint(fill,tag.alpha));
                // 상단 마나 표시와 같은 마름모 보석
                float r=box.y*.29f;
                var at=tag.at+Vector2.left*(box.x*.5f-box.y*.54f);
                Diamond(mesh,at,r,Tint(tag.value>0?gem:empty,tag.alpha));
                Diamond(mesh,at+new Vector2(-.16f,.2f)*r,r*.4f,Tint(Color.white,.8f*tag.alpha));
            }
        }

        static Color Tint(Color ink,float alpha)
        {
            ink.a*=alpha;
            return ink;
        }

        // 양 끝이 둥근 막대
        static void Pill(VertexHelper mesh,Vector2 center,Vector2 size,Color ink)
        {
            const int arc=9;
            float radius=size.y*.5f, half=Mathf.Max(0,size.x*.5f-radius);
            int first=mesh.currentVertCount;
            mesh.AddVert(center,ink,Vector2.zero);
            for(int i=0;i<=arc*2+1;i++)
            {
                bool right=i<=arc;
                float angle=(right?-90+180f*i/arc:90+180f*(i-arc-1)/arc)*Mathf.Deg2Rad;
                var p=center+new Vector2((right?half:-half)+radius*Mathf.Cos(angle),radius*Mathf.Sin(angle));
                mesh.AddVert(p,ink,Vector2.zero);
            }
            int count=arc*2+2;
            for(int i=0;i<count;i++)mesh.AddTriangle(first,first+1+(i+1)%count,first+1+i);
        }

        static void Diamond(VertexHelper mesh,Vector2 center,float radius,Color ink)
        {
            int first=mesh.currentVertCount;
            mesh.AddVert(center+Vector2.up*radius,ink,Vector2.zero);
            mesh.AddVert(center+Vector2.right*(radius*.82f),ink,Vector2.zero);
            mesh.AddVert(center+Vector2.down*radius,ink,Vector2.zero);
            mesh.AddVert(center+Vector2.left*(radius*.82f),ink,Vector2.zero);
            mesh.AddTriangle(first,first+1,first+2);
            mesh.AddTriangle(first,first+2,first+3);
        }
    }
}
