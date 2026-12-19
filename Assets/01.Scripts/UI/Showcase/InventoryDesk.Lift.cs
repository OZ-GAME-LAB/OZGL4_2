using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    public sealed partial class InventoryDesk
    {
        readonly struct LiftStart
        {
            public readonly Vector3 position;
            public readonly Quaternion rotation;
            public readonly Vector2 size;
            public readonly BagItem item;

            public LiftStart(InventoryPickButton pick)
            {
                position=pick.transform.position;
                rotation=pick.surface.Rotation;
                size=pick.icon.rectTransform.sizeDelta*pick.transform.localScale.x;
                item=pick.Item;
            }

            public LiftStart(InventoryFloorArt grip,BagItem held)
            {
                position=grip.transform.position;
                rotation=grip.Rotation;
                size=((RectTransform)grip.transform).rect.size;
                item=held;
            }

            public LiftStart(BagItemView view)
            {
                var icon=view.icon.rectTransform;
                position=icon.position;
                rotation=icon.localRotation;
                size=Fit(icon.rect.size,view.icon.sprite);
                item=view.entry.source;
            }
        }

        InventoryFloorArt lifted;
        Image liftIcon,targetIcon;
        ItemAppearance liftArt;
        LiftStart initial;
        enum Motion { Hand, Pickup, Place }
        Motion motion;
        bool InFlight=>motion!=Motion.Hand;
        float liftTime,angle,angularSpeed,startAngle;
        Vector2 lastPointer,sway;
        float gridBlend;
        internal const float Rise=.19f;
        const float Flight=.44f, SetDown=.14f;
        // Keep the grip 40 pixels from the pointer at Full HD, including both axes.
        static readonly Vector2 BagGripOffset=Vector2.one.normalized*40f;
        internal static Vector2 GripOffset(float blend)=>Vector2.Lerp(new Vector2(0,55.2f),BagGripOffset,blend);
        public bool Lifting=>targetIcon && (InFlight || liftTime<Rise);
        public InventoryFloorArt Lifted=>lifted;

        static Vector2 Fit(Vector2 box,Sprite sprite)
        {
            float ratio=sprite.rect.width/sprite.rect.height;
            return Vector2.Min(box,new Vector2(box.y*ratio,box.x/ratio));
        }

        bool linkOnArrival;
        void FlyToBag(LiftStart start,Motion path,bool newLink)
        {
            foreach(var view in Grid.Items){
                if(!view.gameObject.activeSelf || view.entry.source!=start.item)continue;
                BeginLift(start,view.icon,path);
                if(targetIcon)linkOnArrival=newLink;
                else PlaceSound(start.item,newLink);
                return;
            }
            PlaceSound(start.item,newLink);
        }

        void SetDownInBag(BagItem item,bool newLink)
        {
            if(lifted && initial.item==item)FlyToBag(new LiftStart(lifted,item),Motion.Place,newLink);
            else PlaceSound(item,newLink);
        }

        void BeginLift(LiftStart start,Image target,Motion path=Motion.Hand)
        {
            FinishLift();
            if(!target || (path!=Motion.Hand && Show.root.reduceMotion))return;
            liftArt=library.Find(start.item.Data);
            if(!liftArt?.model || !liftArt.modelMaterial)return;
            if(!lifted){
                lifted=Instantiate(picks[0].surface,Show.root.dragLayer,false);
                liftIcon=lifted.GetComponent<Image>();
                liftIcon.raycastTarget=false;
                var rect=liftIcon.rectTransform;
                rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.one*.5f;
                rect.localScale=Vector3.one;
                rect.localRotation=Quaternion.identity;
            }
            initial=start;
            motion=path;
            targetIcon=target;
            // Only hide the final icon during flight. The slot and the independent preview stay visible.
            if(InFlight)targetIcon.canvasRenderer.SetAlpha(0);
            lifted.gameObject.SetActive(true);
            lifted.transform.SetAsLastSibling();
            lifted.model.gameObject.SetActive(true);
            lifted.InWorld=false;
            lifted.Focus(false);
            liftIcon.enabled=true;
            liftIcon.sprite=liftArt.sprite;
            liftIcon.material=null;
            lifted.model.SetEffect(library.Effect(start.item.Enhancement,Show.root.reduceMotion));
            liftIcon.color=Color.white;
            lastPointer=Grid.PointerCenter;
            gridBlend=Grid.OverGrid?1:0;
            sway=Vector2.zero;
            startAngle=angle=InFlight?0:Grid.PreviewDegrees;
            angularSpeed=liftTime=0;
            AnimateLift(0);
        }

        void AnimateLift(float dt)
        {
            if(!targetIcon || !targetIcon.gameObject.activeInHierarchy){FinishLift();return;}
            bool reduced=Show.root.reduceMotion;
            liftTime+=dt;
            var layer=Show.root.dragLayer;
            Vector2 start=layer.InverseTransformPoint(initial.position);
            float t=reduced?1:Mathf.Clamp01(liftTime/Rise);
            float up=1-(1-t)*(1-t);
            float turn=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,1,t));
            Vector2 center,size;
            Quaternion rotation;
            float height;
            float duration=motion==Motion.Place?SetDown:Flight;
            if(InFlight){
                var goal=targetIcon.rectTransform;
                Vector2 end=layer.InverseTransformPoint(goal.TransformPoint(goal.rect.center));
                bool placing=motion==Motion.Place;
                float fly=Mathf.SmoothStep(0,1,Mathf.InverseLerp(placing?0:.09f,duration,liftTime));
                // Keep clearance until the last third of the arc, then tighten the shadow on contact.
                height=(placing?1:up)*(1-fly*fly);
                center=Vector2.Lerp(start,end,fly);
                if(!placing)center+=Vector2.up*(height*46.8f+Mathf.Sin(fly*Mathf.PI)*34.8f);
                size=Vector2.Lerp(initial.size,Fit(goal.rect.size,targetIcon.sprite),fly);
                if(!placing)size*=1+.1f*height;
                var front=placing?initial.rotation:Quaternion.Slerp(initial.rotation,Quaternion.identity,turn);
                rotation=Quaternion.Slerp(front,goal.localRotation,fly);
            }else{
                // The grip tracks the pointer, never the snapped cell. Only the orientation carries inertia.
                var pointer=Grid.PointerCenter;
                var speed=(pointer-lastPointer)/Mathf.Max(.008f,dt);
                lastPointer=pointer;
                sway=Vector2.Lerp(sway,Vector2.ClampMagnitude(speed/1380f,1),1-Mathf.Exp(-17*dt));
                angle=reduced?Grid.PreviewDegrees:Mathf.SmoothDamp(angle,Grid.PreviewDegrees,ref angularSpeed,.061f,Mathf.Infinity,dt);
                if(Mathf.Abs(angle-Grid.PreviewDegrees)<.08f){angle=Grid.PreviewDegrees;angularSpeed=0;}
                var bounds=liftArt.model.bounds.size;
                gridBlend=Mathf.Lerp(gridBlend,Grid.OverGrid?1:0,reduced?1:1-Mathf.Exp(-24*dt));
                float natural=Mathf.Max(98.4f,liftArt.floorLength*1.08f);
                var footprint=targetIcon.rectTransform.sizeDelta;
                float bagSize=Mathf.Max(footprint.x,footprint.y)*1.06f;
                float length=Mathf.Lerp(natural,Mathf.Clamp(Mathf.Min(natural,bagSize),66f,189.6f),gridBlend);
                var heldSize=new Vector2(bounds.x,bounds.y)*(length/Mathf.Max(bounds.x,bounds.y));
                height=up;
                // Above the bag, move the grip aside so the cursor and the destination stay readable.
                float follow=1-Mathf.Pow(1-Mathf.Min(1,t*1.6f),3);
                var offset=GripOffset(gridBlend);
                center=Vector2.Lerp(start,pointer,follow)+offset*up;
                size=Vector2.Lerp(initial.size,heldSize,up);
                var tilt=reduced?Quaternion.identity:Quaternion.Euler(-sway.y*10,sway.x*13,-sway.x*4);
                var front=Quaternion.Slerp(initial.rotation,Quaternion.Euler(0,0,startAngle),turn);
                rotation=tilt*front*Quaternion.Euler(0,0,angle-startAngle);
                Vector2 x=rotation*Vector3.right,y=rotation*Vector3.up;
                var half=(new Vector2(Mathf.Abs(x.x),Mathf.Abs(x.y))*size.x+
                    new Vector2(Mathf.Abs(y.x),Mathf.Abs(y.y))*size.y)*.5f+Vector2.one*6f;
                center=Vector2.Max(layer.rect.min+half,Vector2.Min(layer.rect.max-half,center));
            }
            liftIcon.rectTransform.anchoredPosition=center;
            liftIcon.rectTransform.sizeDelta=size;
            lifted.Pose(rotation,Mathf.Clamp(size.magnitude*.042f,4.8f,12f),size,liftArt,height*(InFlight?86.4f:Mathf.Lerp(86.4f,50.4f,gridBlend)));
            if(InFlight && liftTime>=duration){
                PlaceSound(initial.item,linkOnArrival);
                FinishLift();
            }
        }

        void FinishLift()
        {
            if(InFlight && targetIcon)targetIcon.canvasRenderer.SetAlpha(1);
            targetIcon=null;
            linkOnArrival=false;
            motion=Motion.Hand;
            if(lifted)lifted.gameObject.SetActive(false);
        }

        void LateUpdate()=>AdvancePresentation(Time.unscaledDeltaTime);
        public void AdvancePresentation(float delta)
        {
            AdvanceFeedback(delta);
            UpdateLinks(delta);
            if(Sorting && Stage){
                bool falling=Stage.Falling;
                Stage.Tick(picks,delta);
                if(hovered && hovered.isActiveAndEnabled && Show.tooltip.panel.gameObject.activeSelf &&
                   (falling || hovered.Extent!=tooltipExtent))
                    PositionTooltip(hovered);
            }
            if(targetIcon)AnimateLift(delta);
            feeding.Tick(delta);
        }
        void OnDisable()
        {
            feeding.Cancel();
            FinishRewardFade();
            ResetFeedback();
            FinishLift();
            if(Stage)Stage.Release();
            Stage=null;
        }
        void OnDestroy()
        {
            feeding.Release();
            if(fadingFloor)Destroy(fadingFloor.gameObject);
            if(lifted)Destroy(lifted.gameObject);
        }
    }
}
