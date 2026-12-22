using UnityEngine;

namespace GameLab.UI
{
    // 가죽과 장식이 공유하는 가방 좌상단 기준 좌표
    internal sealed class BagDeformation
    {
        // BagMotionProfile.tracks와 TalkingBag.joints 순서
        enum Joint { Face, LeftWing, RightWing, Buckle, Key, Star, Tassel, Medal, Zip, LeftFoot, RightFoot, Clasp }

        const float Center = TalkingBag.OpenWidth * .5f;
        const float SwingGain = 1.06f;
        readonly BagLeather[] panels;
        readonly BagMotionProfile profile;
        readonly RectTransform[] joints;
        readonly Vector2[] anchors;
        readonly float[] angles;
        readonly RectTransform eye, mouth;
        readonly Vector2 eyeHome, mouthHome, medalPivot;
        readonly float facePivot;

        float side, heave, glide, flutter, faceSin, faceCos, medalSin, medalCos, pinch;
        bool moving, reduced;
        internal float ShoulderSpan { get; set; } = 224;
        internal bool SplitFittings { get; set; }
        internal bool SeparateMedal { get; set; }
        internal BagSway Sway { get; set; }
        internal float BodyTop { get; }
        internal float HemOffset { get; private set; }
        internal float Fold { get; private set; }
        internal float PocketTop => BodyTop + TalkingBag.FoldTravel - Fold;
        internal float Slide { get; private set; } = .34f;

        public BagDeformation(TalkingBag bag)
        {
            profile = bag.style.bag;
            joints = bag.joints;
            angles = new float[joints.Length];
            anchors = new Vector2[joints.Length];
            for (int i=0; i<joints.Length; i++) anchors[i] = joints[i].anchoredPosition;
            eye = bag.face.bed.rectTransform;
            mouth = bag.face.jaw.rectTransform;
            eyeHome = eye.anchoredPosition;
            mouthHome = mouth.anchoredPosition;
            facePivot = -anchors[(int)Joint.Face].y;
            medalPivot = ToCanvas(anchors[(int)Joint.Medal]);
            BodyTop = -bag.body.anchoredPosition.y;
            panels = bag.rig.GetComponentsInChildren<BagLeather>(true);
            foreach (var panel in panels) panel.Bind(this);
            SetFold(TalkingBag.FoldTravel - bag.body.rect.height);
        }

        static Vector2 ToCanvas(Vector2 p) => new Vector2(p.x, -p.y);
        static float Ease(float value, float start, float end)
        {
            float u = Mathf.Clamp01((value-start)/(end-start));
            return u*u*(3-2*u);
        }

        internal void SetFold(float shift)
        {
            Fold = Mathf.Clamp(shift, 0, TalkingBag.FoldTravel);
            Slide = Mathf.Lerp(.34f, 1, Ease(Fold, 0, 245));
            pinch = 6 * Ease(Fold, 0, 68);
            moving = true;
        }

        public void Reset()
        {
            for (int i=0; i<joints.Length; i++){
                joints[i].anchoredPosition = anchors[i];
                joints[i].localRotation = Quaternion.identity;
            }
            eye.anchoredPosition = eyeHome;
            mouth.anchoredPosition = mouthHome;
            eye.localRotation = mouth.localRotation = Quaternion.identity;
            moving = true;
        }

        public void Sample(float time, Vector2 recoil, bool reduce, float reactionTime, float strength,
            float placementTime, float impulse, float aperture, float landing, in BagPose expression)
        {
            bool active = !reduce && (reactionTime < 1.15f || placementTime < .8f || landing < 1);
            if (reduce && reduced && !moving) return;

            // 밑단 착지 뒤 가죽과 장식의 서로 다른 감쇠
            float breath = reduce ? 0 : Mathf.Sin(time * 1.58f) + .23f * Mathf.Sin(time * 2.83f);
            HemOffset = reduce || landing >= 1 ? 0 : 9.5f * Mathf.Exp(-6.6f*landing) * Mathf.Sin(21*landing);
            for (int i=0; i<angles.Length; i++){
                var track = profile.tracks[i];
                float phase = (reactionTime-track.delay)/track.seconds;
                float wave = reduce || phase<0 || phase>=1 ? 0 :
                    Mathf.Sin(phase*Mathf.PI*3.35f)*(1-phase)*(1-phase)*strength;
                // 배치 반동은 공격·피격과 별도로 감쇠
                if (!reduce && placementTime<.8f && !track.vertical && Mathf.Abs(track.degrees)>6){
                    float t = Mathf.Max(0, placementTime-track.delay);
                    wave += impulse*Mathf.Exp(-7.5f*t)*Mathf.Sin(t*19);
                }
                var joint = (Joint)i;
                if (!reduce && joint is Joint.Key or Joint.Tassel or Joint.Star or Joint.Medal or Joint.Zip)
                {
                    float lag = (i % 3) * .026f + track.delay;
                    float period = .82f / Mathf.Max(.4f, track.seconds);
                    float t = Mathf.Max(0, landing - lag);
                    if (landing < 1)
                        wave += .52f * Mathf.Exp(-4.8f*t) * Mathf.Sin((11+3*period)*t) * (1-Ease(landing,.78f,1));
                    float idle = Mathf.Sin(time*(1.26f+.21f*period) - i*.34f) + .38f*Mathf.Sin(time*2.38f + i);
                    wave += idle * .089f;
                }
                angles[i] = track.degrees*wave;
            }

            float tilt = Angle(Joint.Face) + .28f * breath - .09f * HemOffset + expression.lean;
            faceSin = Mathf.Sin(tilt*Mathf.Deg2Rad);
            faceCos = Mathf.Cos(tilt*Mathf.Deg2Rad)-1;
            medalSin = Mathf.Sin(Angle(Joint.Medal)*Mathf.Deg2Rad);
            medalCos = Mathf.Cos(Angle(Joint.Medal)*Mathf.Deg2Rad)-1;
            side = recoil.x*.16f;
            heave = recoil.y*.1f - 2.48f*breath + .48f*HemOffset - expression.rise;
            glide = reduce ? 0 : 1.16f*Mathf.Sin(time*1.87f)-1.14f*Angle(Joint.LeftWing);
            flutter = reduce ? 0 : 1.18f*Mathf.Sin(time*2.3f+.4f)+.50f*Angle(Joint.RightWing);

            Sway?.Sample(time,Fold,HemOffset,recoil,reduce);
            Attach(eye, eyeHome, tilt);
            Attach(mouth, mouthHome, tilt);
            Attach(Joint.Zip, Angle(Joint.Zip)+tilt+expression.zip-(reduce ? 0 : aperture*7));
            joints[(int)Joint.Zip].anchoredPosition+=new Vector2(-.34f*expression.mouth,expression.smile*1.8f-.57f*expression.mouth);
            Attach(Joint.Buckle, tilt+Angle(Joint.RightWing)*.58f);
            float keyAngle=Angle(Joint.Key)*SwingGain+expression.key;
            if(SplitFittings){
                // Only the lower half of the bell or shackle is a separate sprite.
                // Pivot where the cut meets the flap, not at the ordinary keyring.
                var home=ToCanvas(anchors[(int)Joint.Key]);
                var pin=new Vector2(home.x,BodyTop-2);
                var key=joints[(int)Joint.Key];
                key.localRotation=Quaternion.Euler(0,0,keyAngle*.16f);
                key.anchoredPosition=ToCanvas(Warp(pin))+(Vector2)(key.localRotation*(Vector3)ToCanvas(home-pin));
            }else Attach(Joint.Key,keyAngle);
            Attach(Joint.Star, Angle(Joint.Star)*SwingGain+expression.star, Fold*Slide);
            Attach(Joint.Tassel, Angle(Joint.Tassel)*SwingGain+expression.tassel);

            bool all = moving || active || reduced!=reduce || (Sway!=null && !reduce);
            foreach (var panel in panels) panel.Refresh(all);
            moving = active;
            reduced = reduce;
        }

        float Angle(Joint joint) => angles[(int)joint];
        void Attach(Joint joint, float degrees, float lift=0) =>
            Attach(joints[(int)joint], anchors[(int)joint]+Vector2.up*lift, degrees);

        void Attach(RectTransform target, Vector2 home, float degrees)
        {
            target.anchoredPosition = ToCanvas(Warp(ToCanvas(home)));
            target.localRotation = Quaternion.Euler(0, 0, degrees);
        }

        // 얼굴은 마나 띠에서 고정하고 가방 옆면을 따라 반동 전달
        internal Vector2 Warp(Vector2 point, bool medal=false)
        {
            float x = point.x-Center, y = point.y;
            float rim = Ease(Mathf.Abs(x), 143, 229);
            float dx, dy;
            if (y<218){
                float lip = 1-Ease(y, 174, 218);
                float crown = 1-Ease(y, 43, 181);
                float wing = Angle(x<0 ? Joint.LeftWing : Joint.RightWing)*rim*
                    (1-Ease(y,160,301))*(1-Ease(y,169,214));
                dx = (x*faceCos+(y-facePivot)*faceSin+side)*lip+crown*glide+wing*(y-90)*.014f;
                dy = (-x*faceSin+(y-facePivot)*faceCos+heave)*lip+
                    crown*(flutter+glide*x*.006f)-wing*(x-Mathf.Sign(x)*149)*.012f;
            } else {
                float bottom = PocketTop;
                float t = Mathf.Clamp01((y-BodyTop)/Mathf.Max(1, bottom-BodyTop));
                float bulge = Mathf.Sin(t*Mathf.PI);
                // 마스크 끝선은 고정하고 하단 가죽과 버튼에만 착지 반동 적용
                float roll = Ease(y-bottom, 0, 56);
                float foot = Angle(x<0 ? Joint.LeftFoot : Joint.RightFoot);
                dx = bulge*side*(.50f+.50f*rim)+roll*foot*rim*.9f;
                dy = rim*bulge*(Angle(Joint.LeftWing)-Angle(Joint.RightWing))*.27f+
                    roll*(-Angle(Joint.Clasp)+rim*(x<0 ? foot : -foot)*1.1f) +
                    HemOffset*Ease(y-bottom,0,42);
                // Carry the rolled edge across the seam. A hard stop on a single
                // vertex row leaves a step between the gusset and the lower panel.
                if (SeparateMedal && pinch>0){
                    float rollIn=Ease(y,BodyTop-20,BodyTop+4)*(1-Ease(bottom-y,0,54));
                    float rollOut=1-Ease(y-bottom,0,28);
                    dx-=Mathf.Sign(x)*rim*pinch*rollIn*rollOut;
                }
                else if (y>=BodyTop && y<=bottom+.6f && Fold>1)
                    dx -= Mathf.Sign(x)*rim*pinch*(1-Ease(bottom-y,0,54));
            }

            Sway?.Offset(x,y,PocketTop,ref dx,ref dy);
            // In the wardrobe the fittings are independent. A medal may pivot
            // around its moving pin, but its inertia must never tug on a skin's UVs.
            if (SeparateMedal){
                if (!medal) return point+new Vector2(dx,dy);
                if(SplitFittings){
                    // Match the baked upper half through the overlapping four
                    // units, then let only the dangling edge lag behind.
                    float free=Mathf.Max(0,y-BodyTop);
                    var anchor=Warp(point-Vector2.up*free);
                    return anchor+new Vector2(.22f*free*medalSin,free);
                }
                var arm = point-medalPivot;
                return Warp(medalPivot)+arm+new Vector2(medalCos*arm.x+medalSin*arm.y,
                                                        medalCos*arm.y-medalSin*arm.x);
            }
            // 왼쪽 가죽에 그려진 동전과 사슬의 경계
            if (medal || (x<-174 && y>137 && y<266)){
                var v = point-medalPivot;
                var swing = new Vector2(medalCos*v.x+medalSin*v.y, medalCos*v.y-medalSin*v.x);
                float chain = Ease(y,137,187)*(1-Ease(x,-206,-174))*(1-Ease(y,222,266));
                dx += swing.x*chain;
                dy += swing.y*chain*(1-Ease(y,221,246));
                if (medal){
                    float rigid = Ease(y,180,221)*Mathf.Max(Ease(point.x,26,43),Ease(y,216,236));
                    return point+Vector2.Lerp(new Vector2(dx,dy), swing, rigid);
                }
            }
            return point+new Vector2(dx,dy);
        }
    }
}
