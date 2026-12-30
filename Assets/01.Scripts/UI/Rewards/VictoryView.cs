using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // A single overlay above the preview arena. It has no role in calculating rewards.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class VictoryView : MaskableGraphic
    {
        public CanvasGroup heading, earnings;
        public TMP_Text title, experience;
        public LevelUpView levelUp;
        [SerializeField] TMP_Text[] counts;
        [SerializeField] VictoryRecovery recovery;
        float ruleStart=192;
        public AnimationCurve unfold=AnimationCurve.EaseInOut(0,0,1,1);
        public const float Duration=2.24f;
        float reveal=1, shade=1, curtain, time=-1;

        BattleCompass compass;
        ThreadBadge thread;
        RectTransform banner, awards;
        Vector2 bannerHome, awardsHome;
        Vector3 bannerScale;

        public void Bind(string caption,Vector3Int chests,string xp)
        {
            Bind(caption,chests,xp,null,0,false);
        }

        internal void Bind(string caption,Vector3Int chests,string xp,UiRoot root,long delta,bool boss,
            (int Before, int Gain, int Maximum) health = default)
        {
            if(levelUp)levelUp.gameObject.SetActive(false);
            if(thread)thread.gameObject.SetActive(false);
            if (recovery) recovery.Bind(root, health.Before, health.Gain, health.Maximum);
            title.text=caption;
            // 실제로 받은 보상만 가운데 정렬
            const float gap=28;
            float width=0;
            for(int i=0;i<counts.Length;i++){
                var label=counts[i];
                var icon=(RectTransform)label.transform.parent;
                icon.gameObject.SetActive(chests[i]>0);
                if(chests[i]==0)continue;
                label.text="×"+chests[i];
                label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,label.preferredWidth+2);
                width+=icon.rect.width+label.rectTransform.rect.width+gap;
            }
            bool hasXp=!string.IsNullOrEmpty(xp);
            experience.gameObject.SetActive(hasXp);
            experience.text=xp;
            if(hasXp){
                experience.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,experience.preferredWidth+4);
                width+=experience.rectTransform.rect.width+gap;
            }
            float threadWidth=0;
            if(delta>0){
                if(!thread)thread=ThreadBadge.Create("ThreadAward",earnings.transform);
                threadWidth=thread.Award(root,delta,boss);
                width+=threadWidth+gap;
            }
            float half=Mathf.Max(0,width-gap)*.5f;
            float left=-half;
            foreach(var label in counts){
                var icon=(RectTransform)label.transform.parent;
                if(!icon.gameObject.activeSelf)continue;
                icon.anchoredPosition=new Vector2(left+icon.rect.width*.5f,icon.anchoredPosition.y);
                left+=icon.rect.width+label.rectTransform.rect.width+gap;
            }
            var line=experience.rectTransform;
            line.anchoredPosition=new Vector2(left+line.rect.width*.5f,line.anchoredPosition.y);
            if(delta>0)thread.Position(half-threadWidth*.5f,line.anchoredPosition.y);
            ruleStart=width>0?half*earnings.transform.localScale.x+26:0;
            if (Application.isPlaying && !compass) compass = BattleCompass.Attach(transform);
            if (compass) compass.Begin(root ? root : GetComponentInParent<UiRoot>(), true, caption, ruleStart);
            SetVerticesDirty();
        }

        public void Sample(float seconds,bool reduced)
        {
            if(!banner){
                banner=(RectTransform)heading.transform;
                awards=(RectTransform)earnings.transform;
                bannerHome=banner.anchoredPosition;
                awardsHome=awards.anchoredPosition;
                bannerScale=banner.localScale;
            }
            if(thread && thread.gameObject.activeSelf)thread.Sample(seconds,reduced);
            if (recovery && recovery.gameObject.activeSelf) recovery.Sample(seconds, reduced);
            time=reduced?-1:seconds;
            float t=reduced?1:seconds;
            float appear=unfold.Evaluate(Mathf.Clamp01(t/.48f));
            shade=Mathf.SmoothStep(0,1,t/.31f);
            reveal=Mathf.SmoothStep(0,1,(t-.06f)/.53f);
            curtain=Mathf.SmoothStep(0,1,(t-1.94f)/.30f);
            // 기존 보상 수량과 레벨업은 유지하고, 제목과 배경은 나침반 한 벌만 그린다.
            if (compass) compass.Sample(seconds, reduced);
            heading.alpha=compass ? 0 : appear*(1-curtain);
            earnings.alpha=Mathf.SmoothStep(0,1,(t-.28f)/.33f)*(1-curtain);
            banner.localScale=bannerScale*(.89f+.11f*appear);
            banner.anchoredPosition=bannerHome+Vector2.down*(1-appear)*16.8f;
            awards.anchoredPosition=awardsHome+Vector2.down*(1-earnings.alpha)*8.4f;
            SetVerticesDirty();
        }

        internal void SampleLevel(float elapsed,UiRoot root)
        {
            if (compass) compass.Hide();
            heading.alpha=earnings.alpha=0;
            reveal=0;
            shade=1;
            time=-1;
            curtain=root.reduceMotion?0:1-LevelUpView.Envelope(elapsed);
            levelUp.Sample(elapsed,root);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (compass && (!levelUp || !levelUp.gameObject.activeSelf)) return;
            void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color start,Color end)
            {
                int n=vh.currentVertCount;
                vh.AddVert(a,start,Vector2.zero);vh.AddVert(b,start,Vector2.zero);
                vh.AddVert(c,end,Vector2.zero);vh.AddVert(d,end,Vector2.zero);
                vh.AddTriangle(n,n+1,n+2);vh.AddTriangle(n,n+2,n+3);
            }
            Color Ink(float alpha)=>Color.Lerp(new Color(.061f,.036f,.045f,alpha*shade),new Color(.034f,.021f,.026f,1),curtain);
            var bounds=rectTransform.rect.size;
            if(canvas && canvas.rootCanvas.renderMode!=RenderMode.WorldSpace)
                bounds=((RectTransform)canvas.rootCanvas.transform).rect.size;
            float width=bounds.x*.5f;
            float height=bounds.y*.5f;
            for(int sign=-1;sign<=1;sign+=2){
                void Band(float y,float h,float a,float b)=>Quad(new Vector2(-width,y*sign),new Vector2(width,y*sign),
                    new Vector2(width,h*sign),new Vector2(-width,h*sign),Ink(a),Ink(b));
                Band(0,174f,.96f,.89f);
                Band(174f,426f,.89f,.67f);
                Band(426f,height,.67f,.95f);
            }
            float intensity=(1-curtain)*reveal;
            Color brass=new Color(.96f,.74f,.39f,.89f*intensity);
            Color faded=new Color(.93f,.58f,.29f,0);
            // Draw the reflected light and the short burst of dust behind the leather in one mesh.
            void Glow(Vector2 center,Vector2 size,Color light,int sides)
            {
                int n=vh.currentVertCount;
                vh.AddVert(center,light,Vector2.zero);
                light.a=0;
                for(int i=0;i<sides;i++){
                    float a=2*Mathf.PI*i/sides;
                    vh.AddVert(center+new Vector2(size.x*Mathf.Cos(a),size.y*Mathf.Sin(a)),light,Vector2.zero);
                    vh.AddTriangle(n,n+1+i,n+1+(i+1)%sides);
                }
            }
            Glow(new Vector2(0,40),new Vector2(580,221),new Color(.79f,.36f,.08f,.24f*intensity),40);
            if(time>0 && time<2.1f){
                for(int i=0;i<32;i++){
                    float life=(time-.18f-(i*17%31)*.023f)/1.21f;
                    if(life<=0 || life>=1)continue;
                    float alpha=Mathf.Sin(life*Mathf.PI)*intensity;
                    float x=(i%2==0?1:-1)*(100.8f+(i*97%338)*1.2f+life*49.2f);
                    float y=86.4f+(i*47%76)*1.2f+life*(38.4f+i%6*9.6f);
                    float r=.936f+(i%5)*.336f;
                    var p=new Vector2(x,y);
                    Glow(p,Vector2.one*(r*4),new Color(1,.51f,.11f,.16f*alpha),8);
                    Glow(p,new Vector2(r,r*1.35f),new Color(1,.84f,.53f,.92f*alpha),6);
                }
            }
            void Diamond(float x,float y,float size)
            {
                Quad(new Vector2(x-size,y),new Vector2(x,y+size*1.45f),
                     new Vector2(x+size,y),new Vector2(x,y-size*1.45f),brass,
                     new Color(.76f,.46f,.20f,intensity));
            }
            for(int s=-1;s<=1;s+=2){
                void Rule(float from,float to,float y)
                {
                    float x=Mathf.Lerp(from,to,reveal)*s;
                    Quad(new Vector2(from*s,y-.78f),new Vector2(from*s,y+.78f),
                         new Vector2(x,y+.54f),new Vector2(x,y-.54f),brass,faded);
                }
                if(ruleStart>0 && ruleStart<409){
                    Rule(ruleStart+12,435.6f,-148.8f);
                    Diamond(ruleStart*s,-148.8f,2.4f);
                }
            }
        }
    }
}
