using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

namespace GameLab.UI
{
    // 한 상자에서 나온 금화 한 더미
    public sealed class RunCoin : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler,
        IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public RawImage face;
        public Image shadow,shine;
        public TMP_Text amount;
        public Mesh mesh;
        public Material gold;
        LootOpening session;
        UiRoot root;
        RectTransform floor,rect;
        RunLootView local;
        Vector2 start,home,release,grip,pointer,previous,sway;
        float liftTime,bagBlend,releaseTilt;
        bool overBag;
        RectTransform Bag=>(RectTransform)session.ui.Bag.transform;
        int index,number;
        float age,flight,hover,turn,settle;
        bool held,claimed,over,ready;
        public Vector2 Position=>rect.anchoredPosition;
        public bool Available=>ready && !claimed && gameObject.activeInHierarchy;
        // X/Z 바닥 위치, Y는 쌓인 높이
        static readonly Vector3[] Stack={
            new(-26,4,9),new(19,4,10),new(0,4,-30),
            new(-11,12,6),new(29,12,2),new(-17,20,0)};

        internal void Place(LootOpening owner,int id,int grade,int value,Vector2 origin,Vector2 destination)
        {
            session=owner;
            root=owner.ui.root;
            floor=owner.ui.inventory.floor;
            index=id;
            number=grade+3;
            turn=31*id-13;
            rect=(RectTransform)transform;
            start=origin;
            home=destination;
            held=claimed=over=ready=false;
            hover=age=flight=settle=liftTime=bagBlend=releaseTilt=0;
            sway=Vector2.zero;
            face.rectTransform.anchoredPosition=Vector2.zero;
            amount.text=value+" G";
            amount.gameObject.SetActive(false);
            rect.anchoredPosition=start;
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            shadow.enabled=false;
            shine.color=Color.clear;
            face.enabled=false;
            face.rectTransform.localScale=Vector3.one;
            GetComponent<Image>().raycastTarget=false;
        }

        internal void Land()
        {
            rect.anchoredPosition=home;
            ready=true;
            GetComponent<Image>().raycastTarget=true;
            local??=new RunLootView(face,session.lootMaterial,true);
            Paint(0,0);
        }

        internal void Fly(RunLootView stage,float elapsed)
        {
            Draw(stage,elapsed,0,0);
        }

        void Paint(float lift,float roll)
        {
            local.Begin(home);
            Draw(local,float.PositiveInfinity,lift,roll);
            local.Present();
        }

        void Draw(RunLootView view,float elapsed,float lift,float roll)
        {
            var basePoint=RunLootView.Ground(home);
            float size=RunLootView.Magnification(basePoint);
            var frame=RunLootView.Pitch*Quaternion.Euler(0,turn,0);
            Vector3 Offset(int index){
                var pos=Stack[index];
                if(number==4 && index==3)pos=new Vector3(0,12,-9);
                if(number==5 && index==4)pos=new Vector3(9,12,-22);
                if(index==number-1)pos.y+=4;
                return frame*pos;
            }
            for(int i=0;i<number;i++){
                float age=elapsed-.65f-.041f*i;
                if(age<0)continue;
                float side=i%2==0?1:-1;
                float t=Mathf.Clamp01(age/(.77f+i*.017f));
                float rem=1-t;
                float bounce=Mathf.Clamp01((age-.77f-i*.017f)/.19f);
                float wobble=Mathf.Sin(bounce*Mathf.PI);
                float bank=i==number-1?24:i>=3?9:1;
                var rot=Quaternion.Euler(bank,side*bank*.6f,side*bank*.58f)*frame*Quaternion.Euler(0,63*i+turn,0);
                rot=Quaternion.Euler(side*(rem*(397+i*37)+wobble*19+roll*185),rem*179,side*rem*194)*rot;
                if(lift>0){
                    var faceUp=Quaternion.Euler(-85-sway.y*10,side*6+sway.x*13,-sway.x*5);
                    rot=Quaternion.Slerp(rot,faceUp*Quaternion.Euler(0,63*i+turn,0),lift);
                }
                float rise=Mathf.Clamp(212+i*21-(home.y+start.y)*.58f,103,342);
                float drift=side*(68+i*18);
                var spot=basePoint+(Offset(i)+RunLootView.Up*(wobble*15+lift*5+roll*65))*size;
                var p=RunLootView.Arc(start,spot,t,rise,drift);
                float scale=43f/mesh.bounds.size.x*size*Mathf.SmoothStep(.38f,1,t/.35f);
                var pose=Matrix4x4.TRS(p,rot,Vector3.one*scale)*Matrix4x4.Translate(-mesh.bounds.center);
                int above=i==0?3:i==1?4:i==2?4:5;
                Vector4 occluder=default;
                if(above<number && i<above){
                    Vector3 cap=basePoint+Offset(above)*size;
                    occluder=new Vector4(cap.x,cap.y,0,Mathf.SmoothStep(0,1,(elapsed-1.68f)/.18f)*(1-lift));
                }
                view.Submit(mesh,0,gold,pose,new Vector4(2,lift,0,0),finish:occluder,cast:!held && !claimed);
            }
        }

        void Update()=>Advance(Time.unscaledDeltaTime);

        internal void Advance(float dt)
        {
            if(!ready || local==null)return;
            if(claimed){
                flight+=dt;
                float t=Mathf.Clamp01(flight/.34f);
                var goal=(Vector2)floor.InverseTransformPoint(session.ui.inventory.counter.transform.position)+Vector2.right*121;
                rect.anchoredPosition=Vector2.Lerp(release,goal,t*t)+Vector2.up*(Mathf.Sin(Mathf.PI*t)*73);
                face.rectTransform.localScale=Vector3.one*(1-Mathf.SmoothStep(0,1,t));
                if(t>=1)gameObject.SetActive(false);
                return;
            }
            if(held){
                liftTime+=dt;
                float t=root.reduceMotion?1:Mathf.Clamp01(liftTime/InventoryDesk.Rise);
                float up=1-(1-t)*(1-t);
                float follow=1-Mathf.Pow(1-Mathf.Min(1,t*1.6f),3);
                var speed=(pointer-previous)/Mathf.Max(.008f,dt);
                previous=pointer;
                sway=root.reduceMotion?Vector2.zero:Vector2.Lerp(sway,Vector2.ClampMagnitude(speed/1380,1),1-Mathf.Exp(-17*dt));
                bagBlend=Mathf.Lerp(bagBlend,overBag?1:0,root.reduceMotion?1:1-Mathf.Exp(-24*dt));
                rect.anchoredPosition=Vector2.Lerp(grip,pointer,follow)+InventoryDesk.GripOffset(bagBlend)*up;
                hover=Mathf.SmoothStep(0,1,t);
                face.rectTransform.localScale=Vector3.one*(1+.16f*up);
                shine.color=new Color(1,.61f,.12f,.11f*up);
                Paint(hover,0);
                return;
            }
            if(settle>0){
                settle=root.reduceMotion?0:Mathf.MoveTowards(settle,0,dt*4.4f);
                float t=1-settle;
                float fall=Mathf.Clamp01(t/.71f);
                float bounce=Mathf.Sin(Mathf.PI*Mathf.InverseLerp(.71f,1,t));
                rect.anchoredPosition=Vector2.Lerp(release,home,fall*fall)+Vector2.up*(bounce*6);
                face.rectTransform.localScale=Vector3.one*(1+.16f*settle);
                hover=releaseTilt*Mathf.SmoothStep(0,1,settle);
                Paint(hover,.08f*bounce);
                if(settle==0)session.lootAudio.Play(root,RunLootAudio.Cue.Spill);
                return;
            }
            if(root.reduceMotion)return;
            age+=dt;
            bool hot=over && !root.CapturesGameInput;
            float prev=hover;
            hover=Mathf.MoveTowards(hover,hot?.28f:0,dt*5);

            float gleam=Mathf.Pow(Mathf.Max(0,Mathf.Cos(age*1.73f-index*1.3f)),16);
            shine.color=new Color(1,.64f,.15f,.025f+.045f*gleam+.14f*hover);
            if(prev==hover)return;
            face.rectTransform.anchoredPosition=Vector2.zero;
            face.rectTransform.localScale=Vector3.one*(1+.16f*hover);
            Paint(hover,0);
        }

        public void OnPointerEnter(PointerEventData e)
        {
            if(!Available || root.CapturesGameInput || session.Opening)return;
            over=true;
            amount.gameObject.SetActive(true);
        }
        public void OnPointerExit(PointerEventData e)
        {
            over=false;
            if(!held)amount.gameObject.SetActive(false);
        }
        public void OnPointerClick(PointerEventData e)
        {
            if(e.button==PointerEventData.InputButton.Left && !e.dragging && !held)Take();
        }
        void Take()
        {
            if(!Available || root.CapturesGameInput || !session.Collect(index))return;
            claimed=true;
            release=Position;
            amount.gameObject.SetActive(false);
            shadow.color=shine.color=Color.clear;
            Paint(1,0);
            GetComponent<Image>().raycastTarget=false;
            if(root.reduceMotion)gameObject.SetActive(false);
        }
        public void OnBeginDrag(PointerEventData e)
        {
            if(!Available || root.CapturesGameInput || e.button!=PointerEventData.InputButton.Left)return;
            held=true;
            settle=liftTime=bagBlend=0;
            grip=Position;
            sway=Vector2.zero;
            amount.gameObject.SetActive(true);
            root.SetDrag(Cancel);
            e.eligibleForClick=false;
            transform.SetAsLastSibling();
            session.lootAudio.Play(root,RunLootAudio.Cue.Lift);
            shadow.color=Color.clear;
            OnDrag(e);
            previous=pointer;
            Advance(0);
        }
        public void OnDrag(PointerEventData e)
        {
            if(!held)return;
            overBag=RectTransformUtility.RectangleContainsScreenPoint(Bag,e.position,e.pressEventCamera);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(floor,e.position,e.pressEventCamera,out pointer);
        }
        public void OnEndDrag(PointerEventData e)
        {
            if(!held)return;
            held=false;
            root.SetDrag(null);
            if(RectTransformUtility.RectangleContainsScreenPoint(Bag,e.position,e.pressEventCamera)){
                Take();return;
            }
            if(RectTransformUtility.RectangleContainsScreenPoint(floor,e.position,e.pressEventCamera)
                && RectTransformUtility.ScreenPointToLocalPointInRectangle(floor,e.position,e.pressEventCamera,out var point)){
                home=session.CoinSpace(index,point);
                turn+=17;
                release=Position;
                releaseTilt=hover;
                settle=1;
                over=false;
                amount.gameObject.SetActive(false);
                if(root.reduceMotion)Advance(0);
                return;
            }
            Cancel();
        }
        void Cancel()
        {
            held=over=false;
            amount.gameObject.SetActive(false);
            rect.anchoredPosition=home;
            settle=hover=0;
            sway=Vector2.zero;
            face.rectTransform.localScale=Vector3.one;
            Paint(0,0);
        }
        void OnDisable()
        {
            if(held && root)root.SetDrag(null);
            held=ready=false;
            local?.Dispose();
            local=null;
        }
    }
}
