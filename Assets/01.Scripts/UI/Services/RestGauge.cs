using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    [DisallowMultipleComponent]
    public sealed class RestGauge : MaskableGraphic
    {
        [SerializeField] TMPro.TMP_Text fullMessage;
        [SerializeField] GameObject nextArrow;
        public TMPro.TMP_Text currentLabel, nextLabel, gainLabel, capacityLabel;
        [SerializeField] int health=38, heal=10, maximum=48;

        public void Display(int current,int recovery,int capacity)
        {
            maximum=Mathf.Max(1,capacity);
            health=Mathf.Clamp(current,0,maximum);
            heal=Mathf.Clamp(recovery,0,maximum-health);
            bool full=health==maximum;
            fullMessage.gameObject.SetActive(full);
            nextArrow.SetActive(!full);
            foreach(var label in new[]{currentLabel,nextLabel,gainLabel,capacityLabel})
                if(label)label.gameObject.SetActive(!full);
            enabled=!full;
            if(currentLabel)
            {
                currentLabel.text=health.ToString();
                nextLabel.text=(health+heal).ToString();
                gainLabel.text=heal>0?$"체력 +{heal}":"최대 체력";
                capacityLabel.text="/ "+maximum;
                UpdateRow();
            }
            SetVerticesDirty();
        }

        void UpdateRow()
        {
            float w=nextLabel.GetPreferredValues(nextLabel.text).x;
            var rect=capacityLabel.rectTransform;
            var next=nextLabel.rectTransform;
            rect.anchoredPosition=new Vector2(next.anchoredPosition.x+w+9,next.anchoredPosition.y);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var r=rectTransform.rect;
            void Strip(float left,float right,float inset,Color32 low,Color32 high)
            {
                if(right<=left)return;
                int n=mesh.currentVertCount;
                mesh.AddVert(new Vector2(left,r.yMin+inset),low,Vector2.zero);
                mesh.AddVert(new Vector2(left,r.yMax-inset),high,Vector2.zero);
                mesh.AddVert(new Vector2(right,r.yMax-inset),high,Vector2.zero);
                mesh.AddVert(new Vector2(right,r.yMin+inset),low,Vector2.zero);
                mesh.AddTriangle(n,n+1,n+2);
                mesh.AddTriangle(n,n+2,n+3);
            }

            var edge=new Color32(38,21,19,255);
            Strip(r.xMin,r.xMax,0,edge,edge);
            Strip(r.xMin+1,r.xMax-1,1,new Color32(130,82,43,255),new Color32(213,166,106,255));
            float start=r.xMin+3,end=r.xMax-3;
            Strip(start-1,end+1,2,new Color32(52,34,34,255),new Color32(23,16,21,255));
            float now=Mathf.Lerp(start,end,(float)health/maximum);
            float next=Mathf.Lerp(start,end,(float)(health+heal)/maximum);
            Strip(start,now,3,new Color32(153,53,46,255),new Color32(220,115,82,255));
            Strip(now,next,3,new Color32(180,118,48,255),new Color32(255,223,148,255));
            if(heal>0)Strip(now,Mathf.Min(now+2,next),3,new Color32(255,216,150,255),new Color32(255,245,211,255));
        }
    }
}
