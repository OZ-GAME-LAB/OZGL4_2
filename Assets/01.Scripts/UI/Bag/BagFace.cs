using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;
namespace GameLab.UI
{
    public sealed class BagFace : MonoBehaviour
    {
        [System.Serializable] public class Contour{
            public float left,span,width,height;
            public float[] top,bottom;
        }
        public Contour eye;
        public Image bed,iris,lid,jaw;
        public Sprite[] lids,mouth;
        public BagMotionProfile timing;
        public RectTransform target;
        public float aperture{get;private set;}
        public bool Speaking=>line!=null;
        Canvas canvas;
        BagMotion motion;
        BagPose pose;
        internal BagPose Pose=>pose;
        internal void ShowMeal(BagPose expression,float opening)
        {
            pose=expression;
            DrawEye(pose.blink);
            RefreshArt();
            jaw.sprite=mouth[Mathf.RoundToInt(Mathf.Clamp01(opening)*(mouth.Length-1))];
        }
        internal bool Directed=>target || lookHold>0;
        string line;
        TMP_Text speech;
        int index;
        // float elapsed,blinkIn,pain,lookHold;
        float elapsed,blinkIn,pain,lookHold,letterSeconds;
        Vector2 manual;
        public void Say(string value,TMP_Text text,bool instant=false){
            speech=text;
            speech.text=value??"";
            // speech.maxVisibleCharacters=instant?int.MaxValue:0;
            speech.maxVisibleCharacters=int.MaxValue;
            line=instant||string.IsNullOrEmpty(value)?null:value;
            if(line!=null){
                // 폰트와 말풍선 폭을 반영한 최종 줄 수로 한 번만 결정
                speech.ForceMeshUpdate(true);
                letterSeconds=timing.LetterSeconds(speech.textInfo.lineCount);
                speech.maxVisibleCharacters=0;
            }
            index=0;elapsed=aperture=0;jaw.sprite=mouth[0];
        }
        public void ResetPose(){
            canvas=GetComponentInParent<Canvas>()?.rootCanvas;target=null;
            motion=default;pose=default;
            blinkIn=2.8f;pain=lookHold=0;
            RefreshArt();
            DrawEye(0);
        }
        public void Hit()=>pain=.26f;
        public void Look(Vector2 point,float seconds){manual=point;lookHold=seconds;}
        float Axis(float delta,float min,float max){
            float extent=Mathf.Max(1,delta<0?-min:max);
            return Mathf.Sin(Mathf.Clamp(delta/extent,-1,1)*1.5707963f);
        }
        internal Vector2 Aim(bool cursorOnly=false){
            if(!cursorOnly && lookHold>0)return manual;
            if(!canvas)canvas=GetComponentInParent<Canvas>()?.rootCanvas;
            if(!canvas)return Vector2.zero;
            var screen=(RectTransform)canvas.transform;
            Vector2 center=screen.InverseTransformPoint(bed.rectTransform.position),p;
            if(!cursorOnly && target)p=screen.InverseTransformPoint(target.position);
            else{
                var cursor=Pointer.current;
                if(cursor==null)return Vector2.zero;
                var cam=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
                if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(screen,cursor.position.ReadValue(),cam,out p)||!screen.rect.Contains(p))return Vector2.zero;
            }
            var rect=screen.rect;var d=p-center;
            return new Vector2(Axis(d.x,rect.xMin-center.x,rect.xMax-center.x),-Axis(d.y,rect.yMin-center.y,rect.yMax-center.y));
        }
        internal Vector2 FollowItem(Vector3 world){
            if(!canvas)canvas=GetComponentInParent<Canvas>()?.rootCanvas;
            if(!canvas)return Aim();
            var screen=canvas.transform;
            var delta=screen.InverseTransformPoint(world)-screen.InverseTransformPoint(bed.rectTransform.position);
            return new Vector2((float)System.Math.Tanh(delta.x/330f),-(float)System.Math.Tanh(delta.y/330f));
        }
        void EyeLimits(float t,out float top,out float bottom){
            float f=t*(eye.top.Length-1);
            int a=(int)f,b=Mathf.Min(a+1,eye.top.Length-1);
            top=Mathf.Lerp(eye.top[a],eye.top[b],f-a);
            bottom=Mathf.Lerp(eye.bottom[a],eye.bottom[b],f-a);
        }
        internal bool HitsEye(Vector2 screenPoint){
            var box=bed.rectTransform;
            var cam=bed.canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:bed.canvas.worldCamera;
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(box,screenPoint,cam,out var p))return false;
            var uv=Rect.PointToNormalized(box.rect,p);
            float t=(uv.x-eye.left)/eye.span;
            if(t<0 || t>1 || !box.rect.Contains(p))return false;
            EyeLimits(t,out float top,out float bottom);
            float y=1-uv.y;
            return y>=top && y<=bottom;
        }
        void DrawEye(float shut){
            // 눈꼬리가 좁아질수록 상하 이동 폭을 줄인다. 위아래를 봐도 동공 중심이 가죽 뒤로 빠지지 않는다.
            var size=bed.rectTransform.sizeDelta;
            var pupil=iris.rectTransform;
            var radius=pupil.sizeDelta*.5f;
            var edge=radius*(1+pose.magnify);
            float reach=Mathf.Min(.305f,.5f-edge.x/(size.x*eye.span));
            float t=.5f+Mathf.Max(0,reach)*Mathf.Clamp(pose.gaze.x,-1,1);
            EyeLimits(t,out float top,out float bottom);
            float height=(bottom-top)*size.y;
            float travel=Mathf.Clamp(height*.5f-edge.y*.29f,0,height*.32f);
            float x=(eye.left+eye.span*t)*size.x;
            float y=(top+bottom)*.5f*size.y+travel*Mathf.Clamp(pose.gaze.y,-1,1);
            pupil.anchoredPosition=new Vector2(x-radius.x,radius.y-y);
            var art=lids[Mathf.RoundToInt(Mathf.Clamp01(shut)*(lids.Length-1))];
            if(lid.sprite!=art)lid.sprite=art;
        }
        float Duration(char c)=>c=='…'?.16f:letterSeconds*(char.IsWhiteSpace(c)?.45f:char.IsPunctuation(c)?1.8f:1f);
        static float Weight(char c){
            if(char.IsWhiteSpace(c)||char.IsPunctuation(c))return 0;
            if(c<'가'||c>'힣')return .58f;
            int vowel=(c-'가')/28%21;
            return vowel switch {0 or 2 or 4 or 6=>1,8 or 12 or 13 or 17=>.6f,18 or 20=>.36f,_=>.76f};
        }
        void RefreshArt(){
            iris.SetVerticesDirty();
            lid.SetVerticesDirty();
            jaw.SetVerticesDirty();
        }
        internal void Tick(float dt,bool reduced,BagPose goal,bool acting){
            lookHold-=dt;pain-=dt;
            AdvanceSpeech(dt,reduced);
            if(reduced){
                motion=default;
                if(!pose.Resting)RefreshArt();
                pose=default;
            }else{
                blinkIn=acting?2.8f:blinkIn-dt;
                if(blinkIn < -timing.blinkSeconds)blinkIn=4.1f;
                goal.blink=Mathf.Max(goal.blink,Mathf.Max(BagPose.Blink(-blinkIn,0,timing.blinkSeconds),pain/.26f*.94f));
                goal.mouth=Mathf.Max(goal.mouth,aperture);
                bool resting=pose.Resting;
                motion.Follow(ref pose,goal,dt,timing.lookSmoothing);
                if(!resting || !pose.Resting)RefreshArt();
            }
            DrawEye(pose.blink);
            jaw.sprite=mouth[Mathf.RoundToInt(Mathf.Clamp01(pose.mouth*1.38f)*(mouth.Length-1))];
        }
        void AdvanceSpeech(float dt,bool reduced){
            if(line==null)return;
            elapsed+=dt;
            while(index<line.Length&&elapsed>=Duration(line[index]))elapsed-=Duration(line[index++]);
            if(index==line.Length||reduced){
                speech.maxVisibleCharacters=int.MaxValue;line=null;aperture=0;
            }else{
                if(speech.maxVisibleCharacters!=index+1)speech.maxVisibleCharacters=index+1;
                aperture=Weight(line[index])*Mathf.Sin(Mathf.PI*elapsed/Duration(line[index]));
            }
        }
    }
}
