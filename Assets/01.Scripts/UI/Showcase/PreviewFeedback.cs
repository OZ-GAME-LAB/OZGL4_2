using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // One non-interactive mesh follows the authored UI rects, including the entrance motion.
    public sealed class PreviewFeedback : MaskableGraphic
    {
        public enum Cue { None, Rest, Path }
        Cue cue;
        float time;
        RectTransform focus,source,header;
        float health,experience;

        public void Bind(RectTransform hud,float hp,float exp)
        {
            cue=Cue.None;
            focus=source=null;
            header=hud;
            health=hp;experience=exp;
            rectTransform.SetAsLastSibling();
            SetVerticesDirty();
        }
        // 퇴장 중에는 마지막 수치 유지
        internal void Unbind() => Bind(null,health,experience);
        internal void Follow(RectTransform hud, RectTransform screens)
        {
            header=hud;
            rectTransform.SetParent(hud ? hud : screens,false);
            SetVerticesDirty();
        }
        public void Play(Cue kind,RectTransform anchor,RectTransform start=null)
        {
            cue=kind;focus=anchor;source=start;
            time=0;
            SetVerticesDirty();
        }
        public void Sample(float progress)
        {
            if(cue==Cue.None)return;
            time=Mathf.Clamp01(progress);
            if(time>=1)cue=Cue.None;
            SetVerticesDirty();
        }
        Rect BoundsOf(RectTransform r)
        {
            Vector2 a=rectTransform.InverseTransformPoint(r.TransformPoint(r.rect.min));
            Vector2 b=rectTransform.InverseTransformPoint(r.TransformPoint(r.rect.max));
            return Rect.MinMaxRect(a.x,a.y,b.x,b.y);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if(header && header.gameObject.activeInHierarchy){
                Rect h=BoundsOf(header);
                // Fill the same bevels as the artwork. The frame's right side is pinned to the settings button.
                if(health!=38/48f)Meter(mesh,new Vector2(h.xMin+116.4f,h.yMax-91.2f),196.8f,health,
                    new Color(.66f,.25f,.21f),new Color(.96f,.59f,.42f));
                if(experience!=.32f)Meter(mesh,new Vector2(h.xMin+343.2f,h.yMax-91.2f),141.6f,experience,
                    new Color(.66f,.49f,.31f),new Color(.98f,.86f,.61f));
            }
            if(cue==Cue.None || !focus)return;
            Rect box=BoundsOf(focus);
            float pulse=Mathf.Sin(time*Mathf.PI);
            if(cue==Cue.Rest){
                float x=Mathf.SmoothStep(health,1,time);
                Vector2 point=new(box.xMin+box.width*x,box.yMin-33f);
                var empty=new Color(.12f,.066f,.076f);
                if(x<.999f)Quad(mesh,point,new Vector2(box.xMax-1.2f,point.y),15f,empty,empty);
                Quad(mesh,point-Vector2.right*26.4f,point,12f,new Color(1,.8f,.5f,0),new Color(1,.8f,.5f,.45f*pulse));
            }
            if(cue==Cue.Path && source){
                var a=BoundsOf(source).center;
                var direction=(box.center-a).normalized;
                float end=(Vector2.Distance(a,box.center)-86.4f)*Mathf.SmoothStep(0,1,time);
                a+=direction*43.2f;
                var ink=new Color(1,.81f,.49f,.73f*pulse);
                for(float d=0;d<end;d+=13.2f)
                    Quad(mesh,a+direction*d,a+direction*Mathf.Min(d+7.2f,end),2.16f,ink,ink);
            }
        }

        static void Meter(VertexHelper m,Vector2 start,float width,float ratio,Color first,Color last,float height=7.2f)
        {
            Vector2 tip=start+Vector2.right*width*Mathf.Clamp01(ratio);
            Color empty=new(.105f,.067f,.074f);
            Quad(m,start,start+Vector2.right*width,height,empty,empty);
            Quad(m,start,tip,height,first,last);
        }
        static void Quad(VertexHelper m,Vector2 p,Vector2 q,float width,Color a,Color b)
        {
            var n=Vector2.Perpendicular(q-p).normalized*width*.5f;
            int i=m.currentVertCount;
            m.AddVert(p+n,a,Vector2.zero);m.AddVert(q+n,b,Vector2.zero);
            m.AddVert(q-n,b,Vector2.zero);m.AddVert(p-n,a,Vector2.zero);
            m.AddTriangle(i,i+1,i+2);m.AddTriangle(i,i+2,i+3);
        }
    }
}
