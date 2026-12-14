using UnityEngine;
using UnityEngine.UI;
using TMPro;
namespace GameLab.UI
{
    public sealed class BattleHud : MonoBehaviour
    {
        public RectTransform[] plates;
        public RectTransform targetRing,traveller;
        public TMP_Text health,defense,damage;
        public RectTransform lifeTrail;
        public Button[] targets;
        public CanvasGroup value;
        public UiPanel panel;
        public event System.Action<int> TargetChosen;
        public int VisibleCount{get;private set;}
        [System.Serializable] public struct Anchor{
            public int id;
            public Transform head,feet;
            public bool isTargetable;
        }
        Camera world;
        Anchor[] actors;
        Canvas canvas;
        float pulse=-1;
        int target=-1;
        int expected;
        Vector2 start;
        bool reduce;
        public void Attach(Camera sceneCamera,Anchor[] bindings){
            world=sceneCamera;actors=bindings;
            canvas=GetComponentInParent<Canvas>()?.rootCanvas;
            ShowCount(bindings==null?0:bindings.Length);
        }
        void Awake(){
            for(int i=0;i<targets.Length;i++){
                int index=i;
                targets[i].onClick.AddListener(()=>Choose(index));
            }
        }
        void Choose(int i){
            if(actors!=null&&i<actors.Length&&actors[i].isTargetable)TargetChosen?.Invoke(actors[i].id);
            else if(actors==null)TargetChosen?.Invoke(i);
        }
        public void ShowCount(int n){
            expected=VisibleCount=Mathf.Clamp(n,0,actors==null?plates.Length:Mathf.Min(plates.Length,actors.Length));
            for(int i=0;i<plates.Length;i++){
                plates[i].gameObject.SetActive(i<VisibleCount);
                targets[i].interactable=i<VisibleCount&&(actors==null||actors[i].isTargetable);
            }
            if(target>=n)Focus(0,false);
        }
        public void Focus(int i,bool active){
            target=active&&i>=0&&i<expected?i:-1;
            targetRing.gameObject.SetActive(target>=0);
            if(target>=0){targetRing.SetAsLastSibling();
                var p=plates[target].anchoredPosition;
                targetRing.anchoredPosition=new Vector2(p.x,p.y-plates[target].rect.height*.5f-24);
            }
        }
        public void Impact(string label,Vector2 origin,Color color,bool minimal){
            damage.transform.parent.SetAsLastSibling();damage.text=label;damage.color=color;start=origin;reduce=minimal;
            pulse=0;value.alpha=1;damage.rectTransform.anchoredPosition=origin;
        }
        public void ShowStatus(int hp,int maxHp,int block,int previousHp){
            health.text=hp.ToString();defense.text=block.ToString();
            panel.Find("hud_traveller_0").texts[3].text="/ "+maxHp;
            float f=Mathf.Clamp01((float)hp/Mathf.Max(1,maxHp));
            lifeTrail.gameObject.SetActive(true);
            lifeTrail.anchorMin=lifeTrail.anchorMax=Vector2.up;
            lifeTrail.pivot=new Vector2(0,.5f);lifeTrail.anchoredPosition=new Vector2(119,-82);
            lifeTrail.sizeDelta=new Vector2(258,10);
            var bar=(RectTransform)lifeTrail.GetChild(0);
            bar.sizeDelta=new Vector2(258*f,10);
            var trail=(RectTransform)lifeTrail.GetChild(1);
            trail.anchoredPosition=new Vector2(bar.sizeDelta.x,0);
            trail.sizeDelta=new Vector2(258*Mathf.Clamp01((float)previousHp/Mathf.Max(1,maxHp)-f),10);
        }
        public bool Project(Vector3 point,out Vector2 position){
            position=default;
            if(!world||!canvas)return false;
            var v=world.WorldToScreenPoint(point);
            if(v.z<world.nearClipPlane||v.z>world.farClipPlane||!world.pixelRect.Contains(v))return false;
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform,v,canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera,out var local))return false;
            var area=((RectTransform)transform).rect;
            position=new Vector2(local.x-area.xMin,local.y-area.yMax);
            return area.Contains(local);
        }
        void LateUpdate(){
            if(pulse>=0){
                pulse+=Time.unscaledDeltaTime;
                value.alpha=1-Mathf.InverseLerp(.45f,.86f,pulse);
                damage.rectTransform.anchoredPosition=start+Vector2.up*(reduce?0:54*(1-Mathf.Exp(-4*pulse)));
                if(lifeTrail.gameObject.activeSelf)lifeTrail.GetChild(1).localScale=new Vector3(value.alpha,1,1);
                if(pulse>=.86f)pulse=-1;
            }
            ProjectAll();
        }
        Vector2 PlacePlate(int index, Vector2 head){
            var size=plates[index].rect.size;
            var area=((RectTransform)transform).rect.size;
            float half=size.y*.5f;
            float left=0;
            if(panel && panel.bagSlot && panel.bagSlot.gameObject.activeInHierarchy)
                left=panel.bagSlot.anchoredPosition.x+panel.bagSlot.rect.width*panel.bagSlot.localScale.x+12;
            float x=Mathf.Clamp(head.x,left+size.x*.5f,area.x-size.x*.5f-10);
            float top=-106-half, bottom=-area.y+158+half;
            float y=Mathf.Clamp(head.y+half+8,bottom,top);
            // Keep clustered plates above the actors. At the top edge try the adjacent columns.
            for(int column=0;column<=2*index;column++){
                float u=x+((column+1)/2)*(column%2==0?-1:1)*(size.x+14);
                if(u<left+size.x*.5f || u>area.x-size.x*.5f-10)continue;
                float v=y;
                for(int attempt=0;attempt<=index;attempt++){
                    float before=v;
                    for(int j=0;j<index;j++){
                        var other=plates[j];if(!other.gameObject.activeSelf)continue;
                        var d=other.anchoredPosition;
                        float gap=(size.y+other.rect.height)*.5f+14;
                        if(Mathf.Abs(u-d.x)<(size.x+other.rect.width)*.5f+12 && Mathf.Abs(v-d.y)<gap-.01f)
                            v=d.y+gap;
                    }
                    if(v>top)break;
                    if(v==before)return new Vector2(u,v);
                }
            }
            return new Vector2(x,y);
        }
        public void ProjectAll(){
            if(actors==null)return;
            for(int i=0;i<expected;i++){
                var a=actors[i];var tr=plates[i];
                Vector2 p=default;
                bool on=a.head&&Project(a.head.position,out p);
                tr.gameObject.SetActive(on);
                if(on)tr.anchoredPosition=PlacePlate(i,p);
                if(i==target){
                    Vector2 pos=default;
                    bool visible=on&&a.feet&&Project(a.feet.position,out pos);
                    targetRing.gameObject.SetActive(visible);if(visible)targetRing.anchoredPosition=pos;
                }
            }
        }
        void OnDisable(){
            target=-1;targetRing.gameObject.SetActive(false);value.alpha=0;pulse=-1;
            lifeTrail.gameObject.SetActive(false);
            actors=null;world=null;canvas=null;
        }
    }
}
