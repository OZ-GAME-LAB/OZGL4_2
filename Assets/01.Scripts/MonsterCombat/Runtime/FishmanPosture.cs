using UnityEngine;
using Move = OZGL4.Monsters.EncounterSet.Move;

namespace OZGL4.Monsters
{
    // 이 프리팹에서 지정한 세부 자세만 원본 샘플 위에 반영한다.
    // 진입과 복귀는 연출 경로에만 적용한다. 발사·직격·공통 피격은 기존 전투 코드가 소유한다.
    [System.Serializable]
    internal sealed class FishmanPosture
    {
        [SerializeField, Range(0, 1)] float weight;
        [SerializeField] float[] lift;
        [System.Serializable]
        struct Windup
        {
            public float frame;
            public Vector3 hips, step;
            public Quaternion spine, head, arm, elbow, hand, reach, forearm, palm;
        }
        [SerializeField] Windup[] windup;

        Transform face, hips, head, neck, spine, left, right, handL, handR, fingerL, fingerR;
        Move role;
        float size, begin, phase;
        bool anchored, landed, home;
        Vector3 footL, footR, front, landing, settle, shaft;
        Quaternion armRest, elbowRest, wristRest;

        internal bool Bind(Transform root, Transform facing, Move action, float scale)
        {
            if (weight <= 0 || !root || !facing || scale < .001f) return false;
            if (action == Move.Hit && (lift == null || lift.Length < 2)) return false;
            if (action == Move.Stone && (windup == null || windup.Length < 2)) return false;
            if (action != Move.Hit && action != Move.Stone && action != Move.Drain &&
                action != Move.Double && action != Move.Taunt && action != Move.Heal6) return false;
            face = facing;
            size = scale;
            role = action;
            foreach (var node in root.GetComponentsInChildren<Transform>(true))
            {
                switch (node.name)
                {
                    case "Hips": hips = node; break;
                    case "Spine": spine = node; break;
                    case "Head": head = node; break;
                    case "LeftFoot": left = node; break;
                    case "RightFoot": right = node; break;
                    case "f_Left_C1": fingerL = node; break;
                    case "f_Right_C1": fingerR = node; break;
                    case "LeftHand": handL = node; break;
                    case "RightHand": handR = node; break;
                }
            }
            neck = head && head.parent && head.parent.name.Contains("Neck") ? head.parent : null;
            Reset();
            return hips && spine && head && left && right && handL && handR;
        }

        internal void Reset()
        {
            begin = 0;
            phase = 0;
            anchored = landed = home = false;
        }

        static float Ease(float a, float b, float t) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));
        static float Peak(float a, float b, float c, float t) => Ease(a, b, t) * Ease(c, b, t);
        Vector3 Offset(float x, float y, float z) => face.rotation * (size * new Vector3(x, y, z));
        static void Plant(Transform foot, Vector3 target, Vector3 guide)
            => MonsterFooting.Bend(foot, target, foot.rotation, guide);

        // 손 사이 물방울과 손목이 한 궤도를 타되 발을 고정하는 건 모으는 순간에 한한다.
        internal Vector3 Cradle(Vector3 center, float strength)
        {
            float k = Mathf.Clamp01(strength * weight);
            if (role != Move.Drain || k < .001f) return Vector3.zero;
            var l = left.position;
            var r = right.position;
            var pivot = hips.position;
            var turn = Quaternion.AngleAxis(-10*k, face.up) * Quaternion.AngleAxis(14*k, face.right);
            var shift = Offset(-.018f, -.020f, .154f)*k;
            var root = pivot + shift;
            hips.position = root;
            var lk = left.parent.position - left.parent.parent.position + Offset(-.035f, 0, .149f)*k;
            var rk = right.parent.position - right.parent.parent.position + Offset(.035f, 0, .149f)*k;
            Plant(left, l, lk);
            Plant(right, r, rk);
            spine.rotation = turn * spine.rotation;
            head.rotation = Quaternion.AngleAxis(3*k, face.forward) * Quaternion.AngleAxis(-k, face.right) * head.rotation;

            var next = root + turn * (center - pivot) + Offset(-.018f, .083f, .025f)*k;
            float gap = Vector3.Dot(head.position - next, face.up)/size;
            next += Offset(0, -.96f, .23f) * (k * Mathf.Max(0, .302f - gap));
            var hands = Quaternion.AngleAxis(-14.84f*k, face.right);
            // Spine의 회전축과 골반 중심의 차이만큼 손을 되돌린다.
            var bias = root + turn*(spine.position - root) - spine.position;
            var oldBall = root + turn*(center - pivot);
            var a = next + hands*(handL.position + bias - oldBall) + k*Offset(.007f, .017f, .018f);
            var b = next + hands*(handR.position + bias - oldBall) + k*Offset(.009f, 0, -.004f);
            a += Offset(.005f, .013f, .002f) * (k * Ease(.03f, .13f, (next.y-a.y)/size));
            b += Offset(-.005f, .013f, .002f) * (k * Ease(.03f, .13f, (next.y-b.y)/size));
            Vector3 biasHands = Vector3.zero;
            for (int j = 0; j < 2; j++)
            {
                biasHands += Excess(handR, b - biasHands, k);
                biasHands += Excess(handL, a - biasHands, k);
            }
            PlantHand(handL, a - biasHands, hands, k, -1);
            PlantHand(handR, b - biasHands, hands, k, 1);
            return next - biasHands - center;
        }

        static Vector3 Excess(Transform hand, Vector3 target, float k)
        {
            var elbow = hand.parent;
            var shoulder = elbow.parent.position;
            float span = (elbow.position - shoulder).magnitude + (hand.position - elbow.position).magnitude;
            var axis = target - shoulder;
            return axis.normalized * Mathf.Max(0, axis.magnitude - span*(1 - .028f*k));
        }

        void PlantHand(Transform hand, Vector3 to, Quaternion rotation, float k, float side)
        {
            var elbow = hand.parent;
            var pole = elbow.position - elbow.parent.position + k*Offset(side*.043f, -.048f, -.033f);
            MonsterFooting.Bend(hand, to, rotation*hand.rotation, pole);
        }

        // 돌의 이탈 직전에는 원본과 같은 자세가 되고 복귀 막바지에 대기로 섞인다.
        void Throw(float t, float end, float blend)
        {
            if (t > windup[windup.Length-1].frame)
            {
                blend *= Ease(end-16, end, t);
                t = 0;
            }
            if (blend < .001f) return;
            int j = 1;
            while (j < windup.Length-1 && t > windup[j].frame) j++;
            ref var a = ref windup[j-1];
            ref var b = ref windup[j];
            float f = Mathf.InverseLerp(a.frame, b.frame, t);
            var l = left.position;
            var r = right.position + face.rotation*Vector3.Lerp(a.step, b.step, f)*(blend*size);
            var start = face.rotation;
            var inv = Quaternion.Inverse(start);
            Quaternion Delta(Quaternion p, Quaternion q)
                => start * Quaternion.Slerp(Quaternion.identity, Quaternion.Slerp(p, q, f), blend) * inv;

            var gaze = Delta(a.head, b.head)*head.rotation;
            var elbowL = handL.parent;
            var elbowR = handR.parent;
            var armL = elbowL.parent;
            var armR = elbowR.parent;
            var upperL = Delta(a.arm, b.arm)*armL.rotation;
            var lowerL = Delta(a.elbow, b.elbow)*elbowL.rotation;
            var wristL = Delta(a.hand, b.hand)*handL.rotation;
            var upperR = Delta(a.reach, b.reach)*armR.rotation;
            var lowerR = Delta(a.forearm, b.forearm)*elbowR.rotation;
            var wristR = Delta(a.palm, b.palm)*handR.rotation;
            hips.position += start * Vector3.Lerp(a.hips, b.hips, f) * (blend*size);
            spine.rotation = Delta(a.spine,b.spine)*spine.rotation;
            head.rotation = gaze;
            armL.rotation = upperL;
            elbowL.rotation = lowerL;
            handL.rotation = wristL;
            armR.rotation = upperR;
            elbowR.rotation = lowerR;
            handR.rotation = wristR;
            Plant(left, l, face.forward - .57f*face.right);
            Plant(right, r, face.forward + .62f*face.right);
        }



        [SerializeField] FishmanArt approachArt;
        FishmanArt.Take sharedStep;
        float travelFrame, travelBlend;

        internal void Begin(MonsterAppearance view, FishmanArt.Take take)
        {
            landed = home = false;
            sharedStep = null;
            travelBlend = 0;
            if (role != Move.Double || !approachArt || take.contact < 0 || take.release >= 0) return;
            var step = approachArt.attack;
            if (step != null && step.clip && step.path != null && step.contact >= 0 && step.contact < step.path.Length &&
                step.advance != null && step.advance.Length == step.path.Length && lift != null &&
                lift.Length == step.path.Length && view.AddPresentationClip(step.clip))
                sharedStep = step;
        }

        // 같은 회피와 백점프를 기존 그래프의 이동 트랙으로 읽는다.
        // 공격 준비로 넘어갈 때와 두 타격 사이에는 원래 공격 트랙의 가중치를 온전히 돌려준다.
        internal void Travel(FishmanArt.Take take, float t, Vector3 delta, ref Vector3 path,
            ref AnimationClip clip, ref float time, ref float mix, ref float action)
        {
            if (sharedStep == null) return;
            const float arrive = 34f;
            float homeAt = take.Last - 18;
            float outWeight = Ease(homeAt-34, homeAt-23, t);
            float inWeight = Ease(44f, arrive-3f, t);
            travelBlend = Mathf.Max(outWeight,inWeight)*weight;
            if (travelBlend <= 0) return;
            travelFrame = inWeight > 0 ? t * 32 / arrive : 92 + (t-homeAt);
            travelFrame = Mathf.Clamp(travelFrame,0,sharedStep.Last);
            var goal = take.Travel(take.contact,delta);
            var correction = goal - sharedStep.path[sharedStep.contact];
            var stride = sharedStep.Travel(travelFrame,correction);
            path = Vector3.Lerp(path,stride,travelBlend);
            clip = sharedStep.clip;
            time = travelFrame/FishmanArt.FramesPerSecond;
            // 남은 대기 비중을 직접 더한다. 1 - action을 다시 빼면 반올림으로 이동 비율이 1을 넘어 대기 자세가 중복된다.
            float idle = 1f - action;
            float travel = action * travelBlend;
            action -= travel;
            mix = travel / Mathf.Max(.0001f, idle + travel);
        }

        float Elevation(float t)
        {
            int n = Mathf.Clamp((int)t,0,lift.Length-1);
            return Mathf.Lerp(lift[n],lift[Mathf.Min(n+1,lift.Length-1)],t-n);
        }

        // 손목 자체를 비틀기 전에 팔꿈치를 손과 어깨 사이의 축 주위로 먼저 열어 준다.
        // 손에 붙은 작살과 창의 그립을 유지한다. 접촉 때에는 원본 각도로 복귀한다.
        void EaseGrip(Transform wrist, Transform finger, Transform tip, float roll, float turn)
        {
            if (!finger || !tip || !tip.parent || Mathf.Abs(turn) < .001f) return;
            var elbow = wrist.parent;
            var upper = elbow.parent;
            var hand = wrist.position;
            var palm = finger.position - hand;
            var axis = (tip.position-tip.parent.position).normalized;
            float bend = Vector3.Angle(hand-elbow.position,palm);
            float k = weight*Ease(35,77,bend);
            if (k < .001f) return;
            var original = wrist.rotation;
            upper.rotation = Quaternion.AngleAxis(k*roll, hand-upper.position)*upper.rotation;
            wrist.rotation = original;
            var spin = Quaternion.AngleAxis(k*turn,axis);
            var target = tip.position + spin*(hand-tip.position);
            MonsterFooting.Bend(wrist,target,spin*original,elbow.position-upper.position);
        }

        // 방패를 든 작살은 양손 창의 이동 중에도 오른손으로만 무기를 쥔다.
        // 이동할 때만 대기 자세의 팔 각도를 빌린다. 첫 찌르기 전에는 모두 풀어 준다.
        void HoldHook(float t)
        {
            if (!anchored || travelBlend <= 0) return;
            var fore = handR.parent;
            var arm = fore.parent;
            float blend = travelBlend * Ease(0,10,t) * Ease(115,101,t);
            float rise = Peak(5,19,36,t);
            float brake = Peak(28,34,42,t);
            float leap = Peak(68,83,102,t);
            var lean = face.rotation * Quaternion.Euler(7.5f*rise+2*leap-3*brake,5*rise+5*leap,2.5f*leap);
            var a = Quaternion.Slerp(arm.rotation,lean*armRest,.74f*blend);
            var b = Quaternion.Slerp(fore.rotation,lean*elbowRest,.89f*blend);
            var c = Quaternion.Slerp(handR.rotation,lean*wristRest,.92f*blend);
            arm.rotation = a;
            fore.rotation = b;
            handR.rotation = c;
        }

        void Lunge(float t, FishmanArt.Take take, Transform tip)
        {
            if (take.contact < 0 || take.release >= 0) return;
            bool hook = role == Move.Double;
            float P(float a, float b, float c) => Peak(a,b,c,t);
            if (hook)
            {
                float before = take.contact - t;
                float wind = Ease(1, 8, before) * Ease(26, 16, before);
                EaseGrip(handR,fingerR,tip,43*wind,39*wind);
            }
            // 준비와 착지의 발 위치는 원본을 쓴다. 지면을 떠난 동안만 보폭을 나눈다.
            float push = hook ? P(9,21,34) : P(14,24,35);
            float back = hook ? P(145,159,173) : P(62,77,90);
            float land = hook ? P(33,36,40) : P(34,37,41);
            float end = hook ? P(173,176,183) : P(90,93,101);
            float load = hook ? 0 : P(37,43,47);
            float recoil = hook ? 0 : P(48,51,56);
            if (push+back+land+end+load+recoil <= 0 && travelBlend <= 0) return;
            var height = hook ? .218f*push+.256f*back : .25f*push+.283f*back;
            if (sharedStep != null && travelBlend > 0)
            {
                height = Mathf.Lerp(height,Elevation(travelFrame)*.8f,travelBlend);
                Track(travelFrame,travelBlend);
                HoldHook(travelFrame);
                if (travelFrame >= 32 && !landed) { landed = true; landing = left.position; }
                if (travelFrame >= 92 && !home) { home = true; settle = Vector3.Lerp(left.position,right.position,.34f); }
            }
            float pressure = .035f*land+.039f*end;
            float sign = hook ? -1 : 1;
            float stride = sign*(.115f*back-.109f*push+.032f*(recoil-load));
            var leftGoal = left.position+weight*Offset(0, height+.054f*push+.107f*back+.073f*load+.086f*recoil,
                stride+.044f*load-.045f*recoil);
            var rightGoal = right.position+weight*Offset(0, height+.099f*push+.04f*back+.067f*load+.058f*recoil,
                -stride-.039f*load+.055f*recoil);
            hips.position += weight*Offset(0,height+(.036f*(load+recoil)-pressure),0);
            var f = face.forward;
            var r = face.right;
            var stepL = Quaternion.AngleAxis(weight*(sign*(5.2f*push+7.9f*back)-4*load+5*recoil),r);
            var stepR = Quaternion.AngleAxis(weight*(-sign*(8*push+5.2f*back)+4*load-4*recoil),r);
            MonsterFooting.Bend(left,leftGoal,stepL*left.rotation,f-.67f*r);
            MonsterFooting.Bend(right,rightGoal,stepR*right.rotation,f+.67f*r);
        }

        void Mend(float t, bool mirror)
        {
            float focus = Peak(21,72,161,t), exhale = Peak(113,130,149,t);
            float glance = (mirror ? -1 : 1)*(4.5f*Peak(14,48,85,t)-3*Peak(148,176,192,t));
            var r = face.right;
            head.rotation = Quaternion.AngleAxis((3.6f*focus-4.25f*exhale)*weight,r)
                * Quaternion.AngleAxis(glance*weight,face.up)*head.rotation;
            // 시전자는 원래 방향을 유지하고 고개만 작게 따라간다.
        }

        internal void Apply(float delta, FishmanArt art, FishmanArt.Take take, float at, Transform tip, FishmanHands hands)
        {
            if (role == Move.Drain) return;
            if (role == Move.Taunt || role == Move.Double || role == Move.Heal6)
            {
                if (take == null)
                {
                    if (role == Move.Double && approachArt)
                    {
                        var q = Quaternion.Inverse(face.rotation);
                        armRest = q*handR.parent.parent.rotation;
                        elbowRest = q*handR.parent.rotation;
                        wristRest = q*handR.rotation;
                        anchored = true;
                    }
                    return;
                }
                if (role == Move.Heal6 && (take == art.special || take == art.reverse))
                    Mend(at,take == art.reverse);
                else Lunge(at,take,tip);
                return;
            }
            begin = Mathf.Min(1, begin + delta * 3.1f);
            phase += delta * 2.91f;
            float ease = weight * Mathf.SmoothStep(0, 1, begin);
            if (role == Move.Stone)
            {
                Throw(take == null ? 0 : at, take == null ? 0 : take.Last, ease);
                return;
            }
            if (!tip || !tip.parent || hands == null) return;
            bool playing = take != null;
            if (playing && (take.Last + 1 != lift.Length || take.contact != 52)) return;
            float t = playing ? Mathf.Clamp(at, 0, take.Last) : 0;
            if (playing)
            {
                hips.position += Vector3.up * (size * Elevation(t) * weight);
            }
            else landed = home = false;
            float pose = ease * Mathf.Max(Ease(13, 0, t), Ease(95, 115, t));
            var u = face.up;
            var r = face.right;
            var d = face.forward;
            float breath = Mathf.Sin(phase);
            float late = Mathf.Sin(phase-.61f);
            float press = weight*(.054f*Peak(0,8,15,t) + .05f*Peak(58,66,71,t) + .058f*Peak(88,95,106,t));
            if (pose > 0 || press > 0)
            {
                var l = left.position;
                var b = right.position;
                hips.position += Offset(.013f*late-.011f, -.079f+.012f*breath, .059f)*pose - size*press*(u+.25f*d);
                Plant(left, l, d - .47f*r);
                Plant(right, b, d + .51f*r);
                float lean = 6 + 1.25f*late;
                float turn = 5 + 1.1f*late;
                spine.rotation = Quaternion.AngleAxis(pose*turn,u)*Quaternion.AngleAxis(pose*lean,r)*spine.rotation;
                head.rotation = Quaternion.AngleAxis(pose*(-turn+.85f*breath),u)
                    * Quaternion.AngleAxis((-lean-5.5f+1.7f*late)*pose,r)*head.rotation;
            }
            if (playing) Track(t,weight);
            float hold = Mathf.Max(Ease(25,5,t), Ease(79,108,t))*ease;
            float gather = Peak(30,39,48,t);
            float pull = Peak(55,64,79,t);
            float brace = Peak(82,98,111,t);
            float moving = Ease(3,13,t)*Ease(48,34,t);
            float guide = Mathf.Max(.61f*gather, .43f*pull);
            guide = Mathf.Max(guide, Mathf.Max(.34f*moving,.30f*Peak(60,75,91,t)));
            guide = Mathf.Max(guide, Mathf.Max(.64f*Ease(3,14,t)*Ease(52,40,t), .48f*Ease(52,62,t)*Ease(106,90,t)));
            float arc = .07f*pose + .26f*Peak(0,9,23,t) + .14f*Peak(31,40,49,t) + .17f*pull + .15f*brace + .18f*moving;
            float height = .018f+.013f*breath-.045f*brace-.073f*pull+.058f*moving;
            hands.CarrySpear(face,tip,phase*.89f,Mathf.Max(hold,guide*weight),height,.466f,
                Mathf.Clamp01(arc),playing && t<48,playing,t-52);
            if (!playing && begin > .95f)
            {
                var inv = Quaternion.Inverse(face.rotation);
                armRest = inv*handL.parent.parent.rotation;
                elbowRest = inv*handL.parent.rotation;
                wristRest = inv*handL.rotation;
                shaft = inv*(tip.position - tip.parent.position).normalized;
                footL = left.position;
                footR = right.position;
                anchored = true;
            }
            if (!playing) return;
            if (anchored)
            {
                float grip = weight*Ease(0,9,t)*Ease(115,102,t);
                var elbow = handL.parent;
                var upper = elbow.parent;
                var axis = (tip.position - tip.parent.position).normalized;
                var arm = Align(upper,elbow,face.rotation*armRest);
                var fore = Align(elbow,handL,face.rotation*elbowRest);
                var wrist = Quaternion.FromToRotation(face.rotation*shaft,axis)*face.rotation*wristRest;
                var a = Quaternion.Slerp(upper.rotation,arm,grip);
                var b = Quaternion.Slerp(elbow.rotation,fore,grip);
                var c = Quaternion.Slerp(handL.rotation,wrist,grip);
                upper.rotation = a;
                elbow.rotation = b;
                handL.rotation = c;
            }
            float pullGrip = Ease(10,28,t)*Ease(49,38,t);
            EaseGrip(handL,fingerL,tip,-9*pullGrip,35*pullGrip);
            Footwork(t, d, r, u);
        }

        static Quaternion Align(Transform bone, Transform end, Quaternion rest)
        {
            var v = end.position - bone.position;
            return Quaternion.FromToRotation(rest*bone.InverseTransformDirection(v),v)*rest;
        }

        void Track(float t, float strength)
        {
            float P(float a, float b, float c) => Peak(a,b,c,t);
            float steer = Ease(5,13,t)*Ease(51,41,t);
            float retreat = Ease(65,77,t)*Ease(108,92,t);
            float load = P(3,9,14), launch = P(8,17,34), dash = P(15,28,38);
            float aim = P(34,44,49), thrust = P(45,50,52), shock = P(52,58.5f,67);
            float land = P(29,38,45), bounce = P(74,84,96), touch = P(87,95,104);
            float twist = -29*steer - 20*retreat + 2*launch + 6.4f*aim - 8.9f*thrust - 8*shock;
            float pitch = 6*load + 14*steer + 6*launch + 6*land - 6*aim + 5*thrust - 7.8f*shock + 14*retreat + 6*touch;
            spine.rotation = Quaternion.AngleAxis(pitch*strength,face.right)*Quaternion.AngleAxis(twist*strength,face.up)*spine.rotation;
            float chin = 6.1f+6*load-4.9f*launch+3.1f*dash+6*land-3.4f*aim+8.6f*P(48,54,60)
                -6*P(55,60,65)+4.8f*P(62,68,75)-4.9f*bounce+6.4f*P(87,97,105);
            float yaw = 1.1f+2.7f*load+6.1f*launch+4*dash-2.4f*land+4.9f*aim-4.4f*P(48,52,58)+2.3f*shock+6.1f*bounce+1.4f*touch;
            float bank = 1.8f*load+4.3f*launch+4.8f*dash+3.2f*land-5.7f*P(49,54,60)+2.2f*shock-5.4f*bounce-4.6f*touch;
            float follow = strength*Ease(0,5,t)*Ease(113,104,t)*(.8f+.128f*Mathf.Max(steer,retreat));
            var goal = Quaternion.Slerp(head.rotation,face.rotation*Quaternion.Euler(chin,yaw,bank),follow);
            if (neck)
                neck.rotation = Quaternion.Slerp(Quaternion.identity,goal*Quaternion.Inverse(head.rotation),.56f)*neck.rotation;
            head.rotation = goal;
        }

        void Footwork(float t, Vector3 d, Vector3 r, Vector3 u)
        {
            var a = left.position;
            var b = right.position;
            var qa = left.rotation;
            var qb = right.rotation;
            if (!landed && t >= 32)
            {
                front = a;
                landing = a;
                landed = true;
            }
            if (!home && t >= 92)
            {
                settle = Vector3.Lerp(a,b,.34f);
                home = true;
            }
            float load = Peak(32,38,46,t), shock = Peak(52,58,66,t), rest = Peak(90,96,108,t);
            hips.position += weight*1.23f*Offset(0,-.003f*Peak(46,52,57,t)-.029f*load-.043f*shock-.019f*rest,
                .039f*load-.074f*shock-.032f*rest);
            Vector3 Planar(Vector3 p, Vector3 q, float k) => p + Vector3.ProjectOnPlane(q-p,u)*(k*weight);
            if (anchored && t < 11)
            {
                a = Planar(a,footL,Ease(11,9.8f,t));
                b = Planar(b,footR,Ease(11,9.8f,t));
            }
            if (landed && t < 76)
            {
                float k = Ease(76,70,t), step = Ease(44,52,t);
                float up = Peak(43,47.5f,52,t), toe = Peak(45,52,61,t);
                var stride = front + size*(d*.498f+r*.042f)*step;
                a = Planar(a,stride,k) + weight*size*u*(.141f*up+.084f*Peak(68,73,77,t));
                qa = Quaternion.AngleAxis(-6.5f*weight*up,r)*qa;
                float rear = Ease(46,52,t)*Ease(57.5f,52,t);
                var push = front + Offset(.602f-.109f*Ease(46,56,t),0,-.175f+.407f*rear+.194f*Ease(45,59,t));
                b = Planar(b,push,k*Ease(32,36,t)) + weight*size*u*(.121f*toe+.115f*Peak(65,70,76,t));
                qb = Quaternion.AngleAxis(weight*(6*toe+5.5f*Peak(42,52,60,t)),r)*qb;
            }
            if (anchored && t >= 84)
            {
                a = Planar(a,footL,Ease(85,91,t));
                b = Planar(b,footR,Ease(86,94,t));
            }
            MonsterFooting.Bend(left,a,qa,d-.47f*r);
            MonsterFooting.Bend(right,b,qb,d+.51f*r);
        }

        internal void Silt(float t, FishmanEffects effects, Material dust, Camera camera, ChaTierView stage)
        {
            if (!landed || !camera || !dust) return;
            if (role != Move.Hit)
            {
                if (role != Move.Double || sharedStep == null) return;
                t = home ? travelFrame : t * (32f/34f);
            }
            float age = t - (home ? 91.5f : 32.25f);
            if (age < 0 || age >= 24) return;
            var point = home ? settle : landing;
            point.y = stage.GroundAt(point);
            effects.Silt(dust,camera,age,point,face.rotation,size,weight*(home ? 1.04f : 1.16f),home);
        }
    }
}
