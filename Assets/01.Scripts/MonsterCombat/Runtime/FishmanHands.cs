using UnityEngine;
using Move = OZGL4.Monsters.EncounterSet.Move;

namespace OZGL4.Monsters
{
    // Fishman Generic 리그에만 적용하는 양손 시전 오버레이.
    internal sealed class FishmanHands
    {
        readonly Transform spine, chest, head, left, right, leftFinger, rightFinger;
        readonly float scale;
        readonly Transform little, middle, leftLittle, leftMiddle, leftThumb, handle;
        readonly Transform shoulders, neck;
        readonly Transform[] tail;
        readonly Quaternion[] tailSource, tailResult;
        Quaternion shieldRest, shieldWrist;
        Quaternion heldElbow, heldPalm;
        float gripTime;
        bool supported;
        readonly Quaternion openLeft, openRight;
        bool shoulderSet;
        readonly Clearance shaft, board;

        // 가슴이 먼저 움직이고 목과 꼬리 끝이 따라온다. 발과 손잡이는 기존 접지와 그립 보정이 맡는다.
        internal void Breathe(Transform root, Move role, float clock, float idle)
        {
            float gain = role switch
            {
                Move.Spike => .67f, Move.Spear => .91f, Move.Heal6 => 1.03f,
                Move.Stone => 1.08f, Move.Double => .88f, _ => 0f
            };
            float amount = Mathf.Clamp01(idle) * gain;
            // 무게가 한 발에서 다른 발로 넘어갈 때 허리부터 움직이고 머리와 꼬리가 뒤따른다.
            float t = clock * .5f - .3f;
            float Wave(float lag) => .82f * Mathf.Sin(t - lag) + .18f * Mathf.Sin(t * 2 - lag * 2 + .64f);
            void Turn(Transform pivot, float since, float twist, float sway, float nod)
            {
                if (!pivot) return;
                float k = Wave(since) * amount;
                pivot.rotation = Quaternion.AngleAxis(twist*k, root.up)
                    * Quaternion.AngleAxis(sway*k, root.forward)
                    * Quaternion.AngleAxis(nod*amount*Mathf.Sin(clock - 2*since - .28f), root.right) * pivot.rotation;
            }
            if (amount > .001f)
            {
                Turn(spine, .06f, -3.6f, 3.8f, 1.7f);
                Turn(chest, .24f, 3.3f, 2.6f, 1.4f);
                Turn(shoulders, .40f, 6.1f, -1.6f, .83f);
                Turn(neck, .59f, -3.45f, -3.9f, -2.25f);
                Turn(head, .77f, -2.25f, -1.65f, -2.1f);
            }
            for (int i = 0; i < tail.Length; i++)
            {
                var bone = tail[i];
                if (!bone) continue;
                // 일부 클립은 꼬리에 키가 없다. 그런 관절은 직전의 추가 회전을 먼저 걷어낸다.
                var value = bone.localRotation;
                if (Mathf.Abs(Quaternion.Dot(value, tailResult[i])) > .9999998f)
                    bone.localRotation = tailSource[i];
                else tailSource[i] = value;
                if (amount > .001f)
                    bone.rotation = Quaternion.AngleAxis(-(3.2f + .22f*i)*amount*Wave(.21f*i+.15f), Vector3.up) * bone.rotation;
                tailResult[i] = bone.localRotation;
            }
        }

        internal bool TryKnock(out Vector3 point)
        {
            point = default;
            return board != null && board.TryFace(out point);
        }

        // 평소에는 로컬 경계만 확인한다. 지면과 가까워졌을 때만 실제 가장자리를 검사한다.
        // 정점은 손에 든 기존 장비에서 바인딩할 때 한 번만 얻는다.
        sealed class Clearance
        {
            readonly Transform item, wrist;
            readonly Bounds bounds;
            readonly Vector3[] points;
            readonly bool shield;

            public Clearance(Transform hand, MeshFilter part, bool shield)
            {
                this.shield = shield;
                wrist = hand;
                item = part.transform;
                bounds = part.sharedMesh.bounds;
                if (part.sharedMesh.isReadable) points = part.sharedMesh.vertices;
            }

            // 손잡이 반대쪽 널빤지의 뒤. 쥐고 있는 손과 나란히 두지 않는다.
            public bool TryFace(out Vector3 point)
            {
                point = default;
                if (!item || !item.gameObject.activeInHierarchy) return false;
                // 손이 닿은 쪽 판자의 바깥면에서만 고운 가루가 떨어진다.
                point = item.TransformPoint(bounds.center + Vector3.Scale(
                    bounds.extents, new Vector3(.64f,.31f,1.13f)));
                return true;
            }

            public Vector3 Knock => item.TransformPoint(bounds.center + new Vector3(.259f,.136f,-.144f));

            public Vector3 Edge(Vector3 side, Vector3 up)
            {
                var center = item.TransformPoint(bounds.center);
                return Vector3.Lerp(center, wrist.position, .37f) + (.14f * side + .024f * up) * Mathf.Abs(wrist.lossyScale.y);
            }

            public void KeepAbove(float floor, float pad)
            {
                if (!item || !wrist || !item.gameObject.activeInHierarchy || points == null) return;
                var matrix = item.localToWorldMatrix;
                var row = matrix.GetRow(1);
                var size = bounds.extents;
                var ext = size.x * Mathf.Abs(row.x) + size.y * Mathf.Abs(row.y) + size.z * Mathf.Abs(row.z);
                if (matrix.MultiplyPoint3x4(bounds.center).y - ext >= floor + 2f * pad) return;
                float low = float.PositiveInfinity;
                int index = -1;
                for (int i = 0; i < points.Length; i++)
                {
                    var p = points[i];
                    float h = row.x * p.x + row.y * p.y + row.z * p.z + row.w;
                    if (h >= low) continue;
                    index = i;
                    low = h;
                }
                if (index < 0 || low >= floor + 2f * pad) return;
                var gap = low - floor;
                float rise = gap <= 0 ? pad - gap : (2f * pad - gap) * (2f * pad - gap) / (4f * pad);
                if (shield)
                {
                    // 판자는 손목 각도를 유지한 채 팔꿈치가 따라 올라간다.
                    var rotation = wrist.rotation;
                    var elbow = wrist.parent;
                    Reach(wrist, wrist.position + rise * Vector3.up, elbow.position - elbow.parent.position, 1);
                    wrist.rotation = rotation;
                    return;
                }
                // 창의 손잡이가 뜨지 않도록 손목을 축으로 창끝만 들어 올린다.
                var lever = matrix.MultiplyPoint3x4(points[index]) - wrist.position;
                float radius = lever.magnitude;
                if (radius < .001f) return;
                var axis = Vector3.Cross(lever, Vector3.up);
                float theta = Mathf.Asin(Mathf.Clamp((lever.y + rise) / radius, -1, 1))
                            - Mathf.Asin(Mathf.Clamp(lever.y / radius, -1, 1));
                wrist.rotation = Quaternion.AngleAxis(theta * Mathf.Rad2Deg, axis) * wrist.rotation;
            }
        }

        public void KeepAbove(float floor, bool released)
        {
            if (!released) shaft?.KeepAbove(floor, scale * .022f);
            board?.KeepAbove(floor, scale * .022f);
        }

        public static FishmanHands Bind(Animator model, bool groundGear = false)
        {
            if (!model) return null;
            var rig = new FishmanHands(model, groundGear);
            if (!rig.spine || !rig.chest || !rig.head || !rig.leftFinger || !rig.rightFinger ||
                !rig.left || !rig.right || !rig.left.parent.parent || !rig.right.parent.parent) return null;
            return rig;
        }

        FishmanHands(Animator model, bool groundGear)
        {
            var bones = model.GetComponentsInChildren<Transform>();
            Transform Find(string name) => System.Array.Find(bones, t => t.name == name);
            spine = Find("Spine");
            chest = Find("Spine1");
            shoulders = Find("Spine2");
            neck = Find("Neck");
            tail = new Transform[9];
            tailSource = new Quaternion[tail.Length];
            tailResult = new Quaternion[tail.Length];
            for (int i = 0; i < tail.Length; i++)
            {
                tail[i] = Find("Tail" + (i + 1));
                if (tail[i]) tailSource[i] = tailResult[i] = tail[i].localRotation;
            }
            head = Find("Head");
            left = Find("LeftHand");
            right = Find("RightHand");
            leftFinger = Find("f_Left_B1");
            rightFinger = Find("f_Right_B1");
            if (left && right)
            {
                openLeft = left.localRotation;
                openRight = right.localRotation;
            }
            little = Find("f_Right_D1");
            middle = Find("f_Right_C1");
            leftThumb = Find("f_Left_A1");
            leftLittle = Find("f_Left_D1");
            leftMiddle = Find("f_Left_C1");
            handle = Find("weapon_right");
            scale = model.transform.lossyScale.y / .88f;
            if (!groundGear) return;
            foreach (var part in model.GetComponentsInChildren<MeshFilter>())
            {
                if (!part.sharedMesh) continue;
                if (part.name == "Handguard" && part.transform.IsChildOf(left))
                    board = new Clearance(left, part, true);
                if (part.name == "Tool" && part.transform.IsChildOf(right))
                    shaft = new Clearance(right, part, false);
            }
        }

        internal Vector3 SendPoint => rightFinger.position + (rightFinger.position - right.position) * .55f;

        internal Vector3 Palm(int index) => index == 0 ? left.position : right.position;

        public Vector3 Pose(MonsterActionKey action, Vector3 forward, float frame)
        {
            var side = Vector3.Cross(Vector3.up, forward);
            bool support = action != MonsterActionKey.Attack;
            float release = ChaSpellView.Release;
            float w = support ? Ease(12, release - 23, frame) : Ease(7, release - 42, frame);
            w *= 1 - Ease(release + (support ? 12 : 8), release + 76, frame);
            float push = Ease(release - (support ? 19 : 15), release + 1, frame);
            float recoil = Ease(release, release + 10, frame) * (1 - Ease(release + 10, release + 32, frame));
            float gather = Ease(46, 77, frame);
            float open = Ease(release - 5, release + 11, frame);
            float lean = (support ? Mathf.Lerp(-10, 13, push) : -4 - 7*gather + 21*push - 7*recoil) * w;
            if (!support)
                spine.rotation = Quaternion.AngleAxis(6 * Mathf.Sin(w * Mathf.PI) * Mathf.Cos(frame * .019f), Vector3.up) * spine.rotation;
            chest.rotation = Quaternion.AngleAxis(lean, side) * chest.rotation;
            head.rotation = Quaternion.AngleAxis(-lean * .67f, side) * head.rotation;
            var shoulders = (left.parent.parent.position + right.parent.parent.position) * .5f;

            void Place(Transform hand, Transform finger, float sign)
            {
                var outward = side * sign;
                var offset = support
                    ? forward * .29f + outward * Mathf.Lerp(.1f, .36f, push) +
                      Vector3.up * Mathf.Lerp(-.1f, action == MonsterActionKey.Heal ? .16f : .31f, push)
                    : forward * Mathf.Lerp(.29f - .065f*gather, .46f - .085f*recoil, push) +
                      outward * (.225f - .102f*gather + .115f*open) +
                      Vector3.up * (-.18f + .054f*gather + .056f*push - .078f*recoil + .034f*sign*(1-open));
                var rotation = hand.rotation;
                var from = finger.position - hand.position;
                var to = forward + Vector3.up * Mathf.Lerp(.4f, .13f, push) - outward * Mathf.Lerp(.78f, .18f, push);
                Reach(hand, shoulders + offset * scale, outward * .7f - Vector3.up - forward * .23f, w);
                hand.rotation = Quaternion.Slerp(rotation, Quaternion.FromToRotation(from, to) * rotation, w);
            }
            Place(left, leftFinger, -1);
            Place(right, rightFinger, 1);
            var origin = support ? forward * .265f + Vector3.up * .14f
                : forward * Mathf.Lerp(.135f, .19f, push) + Vector3.up * .042f;
            return (left.position + right.position) * .5f + origin * scale;
        }

        static float Ease(float start, float end, float frame) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, frame));

        // 각 자세는 원래 팔 길이로 목표점을 계산한다. 손에 붙은 장비와 손목은 함께 움직인다.
        static float Length(Transform hand) =>
            Vector3.Distance(hand.position, hand.parent.position) +
            Vector3.Distance(hand.parent.position, hand.parent.parent.position);

        void Brace(Transform hand, Vector3 offset, Vector3 pole, float weight, float stabilize = 0)
        {
            var rotation = hand.rotation;
            Reach(hand, hand.parent.parent.position + offset * Length(hand), pole, weight);
            if (stabilize > 0) hand.rotation = Quaternion.Slerp(hand.rotation, rotation, stabilize * weight);
        }

        // 투척과 찌르기는 원래 손잡이를 축으로 한다. 클립의 이탈 직전에는 이 보정이 끝난다.
        static void Aim(Transform point, Vector3 aim, float weight)
        {
            if (!point || weight <= 0) return;
            var shaft = point.position - point.parent.position;
            if (shaft.sqrMagnitude < 1e-7f) return;
            var grip = point.parent.parent;
            grip.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(shaft, aim), weight) * grip.rotation;
        }

        // 창끝과 뒷손의 실제 소켓을 기준으로 손목을 돌린다. 앞손은 반대편 팔과 따로 휘두르지 않는다.
        internal void SpearGuard(Transform root, Transform tip, float phase, float weight, float height, float span)
        {
            var forward = root.forward;
            var side = root.right;
            var up = root.up;
            float inhale = Mathf.Sin(phase);
            float drift = Mathf.Sin(phase - .56f);
            chest.rotation = Quaternion.AngleAxis((24f + 1.45f * drift) * weight, up) * chest.rotation;
            head.rotation = Quaternion.AngleAxis((-19f - 1.6f * drift) * weight, up)
                * Quaternion.AngleAxis((-4.5f + 1.3f * inhale) * weight, side) * head.rotation;
            CarrySpear(root, tip, phase, weight, height, span, 0, false);
        }

        // 긴 자루를 놓는 왼팔에서만 대기 중에 더한 회전을 짧게 해제한다.
        // 오른손 무기나 공통 피격의 몸통, 이동, 피격 신호에는 관여하지 않는다.
        internal void ReleaseSupport(bool idle, bool lettingGo)
        {
            if (idle)
            {
                heldElbow = left.parent.localRotation;
                heldPalm = left.localRotation;
                supported = true;
                gripTime = Time.time;
                return;
            }
            float age = Time.time - gripTime;
            if (!lettingGo || age >= .17f) supported = false;
            if (!supported) return;
            float t = Mathf.Clamp01(age / .17f);
            left.parent.localRotation = Quaternion.Slerp(heldElbow, left.parent.localRotation, t * (1.45f - .45f * t));
            left.localRotation = Quaternion.Slerp(heldPalm, left.localRotation, t);
        }

        // 장창이 카메라를 정면으로 보지 않게 돌리고 골반을 따라 회수한다.
        internal void CarrySpear(Transform root, Transform tip, float phase, float weight, float height, float span, float arc, bool drawing,
            bool attacking = false, float contactAge = -100f)
        {
            if (weight <= 0 && !attacking) return;
            var up = root.up;
            var side = root.right;
            var forward = root.forward;
            float inhale = Mathf.Sin(phase);
            float drift = Mathf.Sin(phase - .56f);
            var axis = (forward + side * (.115f + .032f * drift - .155f * arc)
                + up * (.032f + .059f * drift + (drawing ? .11f : .205f) * arc)).normalized;
            var rear = root.TransformPoint(new Vector3(.250f, .733f + height + .018f * inhale, .100f + .024f * drift));
            var shoulder = right.parent.parent.position;
            var lifted = shoulder + (side * .17f - up * (drawing ? .361f : .326f)
                                     + forward * (drawing ? .011f : (.118f-.121f*(1-arc)))) * root.lossyScale.y;
            rear = Vector3.Lerp(rear, lifted, arc);
            var socket = tip.parent;
            var grip = right.InverseTransformVector(socket.position - right.position);
            var local = right.InverseTransformDirection(tip.position - socket.position);
            if (weight > 0)
                Seat(right, rear, local, grip, -up - side * .22f, side - up * .55f - forward);
            if (attacking)
            {
                // 끝점은 고정하고 뒤로 빼는 팔꿈치 위치만 바꿔 손등이 전완 안쪽으로 접히지 않게 한다.
                var held = right.rotation;
                Reach(right, right.position, side + up * .85f - forward, 1 - weight * (1 - .52f * arc));
                float guided = FishmanMotion.Beat(contactAge,-32,-11,12);
                // 손의 위치와 창의 방향은 두고 손목에 몰린 축 회전만 줄인다.
                if (guided>0)
                {
                    var forearm = right.parent;
                    var unrolled = held*Quaternion.Inverse(openRight);
                    var forearmAxis = right.position-forearm.position;
                    var aligned = Quaternion.FromToRotation(unrolled*right.localPosition,forearmAxis)*unrolled;
                    forearm.rotation = Quaternion.Slerp(forearm.rotation,aligned,.80f*guided);
                }
                float elapsed = contactAge-lastSpearAge;
                if (elapsed>0 && elapsed<8 && contactAge>-45 && contactAge<38)
                {
                    // 손목이 풀리는 축 방향만 이어 준다. 다른 동작이나 이전 타격에서 가져오지 않는다.
                    var armJoint = right.parent;
                    var previous = held*Quaternion.Inverse(lastSpearWrist);
                    var straight = Quaternion.FromToRotation(previous*right.localPosition,right.position-armJoint.position)*previous;
                    float fade = Mathf.Clamp01(Mathf.Min((contactAge+45)/12,(38-contactAge)/14));
                    var limited = Quaternion.Slerp(armJoint.rotation,straight,Mathf.Exp(-elapsed/7f));
                    armJoint.rotation = Quaternion.RotateTowards(armJoint.rotation,limited,29*fade);
                }
                right.rotation = held;
                lastSpearAge = contactAge;
                lastSpearWrist = right.localRotation;
            }
            // 기존 창 쥐기 동작에서 얻은 왼손 로컬 축과 엄지·중지 안쪽 중심.
            var support = new Vector3(-.060f, -.124f, .067f);
            var line = (tip.position - socket.position).normalized;
            var from = left.rotation;
            var to = Quaternion.LookRotation(line, side - up * .68f)
                * Quaternion.Inverse(Quaternion.LookRotation(new Vector3(.304f,.067f,.95f), support));
            var angle = Quaternion.Slerp(from, to, weight);
            var normal = angle * new Vector3(.304f,.067f,.95f);
            angle = Quaternion.FromToRotation(normal, line) * angle;
            var wrist = socket.position - angle * Vector3.Scale(support, left.lossyScale);
            var delta = left.parent.parent.position - wrist;
            float along = Vector3.Dot(delta, line);
            float radius = Length(left) * .967f;
            float reach = Mathf.Sqrt(Mathf.Max(0, radius * radius - delta.sqrMagnitude + along * along));
            float natural = Vector3.Dot(left.TransformPoint(support) - socket.position, line);
            float wanted = Mathf.Lerp(Mathf.Clamp(natural, .30f * root.lossyScale.y, span * root.lossyScale.y * 1.33f),
                (span - arc * .045f) * root.lossyScale.y, weight);
            if (attacking && contactAge > -14 && contactAge < 22)
            {
                // 앞손을 한 번에 벌리지 않고 창대가 손바닥을 타고 뒤로 빠지는 속도에 맞춘다.
                float slide = Mathf.SmoothStep(0,1,(contactAge+14)/13.5f)
                    * (1-Mathf.SmoothStep(0,1,(contactAge-3.5f)/18.5f));
                float aperture = Mathf.Lerp(.662f,.273f,slide);
                wanted = Mathf.Min(wanted,aperture*root.lossyScale.y);
            }
            float limit = Mathf.Clamp(along + reach, wanted * .53f, wanted);
            var targetHand = wrist + line * limit;
            float guide = attacking ? 1f : weight;
            var pole = -side - up * 1.3f - forward * .35f;
            if(attacking) pole += (-side*.33f+forward*.16f)*FishmanMotion.Beat(contactAge,-3,6,21);
            Reach(left, targetHand, pole, guide);
            // 대기에서 공통 피격으로 넘어가 손을 놓을 때, 창축에 맞추던 손목도 팔과 함께 풀어 준다.
            left.rotation = guide >= 1 ? angle : Quaternion.Slerp(from, angle, guide * (2f - guide));

            void Seat(Transform hand, Vector3 center, Vector3 bone, Vector3 offset, Vector3 palm, Vector3 pole)
            {
                var original = hand.rotation;
                var rotation = Quaternion.LookRotation(axis, palm) * Quaternion.Inverse(Quaternion.LookRotation(bone, offset));
                var target = center - rotation * Vector3.Scale(offset, hand.lossyScale);
                Reach(hand, target, pole, weight);
                hand.rotation = Quaternion.Slerp(original, rotation, weight);
            }
        }

        // 공통 피격 클립이 덮어쓴 상완 배율을 다시 맞춘다. 돌과 손가락은 손목에서 배율을 상쇄한다.
        internal void FitArms(float reach)
        {
            if (reach <= 1) return;
            var arm = Vector3.one * reach;
            var hand = Vector3.one / reach;
            left.parent.parent.localScale = right.parent.parent.localScale = arm;
            left.localScale = right.localScale = hand;
        }

        // 둥근 돌을 잡은 손가락 마디가 돌 표면을 타고 감기게 한다. 손가락 길이는 바꾸지 않는다.
        internal void GripStone(Transform rock, float amount)
        {
            if (!rock || amount <= .001f || !left) return;
            Vector3 center = rock.position;
            Vector3 curl = (center-left.position).normalized;
            // Slinger의 돌 반경과 손가락 두께. 같은 손에 붙은 돌의 월드 배율을 기준으로 쓴다.
            float radius = .089f * Mathf.Abs(rock.lossyScale.y);
            if (radius<.001f) return;
            void Wrap(Transform joint, int count)
            {
                for (int i=0; i<count && joint && joint.childCount==1; i++)
                {
                    var next=joint.GetChild(0);
                    Vector3 axis=joint.position-center;
                    Vector3 link=next.position-joint.position;
                    float gap=axis.magnitude;
                    float length=link.magnitude;
                    if (gap<.001f || length<.001f) break;
                    axis /= gap;
                    Vector3 tangent=Vector3.ProjectOnPlane(curl,axis);
                    if (tangent.sqrMagnitude<.0001f) tangent=Vector3.ProjectOnPlane(link,axis);
                    float normal=Mathf.Clamp((radius*radius-gap*gap-length*length)/(2f*length*gap),-.94f,.68f);
                    var direction=axis*normal+tangent.normalized*Mathf.Sqrt(1f-normal*normal);
                    var turn=Quaternion.FromToRotation(link,direction);
                    joint.rotation=Quaternion.Slerp(Quaternion.identity,turn,amount)*joint.rotation;
                    joint=next;
                }
            }
            Wrap(leftThumb,3);
            Wrap(leftFinger,2);
            Wrap(leftMiddle,2);
            Wrap(leftLittle,2);
        }

        Quaternion loosePalm;
        float lastPitch = -100;
        internal void PitchStone(float weight, Transform root, float dt)
        {
            var f = root.forward;
            var side = root.right;
            var up = root.up;
            // 팔을 뻗어 놓는 순간은 클립을 따른다. 오른발을 디딘 뒤 가슴, 어깨, 빈손 순으로 넘어간다.
            float load = FishmanMotion.Beat(dt,-27,-15,-4);
            float uncoil = Ease(-11,3,dt)*Ease(24,12,dt);
            float lean = Ease(-4,9,dt)*Ease(24,14,dt);
            float carry = Ease(-1,11,dt)*Ease(24,13,dt);
            float finish = FishmanMotion.Beat(dt,6,14.5f,22.5f);
            float drive = FishmanMotion.Beat(dt,-11,-1,8);
            var gaze = head.rotation;
            void TurnWithPitch(Transform bone,float yaw,float bow,float bank)
            {
                if (!bone) return;
                bone.rotation = Quaternion.AngleAxis(bow*weight,side)
                    * Quaternion.AngleAxis(bank*weight,f)
                    * Quaternion.AngleAxis(yaw*weight,up)*bone.rotation;
            }
            TurnWithPitch(spine, -7f*load+12f*uncoil, 5f*drive+35f*lean, 3f*load+6f*lean);
            TurnWithPitch(chest, -4f*load+12f*uncoil+10f*finish, -4f*load+14f*lean, 2f*carry);
            TurnWithPitch(shoulders, 8f*carry+9f*finish, 6f*carry, 1f*carry);
            head.rotation = Quaternion.Slerp(head.rotation,gaze,(.83f-.06f*lean)*weight);

            // 오른팔을 먼저 접어 몸 가까이 당긴다. 던진 왼팔이 가슴 앞을 지날 공간을 비운다.
            float guide = FishmanMotion.Beat(dt,-27,-13,0);
            float tuck = Ease(-13,0,dt)*Ease(23,13,dt);
            if (guide+tuck > 0)
            {
                Vector3 counter = f*(.88f-.81f*tuck)+side*(.12f-.11f*tuck)-up*(.09f+.25f*tuck);
                Brace(right,counter,side*.95f-up*.6f-f*.65f,Mathf.Min(1,.8f*guide+.98f*tuck)*weight,.23f);
            }
            float armWeight = Ease(-30,-17,dt)*Ease(26.3f,18.5f,dt)*weight;
            if (armWeight>0)
            {
                float lift = Ease(-21,-10,dt);
                float snap = Ease(-8,1.5f,dt);
                float down = Ease(.25f,12f,dt);
                float fold = Ease(12.5f,22.5f,dt);
                var low = -side*.562f+f*.118f+up*.109f;
                var draw = -side*.56f-f*.41f+up*.57f;
                var path = Vector3.Lerp(low,draw,lift)-side*(.17f*Mathf.Sin(Mathf.PI*lift));
                path = Vector3.Lerp(path,-side*.18f+f*.94f+up*.31f,snap)+up*(.23f*Mathf.Sin(Mathf.PI*snap));
                // 팔꿈치가 먼저 가슴을 돌고 손은 한 박자 늦게 오른쪽 허벅지 바깥으로 감긴다.
                float cut = FishmanMotion.Beat(dt,1,6,12f);
                path = Vector3.Lerp(path,-f*.06f+side*.735f-up*.701f,down)+f*(.212f*cut);
                // 팔꿈치가 꺾이지 않게 손이 무릎 바깥을 돌아 주머니로 오는 경로를 한 번만 푼다.
                path = Vector3.Lerp(path,f*.235f-side*.29f-up*.645f,fold)
                     + f*(.325f*Mathf.Sin(Mathf.PI*fold));
                Vector3 pole = Vector3.Lerp(-side*.77f-f*.75f-up*.54f,-side*.37f+f*.77f-up*.60f,down);
                pole = Vector3.Lerp(pole,-side-f*.55f-up*.45f,Ease(12,21,dt));
                var palm=left.localRotation;
                Reach(left,left.parent.parent.position+path*Length(left),pole,armWeight*.98f);
                left.localRotation=Quaternion.Slerp(palm,openLeft,.73f*armWeight);
            }
            AlignPalm(left,leftFinger,leftLittle,weight);
            AlignPalm(right,rightFinger,little,weight);
            // 던지지 않는 손은 팔꿈치가 접힐 때 아래팔을 따라오고, 손목만 급하게 뒤집히지 않게 한다.
            // 이미 날아간 돌의 방향은 건드리지 않는다. 손가락이 열릴 때 손목 회전만 짧게 받는다.
            float pace=dt-lastPitch;
            // 첫 준비에서 손목만 뒤집히지 않게, 직전 손을 기준으로 잡고 놓는 동작을 잇는다.
            if (dt>-30 && dt<29 && lastPitch>=-30 && pace>0 && pace<9)
            {
                float budget = 6.9f + 6.25f*Ease(20,28,dt);
                var target=Quaternion.RotateTowards(loosePalm,left.localRotation,budget*pace);
                // 마지막 회수에서는 손목 지연을 다 풀고 대기 자세로 이어 간다.
                left.localRotation=Quaternion.Slerp(left.localRotation,target,weight * Ease(26, 17, dt));
            }
            loosePalm = left.localRotation;
            lastPitch=dt;
            float counterHold = Ease(-30,-18,dt) * Ease(26,10,dt);
            if (counterHold > 0)
                right.localRotation = Quaternion.Slerp(right.localRotation,openRight,.42f * weight * counterHold);
            float open = Mathf.SmoothStep(0,1,Mathf.InverseLerp(-1,4,dt))
                * Mathf.SmoothStep(0,1,Mathf.InverseLerp(19,13,dt));
            var fingers = left.TransformDirection(new Vector3(-.94f,-.39f,.18f));
            RelaxDigit(leftFinger, Vector3.Lerp(fingers,f,open), weight*(.21f+.79f*open));
            RelaxDigit(leftMiddle, Vector3.Lerp(fingers,f,open), weight*(.40f+.60f*open));
            RelaxDigit(leftLittle, Vector3.Lerp(fingers,f,open), weight*(.46f+.54f*open));
            static void AlignPalm(Transform hand, Transform inner, Transform outer, float gain)
            {
                if (!inner || !outer) return;
                var forearm = hand.position - hand.parent.position;
                var palm = (inner.position + outer.position) * .5f - hand.position;
                var correction = Quaternion.FromToRotation(palm,forearm);
                hand.rotation = Quaternion.Slerp(Quaternion.identity,correction,gain*.65f)*hand.rotation;
            }
        }

        internal void Guard(EncounterSet.Move style, Transform root, Transform point, float phase, float weight, float height, bool slinger = false, float spines = 0)
        {
            if (weight <= 0) return;
            var side = root.right;
            var forward = root.forward;
            var up = root.up;
            float inhale = Mathf.Sin(phase);
            float drift = Mathf.Sin(phase - .85f);
            float trail = Mathf.Sin(phase * .5f - 1.06f);
            var outside = side - up * .9f - forward * .45f;
            var inside = -side - up * .9f - forward * .45f;
            float turn = 0, nod = 0;
            switch (style)
            {
                case EncounterSet.Move.Spike:
                    // 부풀어 오른 배 옆으로 팔을 열고 도발할 때도 자세가 이어지게 한다.
                    float fan = .5f + .068f * Mathf.Sin(phase - .48f);
                    var guard = forward * (.54f + .035f * trail) - up * (.36f - .104f * drift);
                    // 반격이 남은 동안 두 팔을 모으고 등 가시를 상대에게 내민 채로 숨 쉰다.
                    float block = Mathf.SmoothStep(0,1,spines);
                    var cover = forward*(.76f+.021f*drift)-side*(.123f+.02f*inhale)-up*.21f;
                    var counter = forward*.619f + side*.427f - up*(.268f+.036f*drift);
                    Brace(left, Vector3.Lerp(guard - side * fan,cover,block), -side - up * .21f - forward * .58f, weight);
                    Brace(right, Vector3.Lerp(guard + side * fan + up * (.10f - .15f * drift),counter,block), side - up * .21f - forward * .58f, weight);
                    turn = -4f*block;
                    chest.rotation = Quaternion.AngleAxis(10f * block * weight,side)*chest.rotation;
                    nod = -4 + 2 * drift + 4 * block;
                    break;
                case EncounterSet.Move.Taunt:
                    // 방패를 세워 가슴을 가리고 반대쪽 주먹으로 방패 뒤를 받친다.
                    Brace(left, forward * (.86f - .044f * inhale) + side * .035f - up * (.185f - height),
                        inside, weight, .96f);
                    Brace(right, forward * .71f - side * .42f - up * .25f, outside, weight);
                    turn = -8 + 2 * drift;
                    nod = -8;
                    break;
                case EncounterSet.Move.Heal6:
                    // 주술구를 몸 옆에 받치고 열린 손으로 동료에게 물길을 보낸다.
                    Brace(left, forward * (.53f + .047f * trail) - side * .32f - up * (.39f - .078f * drift), inside, weight, .84f);
                    Brace(right, forward * .58f + side * (.11f - .071f * trail) + up * (-.14f + .118f * Mathf.Sin(phase - 1.36f)), outside, weight, .65f);
                    left.localRotation = Quaternion.Slerp(left.localRotation, openLeft, weight * .78f);
                    right.localRotation = Quaternion.Slerp(right.localRotation, openRight, weight * .95f);
                    turn = 8 + 5 * inhale;
                    nod = -6 + 4 * drift;
                    break;
                case EncounterSet.Move.Stone:
                    // 돌을 놓지 않고 어깨 앞에서 한 번 가볍게 들어 무게를 잰다.
                    float rock = .5f + .5f * drift;
                    if (slinger)
                    {
                        // 착지 후 돌은 던지는 쪽 허리 바깥에 남긴다. 빈손은 목표 쪽으로 비스듬히 열어 균형을 잡는다.
                        Brace(left, forward * (.144f-.037f*rock+.039f*trail) - side * (.505f-.028f*trail)
                            + up * (.222f+.094f*rock+height), -side*.52f-up*1.22f-forward*.75f, weight);
                        // 수면에서 올라올 때 가슴 앞으로 가로지르던 돌을 잡은 쪽으로 유도한다.
                        float align=FishmanMotion.Beat(weight,.01f,.34f,.9f);
                        if(align>0)
                            Brace(left,-side*.60f+forward*.13f-up*.24f,-side-forward-up*.60f,.58f*align);
                        Brace(right,forward*.704f+side*(.12f-.055f*trail)-up*(.372f+.078f*Mathf.Sin(phase-1.29f)),outside,weight);
                        turn = -12.6f + 2.35f*inhale;
                        nod = -.8f - 2.3f*rock;
                        chest.rotation = Quaternion.AngleAxis(10.4f*weight,side)*chest.rotation;
                        spine.rotation = Quaternion.AngleAxis(5.4f*weight,side)*spine.rotation;
                        break;
                    }
                    Brace(left, forward * (.29f - .07f * rock) - side * .44f + up * (.26f + .10f * rock + height),
                        inside, weight, .88f);
                    Brace(right, forward * .52f + side * .15f - up * .51f, outside, weight);
                    turn = -15 + 3 * inhale;
                    nod = 3 - 4 * rock;
                    break;
                case EncounterSet.Move.Drain:
                    // 차단된 주문은 빈손을 풀어 숨을 고른다.
                    Brace(left, forward * .64f - side * .21f - up * (.48f + .09f * drift), inside, weight);
                    Brace(right, forward * .45f + side * .39f - up * (.54f - .09f * drift), outside, weight);
                    nod = 4 * drift;
                    break;
                case EncounterSet.Move.Spear:
                    Carry(root, point, phase, weight, 0, height);
                    return;
                default:
                    bool paired = style == EncounterSet.Move.Double;
                    // 앞팔은 눈 아래에 두고 방패 너머로 상대를 바라본다.
                    Brace(right, side * (paired ? .48f + .033f * trail : .34f) - up * (.54f - .075f * drift - height)
                        + forward * (paired ? .19f : .13f), outside, weight, .6f);
                    Brace(left, forward * (paired ? .71f - .026f * trail : .7f) - up * (paired ? .282f + .043f * drift : .31f)
                        + side * (paired ? -.292f : .38f), inside, weight, .78f);
                    Aim(point, forward + side * (paired ? .06f : -.24f)
                        + up * ((paired ? -.124f : .24f) + (paired ? .03f : .08f) * drift + height), weight);
                    if (paired) left.rotation = Quaternion.AngleAxis(-12f * weight, up) * left.rotation;
                    turn = paired ? -6 : 15;
                    break;
            }
            chest.rotation = Quaternion.AngleAxis(turn * weight, up) * chest.rotation;
            if (!shoulderSet && style == EncounterSet.Move.Double && weight > .97f)
            {
                shieldRest = Quaternion.Inverse(root.rotation) * left.rotation;
                shieldWrist = left.localRotation;
                shoulderSet = true;
            }
            head.rotation = Quaternion.AngleAxis(nod * weight, side)
                          * Quaternion.AngleAxis(-turn * weight * .78f, up) * head.rotation;
        }

        // 손등이 발사 방향으로 뒤집히지 않게 손 위치와 창의 축을 독립해서 푼다.
        static readonly Vector3 ShaftPalm = new(.04774f,.11662f,-.05f);
        static readonly Vector3 ShaftAxis = new(-.2595f,-.009f,-1f);
        internal void SeatLance(Transform point)
        {
            if (!point || !handle || !right) return;
            // 피격이나 회복 시에도 엄지 쪽에 촉을 두고, 손가락을 관통해 반대쪽으로 돌아가지 않도록 한다.
            Aim(point, right.TransformDirection(ShaftAxis), 1);
            point.parent.position = right.TransformPoint(ShaftPalm);
        }

        internal void Lance(Transform root,Transform point,float phase,float dt,float ready,float strength,int form)
        {
            if (strength <= 0 || !point || !handle) return;
            bool cross = form == 1, quick = form == 2;
            // 몸 뒤로 창을 가져가면서 팔꿈치를 접는다. 팔이 다 올라간 채 대기하는 구간을 만들지 않는다.
            float load = Ease(quick ? -40 : -49, quick ? -12 : -11,dt);
            float pull = FishmanMotion.Beat(dt,-38,-16,-2);
            float release = Ease(quick ? -12 : -16,.8f,dt);
            float follow = Ease(-1,17,dt);
            float home = Ease(20,62,dt);
            float wind = Mathf.Sin(phase-.55f);
            float breath = Mathf.Sin(phase);
            float aim = load*(1-Ease(-16,5,dt));
            float extend = FishmanMotion.Beat(dt,-14,-1,10);
            float whip = FishmanMotion.Beat(dt,-18,-8,2);
            var up = root.up;
            var side = root.right;
            var front = root.forward;
            float guard = 1-Ease(-47,-16,dt)+Ease(21,53,dt);
            float yaw = (6+8*ready+2*wind)*guard + (cross?13:3)*aim + 6.3f*pull;
            // 오른손으로 던진 뒤 무게가 왼쪽 디딤발 위를 지나고 시선은 창을 따라간다.
            float finish = Ease(-5,12,dt) * Ease(45,18,dt) * strength;
            if (finish > 0f)
            {
                var gaze = head.rotation;
                spine.rotation = Quaternion.AngleAxis(12f*finish,side)*Quaternion.AngleAxis(-10f*finish,up)*spine.rotation;
                chest.rotation = Quaternion.AngleAxis(5f*finish,side)*Quaternion.AngleAxis(-7f*finish,up)*chest.rotation;
                head.rotation = Quaternion.Slerp(head.rotation,gaze,.82f*finish);
            }
            chest.rotation = Quaternion.AngleAxis(yaw*strength,up)*chest.rotation;
            head.rotation = Quaternion.AngleAxis(-yaw*strength*.83f,up)*head.rotation;
            var wait = new Vector3(.31f+.035f*ready,-.717f+.042f*ready+.031f*breath,.371f+.047f*wind);
            var back = cross ? new Vector3(.74f,.206f,-.334f) : quick ? new Vector3(.54f,.36f,-.18f) : new Vector3(.427f,.073f,-.65f);
            var cast = cross ? new Vector3(.38f,.046f,.84f) : new Vector3(.14f,.06f,.92f);
            var drop = new Vector3(-.276f,-.70f,.459f);
            var reach = Vector3.Lerp(wait,back,load);
            reach = Vector3.Lerp(reach,cast,release);
            reach.y += (cross?.07f:.212f)*whip - .081f*pull;
            reach.x += .101f*pull;
            reach.z -= .082f*pull;
            reach.x += .253f * Mathf.Sin(Mathf.PI*load) + (cross?.13f:0)*whip;
            reach = Vector3.Lerp(reach,drop,follow);
            reach = Vector3.Lerp(reach,wait,home);
            reach.x += .132f*Mathf.Sin(home*Mathf.PI);
            var marker = new Vector3(-.17f - .057f*Mathf.Sin(phase*.5f - 1.08f),
                -.537f+.135f*ready+.073f*Mathf.Sin(phase-1.17f),.625f);
            var lead = Vector3.Lerp(marker,new Vector3(.055f,-.059f,.93f),aim);
            lead += new Vector3(-.023f,.12f,.035f)*FishmanMotion.Beat(dt,-34,-17,-8);
            lead = Vector3.Lerp(lead,new Vector3(-.58f,-.42f,.03f),FishmanMotion.Beat(dt,-13,6,32));
            Limb(left,lead, -side-up*.79f-front*.55f, openLeft, leftFinger,leftLittle,true);
            float windup = FishmanMotion.Beat(dt,-56,-37,-16);
            var axis = front+side*(.228f+.026f*wind - .258f*release + .25f*home - (cross?.302f:.106f)*aim)
                        +up*(-.081f+.013f*ready+.012f*breath + (cross?.142f:.224f)*aim +.059f*extend-.040f*(follow-home) + .12f*windup);
            axis.Normalize();
            // 원본 손잡이에서 추출한 쥐는 축. 손목과 창을 따로 조준하지 않는다.
            var socket = ShaftPalm;
            var bore = ShaftAxis;
            var elbow = right.parent;
            var upper = elbow.parent;
            var ideal = side*reach.x+up*reach.y+front*reach.z;
            // 촉은 목표에 두고, 다음 창을 쥐기 전 빈손부터 허리 옆에서 안쪽으로 돌린다.
            float spin = -64f+146f*load-23f*pull+27f*release+11f*follow-184f*Ease(7,58,dt);
            var tangent = Vector3.ProjectOnPlane(side*Mathf.Cos(spin*Mathf.Deg2Rad)+up*Mathf.Sin(spin*Mathf.Deg2Rad),axis).normalized;
            var facing = Quaternion.LookRotation(axis,tangent) * Quaternion.Inverse(Quaternion.LookRotation(bore,socket));
            float phi = (68+31*load-48*release+12*follow+5*home)*Mathf.Deg2Rad;
            var direction = tangent*Mathf.Sin(phi)+axis*Mathf.Cos(phi);
            //  손을 떠난 뒤 팔꿈치와 전완이 앞으로 풀리고, 손바닥이 먼저 아래로 접힌다.
            float swing = Ease(0,8,dt)*Ease(54,30,dt);
            var fling = Vector3.Lerp(front*.89f-up*.22f-side*.31f,
                front*.47f-up*.813f-side*.264f,Ease(4,23,dt));
            fling = Vector3.Slerp(fling,front*.65f-up*.72f-side*.11f,Ease(21,45,dt));
            var turn = Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(direction,fling),swing);
            direction = turn*direction;
            facing = turn*facing;
            var baseHand = Quaternion.FromToRotation(openRight*socket,right.localPosition)*openRight;
            var fore = facing*Quaternion.Inverse(baseHand);
            fore = Quaternion.FromToRotation(fore*right.localPosition,direction)*fore;
            var pole = (ideal*Length(right)-direction*Vector3.Distance(right.position,elbow.position)).normalized;
            float over = FishmanMotion.Beat(dt,-14,0,14);
            var straight = (front*.935f + side*.309f + up*(.212f-.43f*follow)).normalized;
            pole = Vector3.Slerp(pole,straight,.9f*over);
            var restUp = new Vector3(.49f,-.84f,-.23f);
            var normal = Vector3.ProjectOnPlane(-up*.80f + side*.611f - front*.48f, pole);
            upper.rotation=Quaternion.Slerp(upper.rotation, Quaternion.LookRotation(pole,normal)*Quaternion.Inverse(Quaternion.LookRotation(elbow.localPosition,restUp)),strength);
            elbow.rotation=Quaternion.Slerp(elbow.rotation,fore,strength);
            right.rotation=Quaternion.Slerp(right.rotation,facing,strength);
            Aim(point,axis,strength);
            point.parent.position=Vector3.Lerp(point.parent.position,right.TransformPoint(socket),strength);
            float open = Ease(0,5,dt)*Ease(27,10,dt)*strength;
            if (open > 0)
            {
                // 창이 손을 실제로 떠난 뒤에만 손가락 힘을 바깥쪽부터 순서대로 푼다.
                var flick=Vector3.Slerp(front,front*.67f-up*.49f-side*.16f,Ease(4,21,dt));
                RelaxDigit(rightFinger,flick,open);
                RelaxDigit(middle,flick,Ease(.8f,6.6f,dt)*Ease(23,9,dt)*strength);
                RelaxDigit(little,flick,Ease(1.6f,8,dt)*Ease(19,9,dt)*strength);
            }

            void Limb(Transform hand,Vector3 local,Vector3 pole,Quaternion rest,Transform inner,Transform outer,bool leadSide)
            {
                var offset = side*local.x + up*local.y + front*local.z;
                var elbow = hand.parent;
                var upper = elbow.parent;
                Reach(hand,upper.position+offset*Length(hand),pole,strength);
                var fore = hand.position - elbow.position;
                var plane = Vector3.Cross(fore,elbow.position-upper.position);
                if (plane.sqrMagnitude>1e-8f)
                {
                    var bind = leadSide ? new Vector3(.67f,-.66f,.34f) : new Vector3(.57f,-.81f,-.12f);
                    var pose = Quaternion.LookRotation(fore,plane)*Quaternion.Inverse(Quaternion.LookRotation(hand.localPosition,bind));
                    var roll = leadSide ? -8*aim+4*follow : 21*aim-11*extend-18*(follow-home);
                    elbow.rotation = Quaternion.Slerp(elbow.rotation,Quaternion.AngleAxis(roll,fore)*pose,strength);
                }
                hand.localRotation = Quaternion.Slerp(hand.localRotation,rest,strength);
                var palm = (inner.position+outer.position)*.5f-hand.position;
                float flex = leadSide ? .81f-.085f*aim : .84f+.083f*aim-.077f*extend+.08f*(follow-home);
                hand.rotation = Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(palm,fore),strength*flex)*hand.rotation;
            }
        }

        internal void Carry(Transform root, Transform point, float phase, float weight, float ready, float height)
        {
            var side = root.right;
            var front = root.forward;
            var up = root.up;
            float wind = Mathf.Sin(phase);
            float arm = Mathf.Sin(phase - .85f);
            var originalAxis = point ? point.position - point.parent.position : front;
            float yaw = weight * (10f + 13f * ready + 4f * wind);
            chest.rotation = Quaternion.AngleAxis(yaw, up) * chest.rotation;
            head.rotation = Quaternion.AngleAxis(-yaw * .86f, up) * head.rotation;
            // 1차 대기는 골반 옆, 예고 시 그립을 어깨 아래로 당기고 자유로운 팔을 앞으로 내민다.
            Brace(left, side * (-.33f + .54f * ready) - up * (.42f - .50f * ready - .07f * arm) + front * .89f,
                -side - up - front * .4f, weight, .75f);
            Brace(right, side * .56f + up * (-.70f + .794f * ready + .026f * arm + height)
                + front * (.49f - .16f * ready), side * .62f - up - front * .93f, weight, .42f);
            // 손목을 접어 창을 매다는 대신 아래팔이 이어지는 방향으로 손잡이를 받친다.
            if (point)
            {
                var grip = point.parent.position - right.position;
                var wrist = right.position - right.parent.position;
                if (grip.sqrMagnitude > 1e-7f)
                {
                    var direction = wrist.normalized + front * .26f + side * .28f + up * (.36f * ready);
                    var straighten = Quaternion.FromToRotation(grip, direction);
                    right.rotation = Quaternion.Slerp(Quaternion.identity, straighten, weight) * right.rotation;
                }
            }
            // 손목이 돌아가는 도중에도 창의 축은 기본 자세와 투척 사이를 한 번만 보간한다.
            var target = front + up * (-.04f + .34f * ready + .019f * arm + height)
                       + side * (.26f + .03f * wind);
            if (originalAxis.sqrMagnitude > 1e-7f)
                Grip(root, point, target, 24f - 7f * ready, weight);
        }

        // 돌팔매는 차례를 기다릴 때 선행 공격을 눈으로 따라간다.
        internal void Watch(float yaw)
        {
            if (yaw != 0) head.rotation = Quaternion.AngleAxis(yaw, Vector3.up) * head.rotation;
        }

        // 클립 시간을 바꾸지 않고 어깨와 팔에만 앞박과 뒷박을 더한다.
        internal void Action(Move style, Transform root, FishmanArt.Take take, float at, Transform recipient, float power)
        {
            float weight = Mathf.Clamp01(power * Ease(0, 12, at) * Ease(take.Last, take.Last - 17, at));
            if (weight <= 0) return;
            float hit = take.release < 0 ? take.contact : take.release;
            var up = root.up;
            var forward = root.forward;
            var side = root.right;
            var leftPole = -side - up * .86f - forward * .48f;
            var rightPole = side - up * .84f - forward * .42f;

            float Beat(float a, float b, float c) => Ease(a, b, at) * Ease(c, b, at);
            void Coil(float twist, float nod)
            {
                chest.rotation = Quaternion.AngleAxis(twist * weight, up) * chest.rotation;
                head.rotation = Quaternion.AngleAxis(-twist * .68f * weight, up)
                    * Quaternion.AngleAxis(nod * weight, side) * head.rotation;
            }

            if (recipient)
            {
                // 몸통의 방향은 원본 치유 클립이 담당한다. 손은 현재 아군의 실제 위치를 향한다.
                var aim = Vector3.ProjectOnPlane(recipient.position - root.position, up);
                if (aim.sqrMagnitude < .0001f) return;
                forward = aim.normalized;
                side = Vector3.Cross(up, forward);
                rightPole = side - up - forward * .53f;
                // 아군을 본 뒤 빈손을 접고, 내밀어 전한 뒤 손목이 마지막에 내려온다.
                float gather = Beat(hit - 89, hit - 34, hit);
                float give = Beat(hit - 21, hit + 1, hit + 38);
                float fold = Beat(hit + 5, hit + 32, hit + 68);
                float arm = Beat(hit - 78, hit - 29, hit + 8) + give + .6f * fold;
                Coil(7 * gather - 9 * give + 5 * fold, 5 * gather - 7 * give + 4 * fold);
                var cue = forward * (.42f + .51f * give) + side * (.28f - .29f * gather)
                    + up * (.17f + .27f * gather + .09f * give - .42f * fold);
                // 시전 손과 왼팔 방패를 분리해 들어 올릴 때 손끝이 보이게 한다.
                float present = Beat(hit - 45, hit - 7, hit + 17);
                cue += up * (.23f * present) + forward * (.08f * present);
                Brace(right, cue, rightPole, weight * Mathf.Clamp01(arm) * .92f, .62f);
                var close = forward * .33f - side * .36f - up * (.42f + .17f * gather);
                Brace(left, close, -side - up * .65f, weight * Mathf.Clamp01(arm) * .87f, .85f);
                return;
            }
            if (hit < 0)
            {
                bool wall = style == Move.Taunt;
                float brace = wall ? take.Last * .61f : take.Last * .415f;
                float draw = Beat(brace - 44, brace - 15, brace);
                float spread = Beat(brace - 14, brace + 2, brace + 30);
                float fall = Beat(brace + 4, brace + 23, brace + 48);
                Coil(-6 * draw + 9 * spread - 3 * fall, 6 * draw - 10 * spread + 4 * fall);
                if (wall)
                {
                    // 도발은 방패를 비스듬히 열어 빈손을 보인 뒤 안쪽으로 돌아온다.
                    float open = Beat(brace - 55, brace - 18, brace + 3);
                    float rap = Beat(brace - 16, brace + 1, brace + 17);
                    float settle = Beat(brace + 1, brace + 14, brace + 38);
                    Coil(-12 * open + 7 * rap, 6 * open - 2 * settle);
                    var boardArc = forward * (.53f + .29f * rap - .10f * open)
                                 - side * (.08f + .45f * open - .12f * rap)
                                 + up * (-.22f + .04f * open + .10f * rap - .18f * settle);
                    float reach = weight * Mathf.Clamp01(open + rap + .8f * settle);
                    Brace(left, boardArc, leftPole, reach, .97f);
                    left.rotation = Quaternion.AngleAxis((-26 * open + 7 * settle) * weight, up)
                                  * Quaternion.AngleAxis((-11 * open + 6 * settle) * weight, forward) * left.rotation;
                    var beckon = side * (.25f + .41f * open - .56f * rap)
                               + forward * (.46f + .13f * open + .19f * rap)
                               + up * (-.18f + .57f * open + .08f * rap - .18f * settle);
                    Brace(right, beckon, rightPole, reach, .43f);
                }
                else
                {
                    // 가시를 세울 때 앞팔을 가슴 위에 걸치고, 뒤손은 넓게 열어 무게를 받는다.
                    float wind = Beat(3,brace-18,brace+2);
                    float show = Beat(brace-18,brace+2,brace+23);
                    float catchUp = Beat(brace,brace+15,brace+45);
                    float guard = Ease(brace-18,brace+12,at) * Ease(take.Last,take.Last-28,at);
                    float hold = Ease(0,21,at)*Ease(take.Last,take.Last-27,at);
                    var sideHand=forward*(.508f+.126f*wind+.241f*guard)
                        -side*(.436f+.093f*wind-.344f*guard)
                        +up*(-.468f+.118f*wind+.246f*guard+.048f*show);
                    var broad=forward*(.405f-.19f*wind+.213f*catchUp+.219f*guard)
                        +side*(.481f+.092f*wind+.170f*show-.23f*guard)
                        +up*(-.424f+.096f*wind+.230f*show-.102f*catchUp+.239f*guard);
                    Coil(6*wind-12*guard+5*catchUp,7*guard);
                    chest.rotation = Quaternion.AngleAxis((7*wind+13*guard)*hold,side)*chest.rotation;
                    Brace(left,sideHand,-side-up*.51f-forward*.25f,hold);
                    Brace(right,broad,side-up*.43f-forward*.39f,hold);
                    left.localRotation = Quaternion.Slerp(left.localRotation,openLeft,.57f*hold);
                    right.localRotation = Quaternion.Slerp(right.localRotation,openRight,.53f*hold);
                }
                return;
            }

            float drawBack = Beat(hit - 24, hit - 9, hit);
            float drive = Beat(hit, hit + 6, hit + 18);
            float rest = Beat(hit + 6, hit + 18, hit + 38);
            if (take.second > 0)
            {
                drawBack += Beat(take.second - 27, take.second - 9, take.second);
                drive += Beat(take.second, take.second + 6, take.second + 18);
                rest += Beat(take.second + 7, take.second + 18, take.second + 38);
            }
            if (take.release >= 0)
            {
                // 돌은 왼손으로 던진다. 손을 떠나는 순간에는 원래 조준점으로 돌아온다.
                float sign = style == Move.Stone ? -1 : 1;
                float stretch = Beat(hit - (style == Move.Stone ? 27 : 36), hit - 12, hit);
                float sweep = Beat(hit, hit + 10, hit + 29);
                float relax = Beat(hit + 12, hit + 33, Mathf.Min(hit + 70, take.Last));
                float torque = style == Move.Stone ? 1.42f : 1f;
                Coil(sign * (torque * (14 * stretch - 12 * sweep) + 5 * relax), 4 * drawBack - 6 * drive + 4 * rest);
                if (style == Move.Stone)
                {
                    // 반대 팔이 목표를 짚고 먼저 옆구리로 돌아온다.
                    float counter = Beat(hit - 28, hit - 13, hit + 6);
                    float tuck = Beat(hit - 14, hit + 1, hit + 20);
                    Brace(right, forward * (1.08f - .64f * tuck) + side * (.18f + .32f * tuck)
                        - up * (.07f + .49f * tuck), rightPole, weight * (.78f * counter + .58f * tuck));
                }
                if (style == Move.Drain)
                {
                    // 양팔을 한 번에 대기로 접지 않고 주도 손이 뻗은 뒤 반대 손이 가슴에 따라온다.
                    float reach = Beat(hit, hit + 8, hit + 36);
                    float easeOff = Beat(hit + 9, hit + 32, hit + 77);
                    Brace(right, forward * (.89f - .44f * easeOff) + side * (.10f + .21f * easeOff)
                        - up * (.15f + .44f * easeOff), rightPole, weight * (.5f * reach + .44f * easeOff), .5f);
                    Brace(left, forward * (.51f + .14f * easeOff) - side * .36f
                        - up * (.28f - .20f * reach), leftPole, weight * (.54f * reach + .33f * easeOff), .58f);
                    float spill=weight*Beat(hit+2,hit+14,hit+36);
                    RelaxDigit(rightFinger,forward,spill*.59f);
                    RelaxDigit(middle,forward,spill*.44f);
                }
                return;
            }
            if (style == Move.Double || style == Move.Hit)
            {
                // 오른쪽 어깨를 접고, 끝이 닿은 뒤에 팔꿈치를 뒤로 당긴다.
                bool pair = take.second > 0;
                float pull = Beat(hit - 36, hit - 16, hit);
                float trail = Beat(hit + 1, hit + 12, hit + 34);
                float second = pair ? Beat(take.second - 34, take.second - 13, take.second) : 0;
                float settle = pair ? Beat(take.second + 1, take.second + 14, take.second + 39) : 0;
                // 가슴을 크게 뒤틀기 전에 작살 팔꿈치가 접히고 반대 팔은 정면에 남는다.
                float gather = pair ? Beat(take.second - 28,take.second - 10,take.second) : 0;
                float chamber = Beat(hit-22,hit-9,hit);
                Coil(8f * drawBack - 4f * drive + 4f * rest
                   + (pair ? 4 : 7) * pull - 6 * trail + 11 * second - 8 * settle
                   - (pair ? 8.5f : 6f)*chamber - 15.5f*gather,
                   3.5f * drawBack - 3 * drive - 5 * pull + 3 * trail - 7 * second + 4 * settle);
                // 연타는 첫 회수 중 방패 쪽으로 체중을 옮겼다가 두번째에 더 깊이 휘감는다.
                float roll = (pair ? -3 : 4) * pull + 3 * trail + 5 * second - 5 * settle;
                chest.rotation = Quaternion.AngleAxis(weight * roll, forward) * chest.rotation;
                head.rotation = Quaternion.AngleAxis(-weight * roll * .65f, forward) * head.rotation;
                return;
            }
            if (style == Move.Spike && take.contact >= 0)
            {
                // 배를 먼저 내밀고 팔은 뒤에 남긴다. 앞발로 버틸 때 양손이 늦게 따라온다.
                float load = Beat(hit-46,hit-33,hit-19);
                float launch = Beat(hit-39,hit-23,hit-9);
                float fan = Beat(hit-22,hit,hit+17);
                float land = Beat(hit+1,hit+11,hit+26);
                float retreat = Beat(hit+17,hit+30,hit+49);
                float down = Beat(hit+29,hit+44,hit+62);
                // 몸통 충돌 때 턱은 가슴 위에 남긴다. 고개를 먼저 박지 않는다.
                float tuck = Beat(hit-1,hit+9,hit+18);
                // 첫 지지발 쪽으로 무게를 받고, 뒤로 빠질 때 시선은 상대에게 남긴다.
                float plant = Beat(hit+8,hit+17,hit+29);
                float pull = Beat(hit+16,hit+29,hit+44);
                float brake = Beat(hit+31,hit+42,hit+55);
                Coil(7*load-6*launch+10*fan-3*land+5*down-4*plant+8*pull-3*brake,4*load+fan-12*tuck+2*land+2*plant-3*pull+2*brake);
                chest.rotation = Quaternion.AngleAxis((-6*launch+8*fan-5*land-2*plant+4*pull-2*brake)*weight, forward)*chest.rotation;
                void Sweep(Transform hand, bool lead)
                {
                    float sign = lead?-1:1;
                    // 한 팔은 먼저 벌려 받치고 반대 팔은 충돌이 지난 뒤에 접는다.
                    float leadFan = lead ? Beat(hit-25,hit-2,hit+16) : Beat(hit-19,hit+2,hit+20);
                    float follow = lead ? Beat(hit-1,hit+12,hit+29) : Beat(hit+2,hit+16,hit+32);
                    float lag = lead ? Beat(hit+12,hit+23,hit+36) : Beat(hit+16,hit+28,hit+41);
                    float catchArm = lead ? Beat(hit+27,hit+38,hit+51) : Beat(hit+31,hit+42,hit+55);
                    var offset = side*sign*(.420f+.119f*launch+.244f*leadFan-.052f*follow+.056f*down+.078f*lag-.053f*catchArm)
                        +up*(-.515f+.174f*load+.064f*launch+(.226f-.012f*sign)*leadFan+.077f*follow-.034f*retreat
                            +(.055f-.074f*sign)*lag+(.017f+.068f*sign)*catchArm)
                        +forward*(.487f+.118f*load-.408f*launch-.594f*leadFan+.140f*follow+.065f*retreat-.077f*down
                            +(.05f-.123f*sign)*lag-(.064f-.138f*sign)*catchArm);
                    var e = hand.parent;
                    var shoulder = e.parent;
                    var pole = side*sign-up*.49f-forward*.88f;
                    Reach(hand,shoulder.position+offset*Length(hand),pole,weight);
                    var fore = hand.position-e.position;
                    var plane = Vector3.Cross(fore,e.position-shoulder.position);
                    var basis = lead ? new Vector3(.67f,-.66f,.34f) : new Vector3(.57f,-.81f,-.12f);
                    if (plane.sqrMagnitude>.000001f)
                    {
                        var q = Quaternion.LookRotation(fore,plane)*Quaternion.Inverse(Quaternion.LookRotation(hand.localPosition,basis));
                        e.rotation = Quaternion.Slerp(e.rotation,Quaternion.AngleAxis(sign*(12+14*fan-8*land),fore)*q,weight);
                    }
                    hand.localRotation = Quaternion.Slerp(hand.localRotation, lead?openLeft:openRight, weight);
                    var palm = lead?(leftFinger.position+leftLittle.position)*.5f:(rightFinger.position+little.position)*.5f;
                    hand.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(palm-hand.position,fore),.72f*weight)*hand.rotation;
                }
                Sweep(left,true);
                Sweep(right,false);
                return;
            }
            if (style == Move.Spike)
            {
                Coil(-7 * drawBack + 6 * drive, 7 * drawBack - 9 * drive + 5 * rest);
                float brace = Beat(hit - 28, hit - 10, hit);
                float pass = Beat(hit + 1, hit + 9, hit + 26);
                Coil(11 * brace - 7 * pass, 6 * brace - 4 * pass);
                var pack = forward * (.57f - .31f * drive) - up * (.34f - .23f * drive);
                var fan = side * (.38f + .38f * drive);
                float w = weight * (.82f * drawBack + .54f * drive + .33f * rest);
                Brace(left, pack - fan - up * (.29f * brace - .24f * pass), leftPole, w);
                Brace(right, pack + fan + up * (.19f * brace - .24f * pass), rightPole, w);
            }
            else
            {
                bool wall = style == Move.Taunt;
                float push = Beat(hit - 7, hit, hit + 11);
                Coil((wall ? -1 : 1) * (12 * drawBack - 7 * drive + 6 * rest), 5 * drawBack - 4 * drive);
                if (wall)
                {
                    // 밀치기는 어깨를 보이며 낮게 당겼다가 짧게 전진시킨다. 판정 순간에는 기본 위치다.
                    float open = Beat(hit - 35, hit - 13, hit);
                    float giveWay = Beat(hit + 1, hit + 9, hit + 29);
                    var boardArc = forward * (.49f + .39f * push) - side * (.13f - .24f * push)
                        + up * (-.23f + .085f * drawBack + .115f * push - .08f * drive);
                    boardArc -= side * (.24f * open + .12f * giveWay) + up * (.39f * open + .27f * giveWay);
                    head.rotation=Quaternion.AngleAxis(-8f*(open+giveWay)*weight,side)*head.rotation;
                    Brace(left, boardArc, leftPole, weight * Mathf.Clamp01(.66f * open + .74f * push + .62f * giveWay), .94f);
                    left.rotation = Quaternion.AngleAxis((-12 * open + 6 * giveWay) * weight, up) * left.rotation;
                    var weightArm = side * (.48f + .29f * open - .18f * giveWay)
                                  + forward * (.08f - .47f * open + .38f * giveWay)
                                  - up * (.49f - .32f * open - .16f * giveWay);
                    Brace(right, weightArm, rightPole, weight * (.79f * open + .62f * giveWay), .35f);
                }
                else
                {
                    // 방패는 준비 중에 살짝 걷고 빈손을 돌려받는 동안 늦게 몸으로 당긴다.
                    float fold = Beat(hit - 27, hit - 9, hit);
                    float returnArm = Beat(hit + 1, hit + 13, hit + 34);
                    Brace(left, forward * (.30f + .25f * returnArm) - side * (.52f - .26f * returnArm)
                          - up * (.37f + .14f * fold), leftPole, weight * (.61f * fold + .56f * returnArm), .81f);
                    left.rotation = Quaternion.AngleAxis((-17 * fold + 9 * returnArm) * weight, up) * left.rotation;
                    Brace(right, forward * (.26f + .71f * push) + side * (.46f - .48f * push)
                        + up * (.07f - .26f * push), rightPole, weight * Mathf.Clamp01(.65f * drawBack + .8f * push), .65f);
                }
            }
        }

        // 창은 두 손으로 유도하고 작살은 반대 손에 든 방패를 독립적으로 받친다.
        // 왼손의 기존 판자를 북처럼 몸 안으로 기울여 오른손이 닿은 뒤 아군 쪽으로 펼친다.
        // 판자를 받치는 팔이 몸을 가로지르는 동안만 회전 속도를 제한한다.
        Quaternion lastGuardArm, lastGuardElbow;
        float lastGuardFrame, lastSpearAge = -200;
        Quaternion lastSpearWrist;
        internal void Wall(Transform root, FishmanArt.Take clip, float at, float drive)
        {
            if (!left || !right) return;
            var up = root.up;
            var side = root.right;
            var fwd = root.forward;
            var weight = drive*Ease(0,18,at)*Ease(clip.Last,clip.Last-21,at);
            if (clip.contact >= 0)
            {
                float dt = at - clip.contact;
                var elbow = right.parent;
                var upper = elbow.parent;
                float delta = at - lastGuardFrame;
                if (dt > -32 && dt < 19 && delta > 0 && delta < 7)
                {
                    float limit = Mathf.Lerp(5.1f,15, Ease(5,18,dt));
                    upper.localRotation = Quaternion.RotateTowards(lastGuardArm, upper.localRotation, limit*delta);
                    elbow.localRotation = Quaternion.RotateTowards(lastGuardElbow, elbow.localRotation, Mathf.Lerp(6.8f,17,Ease(6,17,dt))*delta);
                }
                lastGuardArm = upper.localRotation;
                lastGuardElbow = elbow.localRotation;
                lastGuardFrame = at;
                // 전진 직전에 방패 앞으로 몸을 숨기고, 닿은 다음 팔이 먼저 충격을 받는다.
                float load = FishmanMotion.Beat(dt,-31,-16,-3)*drive;
                float check = FishmanMotion.Beat(dt,0,6,18)*drive;
                float rebound = FishmanMotion.Beat(dt,3,11,23)*drive;
                // 방패 돌진 전 빈손은 턱 아래로 접고 충돌 뒤에 앞으로 따라온다.
                float tuck=FishmanMotion.Beat(dt,-37,-18,-6)*drive;
                if(tuck>0)
                {
                    Brace(right,fwd*.37f+side*.34f-up*.247f,side-up*.89f-fwd*.81f,.63f*tuck);
                    right.localRotation=Quaternion.Slerp(right.localRotation,openRight,.62f*tuck);
                }
                var look = head.rotation;
                chest.rotation = Quaternion.AngleAxis(-6.3f*check+3.1f*load,up)
                    * Quaternion.AngleAxis(-4.6f*check+3.8f*rebound-3.3f*load,side)*chest.rotation;
                head.rotation = Quaternion.Slerp(head.rotation,look,.78f);
                var grip = left.rotation;
                var cover = left.position + (fwd*(-.112f*load-.131f*check+.068f*rebound)
                    +up*(.097f*load-.022f*check-.018f*rebound)-side*.042f*load)*root.lossyScale.y;
                Reach(left,cover,-side-up*1.1f-fwd*.4f,Mathf.Clamp01(load+check+rebound)*.59f);
                left.rotation = Quaternion.AngleAxis(-8.8f*check+4.1f*load+2.2f*rebound,up)
                    *Quaternion.AngleAxis(-4.8f*check+2.5f*rebound,side)*grip;
                return;
            }
            if (weight <= 0) return;
            if (clip.contact < 0)
            {
                float still = Ease(4,21,at)*Ease(53,29,at)+Ease(113,128,at)*Ease(150,137,at);
                float mark = clip.Last*.61f;
                float dt = at-mark;
                float open = FishmanMotion.Beat(dt,-62,-27,-6);
                float gather = FishmanMotion.Beat(dt,-21,-3,10);
                float sweep = FishmanMotion.Beat(dt,-7,0,8);
                float press = FishmanMotion.Beat(dt,-7,10,34);
                float cover = Ease(-27,-8,dt)*Ease(34,17,dt);
                float scale = Mathf.Abs(root.lossyScale.y);
                var rot = left.rotation;
                var palm = left.position + (side*(-.049f*still + .044f*open - .112f*cover)
                    - up*(.048f*still + .17f*cover + .047f*open) - fwd*(.223f*gather+.053f*cover))*scale;
                // 외형 조절로 팔 길이가 바뀌어도 몸을 다시 펴는 순간에 팔꿈치를 다 펴지 않는다.
                var elbow = left.parent;
                var shoulder = elbow.parent;
                float length = Vector3.Distance(elbow.position, shoulder.position) +
                    Vector3.Distance(left.position, elbow.position);
                var axis = palm - shoulder.position;
                float d = axis.magnitude;
                float extra = d - .78f*length;
                if (extra > 0 && length > .005f)
                {
                    float cap = .145f*length;
                    float reach = .78f*length + cap*extra/(cap+extra);
                    palm = Vector3.Lerp(palm,shoulder.position+axis*(reach/d),1-cover);
                }
                Reach(left,palm,-side-up*.87f-fwd*.25f,weight);
                left.rotation = Quaternion.AngleAxis(16f*cover*weight,side)
                    * Quaternion.AngleAxis(-7f*cover*weight,up)*Quaternion.Slerp(left.rotation,rot,weight);
                var call = right.position+(side*(.132f*still+.092f*press)-fwd*(.08f*still)+up*(.054f*open))*scale;
                float knock = Ease(-13,0,dt)*Ease(10,0,dt);
                if (board != null)
                    call = Vector3.Lerp(call,board.Knock - (.093f*fwd+.012f*up)*scale,knock);
                Reach(right,call,side-up*.79f-fwd*.23f,weight);
                chest.rotation = Quaternion.AngleAxis((-6.5f*cover+4*press)*weight,side)*chest.rotation;
                head.rotation = Quaternion.AngleAxis((-3*cover+4*sweep)*weight,side)*head.rotation;
            }
        }

        internal void MendBeat(Transform root, FishmanArt.Take take, float frame, Transform target, Vector3 goal, float amount)
        {
            float hit = take.contact;
            float strength = amount * Ease(0, 12, frame) * Ease(take.Last, take.Last - 20, frame);
            if (amount <= 0) return;
            var up = root.up;
            var aim = root.forward;
            var side = Vector3.Cross(up, aim);
            float Beat(float a, float b, float c) => FishmanMotion.Beat(frame,hit+a,hit+b,hit+c);
            // 지팡이를 든 왼팔이 먼저 올라오고, 빈손은 그 뒤에 물을 떠 올리듯 열린다.
            right.localRotation = Quaternion.Slerp(right.localRotation, openRight, amount);
            left.localRotation = Quaternion.Slerp(left.localRotation, openLeft, amount * .87f);
            if (target)
            {
                float gather = Beat(-94, -41, -10);
                float cup = Beat(-76, -33, 4);
                float lift = Beat(-46, -15, 14);
                float pour = Beat(-22, 3, 36);
                float relax = Beat(1, 28, 69);
                float hold = strength * Ease(0, 25, frame) * Ease(take.Last, take.Last - 29, frame);
                var grip = aim * (.52f + .15f * gather + .055f * pour)
                    - side * (.32f - .15f * gather + .058f * lift)
                    + up * (-.38f + .24f * gather + .61f * lift - .08f * relax);
                Brace(left, grip, -side - up * .64f - aim * .36f, hold * .94f);
                left.localRotation = Quaternion.Slerp(left.localRotation, openLeft, hold * .94f);
                var palm = aim * (.56f + .16f * cup + .19f * pour - .063f * relax)
                    + side * (.22f - .34f * cup + .16f * pour)
                    + up * (-.26f + .20f * cup + .155f * lift + .071f * pour - .112f * relax);
                Brace(right, palm, side - up * .8f - aim * .35f, hold * .93f);
                right.localRotation = Quaternion.Slerp(right.localRotation, openRight, hold);
                // 빈손이 눈까지 올라오지 않게 가슴 아래서 펴고 손끝은 바깥을 향해 늦게 풀린다.
                if (rightFinger && little)
                {
                    var fingers = (.5f * (rightFinger.position + little.position) - right.position).normalized;
                    var openDirection = aim + side * (.29f * pour - .27f * cup) + up * (.20f * cup - .30f * relax);
                    var turn = Quaternion.FromToRotation(fingers,openDirection);
                    float soften = .32f * cup + .53f * lift + .44f * pour;
                    right.rotation = Quaternion.RotateTowards(Quaternion.identity,turn,42f * Mathf.Min(1, soften) * hold) * right.rotation;
                }
                float release = hold * (.44f + .26f * lift + .19f * pour);
                RelaxDigit(rightFinger, aim, release);
                RelaxDigit(middle, aim, release);
                return;
            }
            float thrust = Beat(-16, 0, 13);
            float pull = Beat(-28, -10, 1);
            float brake = Beat(0, 8, 25);
            var focus = aim * (.57f - .08f * pull + .065f * brake) - side * (.27f + .11f * brake)
                - up * (.47f - .13f * pull + .075f * brake);
            var lead = left.parent.parent.position + focus * Length(left);
            var impact = goal + (.009f * up - .325f * aim - .067f * side) * Mathf.Abs(root.lossyScale.y);
            Reach(left, Vector3.Lerp(lead, impact, thrust), -side - up * .75f - aim * .32f, strength);
            left.localRotation = Quaternion.Slerp(left.localRotation, openLeft, strength);
            Brace(right, aim*(.51f - .49f*thrust+.16f*pull)+side*(.33f+.19f*thrust)
                -up*(.38f - .31f*pull + .054f*brake), side-up-aim*.53f, strength*.94f);
            right.localRotation = Quaternion.Slerp(right.localRotation, openRight,strength*.96f);
        }

        Quaternion bracedShoulder, bracedElbow;
        float thrustAge = -200;
        internal void Sequence(Transform root, Transform point, bool shield, float age, float weight, float linger, bool secondStroke, bool shortDraw, bool closing)
        {
            float Wave(float a,float b,float c) => FishmanMotion.Beat(age,a,b,c)*weight;
            float cock = Wave(-24,-12,-4);
            float unwind = Wave(-13,-5,.3f);
            float stretch = Wave(-3,1.7f,6);
            float recoil = Wave(.2f,7,16);
            float trail = shield ? Wave(5,14,24) : Wave(5,13,21);
            float approach = shield && !secondStroke ? (age+29)/18 : (age+23)/12;
            float gate = weight*Mathf.SmoothStep(0,1,Mathf.Min(approach, (21-age)/11));
            if (gate<=0f && linger<=0) return;
            // 같은 순서로 세 번 이상 찌를 때만, 중간에는 짧게 겨누고 끝에는 방패를 앞세운다.
            float quick = shortDraw ? Wave(-26, -12, -.7f) : 0;
            float loadLast = closing ? Wave(-23, -11, -2) : 0;
            float settleLast = closing ? Wave(-1, 4, 16) : 0;
            var forward=root.forward;
            var side=root.right;
            var up=root.up;
            var guarded=left.position;
            var guardRotation=left.rotation;
            var start=right.position;
            var rotation=right.rotation;
            var looking=head.rotation;
            float cradle = shield ? weight*linger : 0;
            float brace = shield ? 1f : .47f;
            float yaw = brace*(3*cock-8*unwind+6*recoil-3*trail);
            float lean = -3*cock+2*unwind+1.3f*stretch+3*recoil-3*trail;
            // 방패는 앞에 두고 두 번째 찌르기에만 바깥 팔꿈치를 더 연다.
            if (shield)
            {
                // 첫 회수에서 이미 2타를 비껴 겨눈다. 방패는 고정하지 않고 팔꿈치로 작살의 반동만 받는다.
                float feed = Wave(-18,-9,-2);
                yaw += secondStroke ? 3*cock-4*stretch - 9f*feed : -4*cock-3.2f*feed;
                yaw += 4.8f*quick - 4.4f*loadLast + 2.3f*settleLast;
                lean += 3.1f*quick - 4.6f*loadLast + 2.5f*settleLast;
                yaw -= 4.3f*cradle;
                // 작살 끝을 먼저 보낸 뒤 손목, 어깨, 방패 순서로 눌린다. 접촉점과 공통 피격 신호는 그대로 둔다.
                float braceLoad=Wave(-20,-11,-3);
                if(!secondStroke)
                {
                    lean -= 6.2f*Wave(-20,-11,-2);
                    yaw += 3.5f*Wave(-22,-13,-3);
                }
                float hitBack=Wave(.1f,4.8f,11);
                yaw += (secondStroke ? 5.6f : 4.3f)*braceLoad + 5.4f*hitBack;
                lean += 5f*Wave(-5.2f,-2.6f,-.1f)-7.2f*hitBack + 3.5f*Wave(6,11,19);
                lean += 3.6f*cradle + (secondStroke?6.7f:3.4f)*Wave(-17,-8,-1);
                // 회수 때 먼저 작살을 당기고, 등은 낮게 남아 방패 뒤에서 다음 각을 만든다.
                lean += (secondStroke ? 3f : 7f)*Wave(-23,-14,-6) + 8f*Wave(5,13,21);
                if(secondStroke)
                {
                    yaw -= 9.2f*Wave(-25,-15,-5);
                    lean += 14f*Wave(-26,-15,-6);
                    // 낮은 찌르기를 마칠 때에는 작살을 앞에 남기고 어깨가 늦게 밀린다.
                    yaw += 6.3f*Wave(-13,-6.3f,0) + 5.4f*Wave(1.5f,6.9f,15);
                    lean += 5.6f*Wave(-4.7f,1.5f,6.2f)-3.4f*Wave(3,8,15);
                }
                else
                {
                    // 손잡이가 되튀어도 어깨가 갑자기 서지 않도록 반동을 가슴에서 나눠 받는다.
                    lean += 6.7f*Wave(0,3.4f,8)+10f*cradle+17f*Wave(6,15,27);
                    yaw += 4.6f*Wave(-3,2,8)-4.2f*Wave(3,8,14)-10.8f*Wave(6,17,27);
                }
                lean += (secondStroke ? 6f : 4f)*cock - 9*Wave(-5,3,11)+5*trail;
            }
            else
            {
                // 양손 창. 손이 먼저 뻗고 가슴이 따라간다. 적중 순간의 각도는 그대로 둔다.
                float trailBack=Wave(2,10,21);
                lean += 5.9f*Wave(-22,-12,-4) + 8.8f*trailBack;
                yaw -= 7.7f*Wave(-22,-11,-1)-2.5f*trailBack;
            }
            chest.rotation=Quaternion.AngleAxis(yaw,up)*Quaternion.AngleAxis(lean,side)*chest.rotation;
            head.rotation=Quaternion.Slerp(head.rotation,looking,.78f);
            // 창끝을 늦추지 않고, 내밀 때 아래로 따라가던 시선을 목표 높이에 남긴다.
            float followTip=Wave(-9,1,13);
            float sight = shield ? 6*cock-15*followTip-10*recoil+6*trail+1.5f*cradle : -14f*followTip;
            head.rotation=Quaternion.AngleAxis(sight,side)*head.rotation;
            float hang=shield ? Wave(-16,-6,.1f) : Wave(-18,-8,0);
            var shift = forward*(-(shield?.065f:.081f)*cock-(shield?.118f:.118f)*hang+.044f*stretch-.066f*recoil+.025f*trail)
                + side*((shield?-.071f:-.024f)*cock-.013f*hang-.011f*recoil)-up*((shield?.051f:.018f)*hang+.014f*recoil-.024f*trail);
            // 등 뒤로 팔을 더 빼지 않고, 팔꿈치 쪽에 공간을 남겨서 작살이 입과 겹쳐 보이지 않게 한다.
            if (shield)
                {
                float draw = Wave(-23,-10,0)+.40f*Wave(-14,-4,1);
                shift += (side*.112f - up*.149f + forward*.116f)*draw;
                if (secondStroke)
                {
                    shift += (forward*.098f + up*.108f - side*.024f)*quick;
                    shift += (-forward*.033f - up*.050f + side*.036f)*loadLast;
                    shift += (side*.101f - up*.074f + forward*.109f)*cock;
                    shift += (side*.033f-up*.105f+forward*.178f)*Wave(-26,-16,-8);
                    shift += (side*.062f-up*.024f-forward*.027f)*Wave(-13,-6.1f,-.8f);
                    shift += (up*.044f+side*.055f-forward*.044f)*Wave(1.75f,5.4f,12);
                }
                shift += (side*.055f - up*.104f)*trail;
                shift += (side*.082f - up*.118f + forward*.091f)*cradle;
                if(secondStroke) shift += (side*.023f-up*.027f+forward*.080f)*Wave(-17,-8,0);
                float drawBack=Wave(-20,-11,-3);
                float knock=secondStroke ? Wave(.16f,4.5f,11) : Wave(.51f,6.34f,13.8f);
                shift -= forward*((secondStroke?.151f:.094f)*drawBack + (secondStroke?.212f:.245f)*knock);
                shift += side*.038f*drawBack + up*(.013f*drawBack+.09f*knock) + forward*.055f*Wave(7,11,16);
                // 1타는 팔꿈치째 들어서 찍고, 2타에서는 다시 높이 들지 않는다.
                if (!secondStroke)
                {
                    float lift=Wave(-27,-12,-1)+.065f*Wave(-21,-9,-1);
                    shift += (up*.541f+side*.214f+forward*.12f)*lift;
                    shift += (up*.034f-forward*.095f+side*.047f)*Wave(-10,-4.1f,0);
                    shift += (forward*.072f-up*.042f)*Wave(0,1.7f,5);
                    shift += (up*.042f-forward*.017f)*Wave(2,6.5f,16);
                    shift += (forward*.105f-up*.066f)*Wave(4.7f,8.6f,14);
                    shift -= forward*.037f*Wave(8,16,26);
                }
            }
            var aim = start + shift*root.lossyScale.y;
            if (!shield)
            {
                var soft = Wave(-20,-9,0);
                // 양손으로 곧게 밀되 창을 되받을 때는 팔꿈치가 먼저 풀린다.
                float catchSpear=Wave(.1f,4.8f,11);
                aim += ((-up*.087f + side*.073f + forward*.063f)*soft
                        - up*.068f*followTip + (side*.049f-up*.031f)*Wave(6,12,20)
                        + (up*.017f-forward*.029f)*catchSpear)*root.lossyScale.y;
            }
            var elbow=right.parent;
            var pole=elbow.position-(right.position+elbow.parent.position)*.5f;
            var original=right.localRotation;
            var arm = aim-elbow.parent.position;
            var safe=Length(right)*(.962f - (shield?.030f*Wave(-22,-6,-1):0));
            // 마지막 두세 프레임에 팔꿈치가 접혔다 다시 펴지지 않게 팔을 바깥쪽 호로 유도한다.
            if (shield)
            {
                float lead = Wave(-12,-6,-1);
                float load = Wave(-22,-10,-2);
                float collect=Wave(3,11,21);
                arm += (forward*(.065f*lead-.047f*load-.090f*collect)
                    +side*(.017f*lead+.016f*load)+up*(.040f*load-.022f*collect))*root.lossyScale.y;
                // 첫 찌르기를 거둔 뒤 손이 팔꿈치 뒤로 넘어가며 아래팔이 한 번에 꺾이던 구간.
                // 무기 길이와 손잡이를 유지하고, 어깨 기준에서 팔이 접히는 방향만 유도한다.
                if (!secondStroke)
                {
                    float trailHand=Wave(5,14,25);
                    float armLength=Length(right);
                    var outwards=Vector3.Dot(arm,side);
                    var inFront=Vector3.Dot(arm,forward);
                    arm+=trailHand*(forward*Mathf.Max(0f,.278f*armLength-inFront)
                        -side*Mathf.Max(0f,outwards-.604f*armLength));
                }
                float open = Wave(-10,-3.5f,-.3f);
                float reach = Length(right)*.918f;
                safe -= Length(right)*(.127f*load+.125f*collect+.092f*cradle);
                if (arm.magnitude<reach)
                    arm = Vector3.Lerp(arm,arm.normalized*reach,open);
                aim = elbow.parent.position + arm;
            }
            if (arm.magnitude>safe) aim=elbow.parent.position+arm.normalized*safe;
            // 작살이 회수될 때 클립의 팔꿈치로 바로 돌아가지 않고 지지 각도를 부드럽게 푼다.
            if (shield && !secondStroke) gate=Mathf.Max(gate,.77f*Wave(3,12,24));
            gate = Mathf.Max(gate, cradle);
            if (shield && secondStroke) gate=Mathf.Max(gate,.91f*Wave(-24,-16,-8));
            var bracePole=shield ? side*.76f-up*.145f-forward*1.45f : side+up*.85f-forward;
            if (shield && !secondStroke) bracePole+=side*(.44f*Wave(-26,-14,-2));
            Reach(right,aim,Vector3.Slerp(pole.normalized,bracePole,(shield?.92f:.54f)*gate),gate);
            // 적중 뒤 팔이 펴진 한계를 벗어나는 순간에는 팔꿈치부터 당긴다.
            // 손목과 창끝의 방향은 원래 클립을 따르고 두 번의 적중 자세는 그대로 둔다.
            if (shield)
            {
                float dt = age - thrustAge;
                if (age > 0 && age < 17 && dt >= 0 && dt <= 5)
                {
                    float drag = .72f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(16, 8, age));
                    float t = 1 - Mathf.Pow(drag, dt);
                    elbow.parent.localRotation = Quaternion.Slerp(bracedShoulder, elbow.parent.localRotation, t);
                    elbow.localRotation = Quaternion.Slerp(bracedElbow, elbow.localRotation, t);
                }
                thrustAge = age;
                bracedShoulder = elbow.parent.localRotation;
                bracedElbow = elbow.localRotation;
            }
            float pointDown = shield && !secondStroke ? 16.0f*Wave(-27,-11,-1.4f) : 0;
            float snap = shield ? 6.7f*Wave(.82f,5.9f,12.6f) : 1.35f*Wave(0,5.5f,12);
            right.rotation = Quaternion.AngleAxis(4.1f*hang-3.4f*recoil+pointDown-snap+3.1f*quick-2.1f*loadLast,side)*rotation;
            var wristNow=right.rotation;
            var toward=right.position-elbow.position;
            var turn=wristNow*Quaternion.Inverse(original);
            var fix=Quaternion.FromToRotation(turn*right.localPosition,toward);
            elbow.rotation=Quaternion.Slerp(elbow.rotation,fix*turn,.94f*gate);
            right.rotation=wristNow;
            if (!shield)
            {
                float angle=14*Wave(-23,-12,-1)+8*Wave(-13,-6,1)+5*recoil;
                right.rotation=Quaternion.AngleAxis(angle,point.position-point.parent.position)*right.rotation;
                return;
            }
            float roll = 11*cock+7*hang+7*recoil+10*trail+18*linger;
            right.rotation = Quaternion.AngleAxis(roll,point.position-point.parent.position)*right.rotation;
            float catchUp=Wave(2,10,20);
            var sink = side*(.028f*unwind-.043f*catchUp-.028f*cock)
                +forward*(.03f*cock+.042f*hang-.021f*stretch-.041f*catchUp+.037f*trail)
                +up*(.064f*cock+.003f*unwind-.01f*catchUp+.009f*trail);
            // 작살을 거두는 사이 방패가 먼저 가슴을 받친다.
            sink += forward*(.082f*cock-.092f*followTip+.046f*trail)
                  + up*(.125f*followTip+.071f*recoil-.058f*trail);
            var guardAim=guarded+sink*root.lossyScale.y;
            // 골반 기준으로 방패를 잡는다. 몸통 전체가 뒤로 돌아도 방패가 같이 끌려가지 않는다.
            float stay=Wave(-23,-14,-3)+Wave(-6,2,12)+Wave(4,12,22);
            float protect=Mathf.Clamp01(Mathf.Max(.94f*gate,stay));
            float cushion=Wave(2.3f,7.6f,16);
            var center=spine.parent.position;
            var address=center+root.lossyScale.y*(forward*(.433f+.045f*cock-.093f*cushion)
                -side*(.413f+.040f*stretch+.025f*cushion)+up*(.208f+.048f*cock+.043f*catchUp+.032f*cradle));
            address += root.lossyScale.y*(up*(.045f*loadLast-.039f*quick-.028f*settleLast)
                +forward*(.052f*loadLast-.025f*quick-.038f*settleLast));
            var guardPole=-side-up*1.36f-forward*.28f;
            var goal=Vector3.Lerp(guardAim,address,.84f*protect);
            Reach(left,goal,guardPole,gate);
            var face=Quaternion.AngleAxis(6*cock-4*unwind-6*catchUp+4*trail,up)*guardRotation;
            if(shoulderSet)
            {
                var held=root.rotation*shieldRest;
                face=Quaternion.Slerp(face,Quaternion.AngleAxis(4*cock-12*cushion,up)*held,.43f*protect);
                var forearm=left.parent;
                var axis=left.position-forearm.position;
                var grip=face*Quaternion.Inverse(shieldWrist);
                var align=Quaternion.FromToRotation(grip*(Quaternion.Inverse(forearm.rotation)*axis),axis);
                forearm.rotation=Quaternion.Slerp(forearm.rotation,align*grip,.73f*protect);
            }
            left.rotation=face;
        }

        internal void Thrust(Transform root, Transform point, bool shield, float hit, float kick, float delay, float weight)
        {
            if (weight <= 0) return;
            var forward = root.forward;
            var side = root.right;
            var up = root.up;
            var shaft = point.position - point.parent.position;
            var direction = forward + side * (shield ? -.025f : -.23f) + up * (.072f + .04f * kick);
            float guide = (shield ? .87f : .73f) * weight * (1f - hit);
            var turn = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(shaft, direction), guide);
            right.rotation = turn * right.rotation;
            if (!shield)
            {
                var follow = right.position + turn * (left.position - right.position);
                var align = turn * left.rotation;
                Reach(left, follow, -side - up * .8f - forward * .44f, guide);
                left.rotation = align;
                return;
            }

            // 팔을 뻗기 전 방패가 먼저 앞을 막고, 타격 직후 어깨를 따라 늦게 밀린다.
            float length = Length(left);
            var shoulder = left.parent.parent.position;
            float absorb = .24f * hit + .76f * delay;
            var guard = shoulder + side * (.17f - .21f * absorb)
                       * length + forward * (.83f - .13f * hit - .18f * kick) * length
                       - up * (.30f - .085f * hit + .055f * kick) * length;
            var brace = root.position + length * (side * (-.59f - .28f * absorb)
                       + up * (1.58f - .07f * kick + .06f * absorb)
                       + forward * (.70f - .28f * absorb - .085f * kick));
            guard = Vector3.Lerp(guard, brace, .89f);
            // 반대 팔은 작살의 직선 운동보다 늦게 몸을 감싸고, 다시 펼 때 창과 간격을 벌린다.
            guard += length * (-side * (.085f + .085f * kick)
                    + up * (.20f * delay - .095f * kick) + forward * (.11f * (1f - absorb)));
            // 어깨가 앞을 지나가도 손잡이가 등에 남거나 팔이 다 펴지지 않게, 굽힐 여유를 둔다.
            var delta = (guard - shoulder) / length;
            float z = Vector3.Dot(delta, forward);
            float y = Vector3.Dot(delta, up);
            float x = Vector3.Dot(delta, side);
            float stop = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.13f, .99f, z));
            guard = shoulder + length * (forward * (.40f + .302f * stop - .032f * kick)
                                     - side * (.16f + .14f * absorb + .085f * Mathf.Clamp01(-x))
                                     - up * (.256f - .091f * Mathf.Clamp(y, -1, 1) - .053f * delay));
            var rest = shoulderSet ? root.rotation * shieldRest : left.rotation;
            var rotation = Quaternion.Slerp(left.rotation,
                Quaternion.AngleAxis(-22f * absorb + 13f * kick, up) * Quaternion.AngleAxis(10f * kick, side) * rest, weight * .88f);
            Reach(left, guard, -side - up * 1.4f - forward * .32f, weight);
            if (shoulderSet)
            {
                // 팔목 방향을 먼저 정하고 팔꿈치~손목 축을 보존한 채 아래팔 비틀림만 푼다.
                var elbow = left.parent;
                var axis = left.position - elbow.position;
                var grip = rotation * Quaternion.Inverse(shieldWrist);
                var align = Quaternion.FromToRotation(grip * (Quaternion.Inverse(elbow.rotation) * axis), axis);
                elbow.rotation = Quaternion.Slerp(elbow.rotation, align * grip, weight);
            }
            left.rotation = rotation;
        }

        // 손가락 마디 방향과 손잡이 축을 같이 잡는다. 손목을 한 바퀴 비틀어 원본 포즈에 맞추지 않는다.
        void Grip(Transform root, Transform point, Vector3 axis, float roll, float weight)
        {
            if (!little || !handle || weight <= 0) return;
            Vector3 across = rightFinger.position - little.position;
            Vector3 palm = handle.position - right.position;
            if (Vector3.Cross(across, palm).sqrMagnitude < 1e-7f) return;
            var basis = Quaternion.LookRotation(across, palm);
            var target = Quaternion.LookRotation(axis, root.up + root.right * .27f)
                       * Quaternion.AngleAxis(roll, Vector3.right);
            right.rotation = Quaternion.Slerp(Quaternion.identity, target * Quaternion.Inverse(basis), weight) * right.rotation;
            Vector3 wrist = handle.position - right.position;
            Vector3 forearm = right.position - right.parent.position;
            float angle = Vector3.Angle(wrist, forearm);
            if (angle > 37f)
            {
                var bend = Quaternion.FromToRotation(wrist, forearm);
                right.rotation = Quaternion.RotateTowards(Quaternion.identity, bend, (angle - 37f) * weight) * right.rotation;
            }
            Aim(point, axis, weight);
        }

        internal void Throw(Transform root, Transform point, float at, float release, float strength)
        {
            float cock = Ease(release - 43, release - 24, at);
            float snap = Ease(release - 11, release + 1, at);
            float follow = Ease(release + 1, release + 12, at);
            float lower = Ease(release + 14, release + 47, at);
            float lift = 1f - Ease(release + 1, release + 13, at);
            float loose = Ease(release + 9, release + 22, at) * (1f - Ease(release + 22, release + 51, at));
            var side = root.right;
            var forward = root.forward;
            var up = root.up;
            if (cock * lift > 0)
            {
                var target = right.parent.parent.position + Length(right) *
                    (side * (.73f - .40f * snap) + up * (.21f - .308f * snap)
                       + forward * (-.18f + .96f * snap));
                Reach(right, target, side * .48f - forward * .38f - up, strength * cock * lift);
            }
            // 놓은 뒤에는 팔이 어깨를 조금 지나가며 내려간다. 놓기 전 창끝과 손잡이는 움직이지 않는다.
            float followThrough = strength * Ease(release + 1, release + 10, at)
                                * (1 - Ease(release + 10, release + 28, at));
            if (followThrough > 0)
            {
                var sweep = forward * .79f - side * .14f - up * .46f;
                Brace(right, sweep, side * .34f - up, .56f * followThrough, .60f);
            }
            float recover = strength * Ease(release + 11, release + 40, at);
            if (recover > 0)
            {
                // 팔꿈치를 먼저 접고 손이 허리 옆으로 돌아올 때 다음 창을 받는다.
                var home = right.parent.parent.position + Length(right)
                         * (side * (.56f + .07f * loose) - up * (.70f + .055f * loose) + forward * (.49f - .18f * loose));
                Reach(right, home, side * .62f - up - forward * .93f, recover);
            }
            float active = strength * Ease(release - 46, release - 37, at);
            var axis = forward + side * (.20f - .18f * snap + .19f * lower)
                        + up * (.19f - .18f * snap - .065f * lower);
            Grip(root, point, axis, 17f - 17f * cock + 36f * snap + 30f * follow - 42f * lower, active);
            // 손가락은 멀리 던진 뒤 순서대로 놓아 다음 자루를 잡기 전에 원래 모양으로 접는다.
            float free = strength * (1f - Ease(release + 15, release + 33, at));
            if (free > 0 && at > release)
            {
                RelaxDigit(rightFinger, forward, free * Ease(release, release + 5, at));
                RelaxDigit(middle, forward, free * Ease(release + 1, release + 7, at));
                RelaxDigit(little, forward, free * Ease(release + 2, release + 9, at));
            }
        }

        void RelaxDigit(Transform joint, Vector3 axis, float weight)
        {
            if (!joint || weight <= 0) return;
            var outwards = (joint.position - joint.parent.position).normalized;
            var draw = Vector3.Slerp(outwards, axis, .25f);
            for (int n = 0; n < 2 && joint.childCount == 1; ++n)
            {
                var next = joint.GetChild(0);
                var segment = next.position - joint.position;
                if (segment.sqrMagnitude < 1e-8f) break;
                var open = Quaternion.FromToRotation(segment, draw);
                joint.rotation = Quaternion.RotateTowards(Quaternion.identity, open, (n == 0 ? 23 : 32) * weight) * joint.rotation;
                joint = next;
            }
        }

        // 시전자는 두 손으로 물을 아래에서 받아 가슴 앞에 모으고 동시에 밀어 보낸다.
        // 공이 손을 떠난 뒤에는 팔만 호를 따라 풀리며 투사체는 따로 날아간다.
        Quaternion channelLeft, channelRight;
        float lastPour = -100f;

        internal Vector3 Pour(Transform root, Transform ball, float phase, float weight, float radius, float age, float release)
        {
            var up = root.up;
            float wave = Mathf.Sin(phase), sweep = Mathf.Cos(phase), curl = Mathf.Sin(phase - .7f);
            float drive = Ease(release - 13, release + 2, age);
            float draw = FishmanMotion.Beat(age, 0, release - 11, release);
            float recoil = FishmanMotion.Beat(age, release + 2, release + 14, release + 41);
            float releaseArms = Ease(release + 3, release + 34, age);
            float live = 1 - Ease(0, 13, age);
            chest.rotation = Quaternion.AngleAxis((-5.5f + 2.4f * wave * live - 3f * draw + 3f * drive) * weight, root.right)
                           * Quaternion.AngleAxis((-.5f + 4f * sweep * live - 5f * draw + 3f * drive) * weight, up) * chest.rotation;
            head.rotation = Quaternion.AngleAxis((-3.2f - 2.1f * curl * live + 2f * draw) * weight, root.right) * head.rotation;
            float unit = .5f * (Length(left) + Length(right));
            var a = left.parent.parent.position;
            var b = right.parent.parent.position;
            var front = Vector3.Cross(b - a, up).normalized;
            var forward = Vector3.Slerp(front, root.forward, .51f + .44f * drive);
            var side = Vector3.Cross(up, forward);
            var center = (a + b) * .5f + unit * (forward * (1.053f + .042f * wave * live - .138f * draw + .146f * drive - .235f * recoil)
                + up * (-.324f + .066f * curl * live + .062f * draw + .091f * drive - .26f * releaseArms)
                + side * (.104f * sweep * live + .12f * draw - .041f * drive));
            void GuideWave(Transform hand, Transform finger, float sign)
            {
                float drift = Mathf.Sin(phase * 1.18f + sign * 1.27f) * live;
                float reach = Ease(release + (sign > 0 ? 5 : 1), release + (sign > 0 ? 25 : 19), age);
                var goal = center + unit * (side * (sign * (.403f * radius + .032f * wave * live + .057f * draw + .28f * reach))
                    + up * (-.136f + sign * .116f * sweep * live + .077f * drift + .13f * drive - (.11f - .094f * sign) * reach)
                    - forward * (.308f + .051f * sweep * live * sign - .062f * drive + (.168f - .081f * sign) * reach));
                // 큰 물방울을 밀어낼 때 팔꿈치가 다 펴지면 손을 거두는 첫 프레임에 팔이 접힌다.
                var shoulder = hand.parent.parent.position;
                float armLength = Length(hand);
                var toward = goal - shoulder;
                float slack = toward.magnitude - .84f*armLength;
                if (slack > 0 && armLength > .005f)
                {
                    float room = .133f*armLength;
                    float reachLimit = .84f*armLength + slack*room/(room+slack);
                    goal = Vector3.Lerp(goal,shoulder+toward.normalized*reachLimit,drive);
                }
                Reach(hand, goal, side * sign * .68f - up - forward * .32f, weight);
                // 손바닥 위치는 그대로 두고 물을 밀어내는 몇 프레임만 전완의 비틀림을 나눈다.
                var joint = hand.parent;
                float step = age-lastPour;
                if (step > 0 && step < 7 && age > 0)
                {
                    float guide=Ease(release-19,release-9,age)*Ease(release+34,release+20,age);
                    var previous=chest.rotation*(sign>0?channelRight:channelLeft);
                    var axis=hand.position-joint.position;
                    var carry=Quaternion.FromToRotation(previous*hand.localPosition,axis)*previous;
                    joint.rotation=Quaternion.Slerp(joint.rotation,carry,guide*weight*Mathf.Exp(-step/5f));
                }
                var local=Quaternion.Inverse(chest.rotation)*joint.rotation;
                if(sign>0) channelRight=local;
                else channelLeft=local;
                hand.localRotation = Quaternion.Slerp(hand.localRotation,
                    sign > 0 ? openRight : openLeft, weight * .86f);
                var arm = (hand.position - hand.parent.position).normalized;
                var point = Vector3.Slerp(arm, (center - hand.position).normalized, .47f * (1 - drive));
                var angle = Quaternion.FromToRotation(finger.position - hand.position, point);
                hand.rotation = Quaternion.Slerp(Quaternion.identity, angle, weight * .81f) * hand.rotation;
                // 받치는 동안은 가볍게 오므렸다가 밀어내면서 손가락까지 편다.
                float open = weight * (.42f + .55f * drive - .47f * releaseArms);
                RelaxDigit(finger, point, open);
                RelaxDigit(sign < 0 ? leftMiddle : middle, point, .95f * open);
                RelaxDigit(sign < 0 ? leftLittle : little, point, .84f * open);
            }
            GuideWave(left, leftFinger, -1);
            GuideWave(right, rightFinger, 1);
            lastPour=age;
            return age > 0 && age > release ? Vector3.zero : (center - ball.position) * weight;
        }

        internal Vector3 Cup(Transform root, Transform ball, float phase, float weight, float radius)
        {
            var up = root.up;
            var axis = root.right;
            float wave = Mathf.Sin(phase), sweep = Mathf.Cos(phase);
            float curl = Mathf.Sin(phase - .74f);
            float a = Length(left), b = Length(right);
            float unit = (a + b) * .5f;
            chest.rotation = Quaternion.AngleAxis((-3f + 4f * wave) * weight, axis)
                           * Quaternion.AngleAxis((5f + 7f * sweep) * weight, up) * chest.rotation;
            head.rotation = Quaternion.AngleAxis((4f - 4f * curl) * weight, axis) * head.rotation;
            var leftBase = left.parent.parent.position;
            var rightBase = right.parent.parent.position;
            var forward = Vector3.Cross(rightBase - leftBase, up).normalized;
            var across = Vector3.Cross(up, forward);
            var center = (leftBase + rightBase) * .5f + unit * (forward * (1.015f + .053f * wave)
                       + up * (-.16f + .109f * curl) + across * (.15f * sweep));
            var cradle = across * (.41f + .035f * wave) + up * (.205f * sweep);
            var down = -up * .19f - forward * .28f;
            void Guide(Transform hand, Transform finger, float sign)
            {
                // 손바닥을 교대로 받쳐 물의 중심을 유지한다.
                float ripple = Mathf.Sin(phase * 1.33f + sign * 1.19f);
                var curlIn = up * (.10f * ripple) - forward * (.054f * sign * sweep);
                var goal = center + unit * (down + sign * cradle * radius + curlIn);
                Reach(hand, goal, across * sign - up - forward * .36f, weight);
                var guide = center - hand.position;
                var angle = Quaternion.FromToRotation(finger.position - hand.position, guide);
                hand.rotation = Quaternion.RotateTowards(Quaternion.identity, angle, 42f * weight) * hand.rotation;
            }
            Guide(left, leftFinger, -1);
            Guide(right, rightFinger, 1);
            return (center - ball.position) * weight;
        }

        static void Reach(Transform hand, Vector3 goal, Vector3 pole, float weight)
        {
            var elbow = hand.parent;
            var shoulder = elbow.parent;
            float a = Vector3.Distance(shoulder.position, elbow.position);
            float b = Vector3.Distance(hand.position, elbow.position);
            if (Mathf.Min(a,b) < .005f) return;
            var axis = (goal - shoulder.position).normalized;
            float distance = Mathf.Clamp(Vector3.Distance(shoulder.position, goal), Mathf.Abs(a-b)+.001f, a+b-.003f);
            float h = (a*a + distance*distance - b*b) / (2*distance);
            var bend = Vector3.ProjectOnPlane(pole, axis).normalized;
            var mid = shoulder.position + axis*h + bend*Mathf.Sqrt(Mathf.Max(0, a*a-h*h));
            var top = shoulder.localRotation;
            var bottom = elbow.localRotation;
            shoulder.rotation = Quaternion.FromToRotation(elbow.position - shoulder.position, mid - shoulder.position) * shoulder.rotation;
            elbow.rotation = Quaternion.FromToRotation(hand.position - elbow.position, shoulder.position + axis*distance - elbow.position) * elbow.rotation;
            shoulder.localRotation = Quaternion.Slerp(top, shoulder.localRotation, weight);
            elbow.localRotation = Quaternion.Slerp(bottom, elbow.localRotation, weight);
        }
    }
}
