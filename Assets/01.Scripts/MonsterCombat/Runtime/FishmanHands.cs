using UnityEngine;

namespace OZGL4.Monsters
{
    // Fishman Generic 리그에만 적용하는 양손 시전 오버레이.
    internal sealed class FishmanHands
    {
        readonly Transform spine, chest, head, left, right, leftFinger, rightFinger;
        readonly float scale;
        readonly Clearance shaft, board;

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
            head = Find("Head");
            left = Find("LeftHand");
            right = Find("RightHand");
            leftFinger = Find("f_Left_B1");
            rightFinger = Find("f_Right_B1");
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

        internal void Guard(EncounterSet.Move style, Transform root, Transform point, float phase, float weight, float height)
        {
            if (weight <= 0) return;
            var side = root.right;
            var forward = root.forward;
            var up = root.up;
            float inhale = Mathf.Sin(phase);
            float drift = Mathf.Sin(phase - .85f);
            var outside = side - up * .9f - forward * .45f;
            var inside = -side - up * .9f - forward * .45f;
            float turn = 0, nod = 0;
            switch (style)
            {
                case EncounterSet.Move.Spike:
                    // 부풀어 오른 배 옆으로 팔을 열고 도발할 때도 자세가 이어지게 한다.
                    float fan = .5f + .065f * inhale;
                    var guard = forward * .54f - up * (.36f - .095f * drift);
                    Brace(left, guard - side * fan, -side - up * .21f - forward * .58f, weight);
                    Brace(right, guard + side * fan + up * (.10f - .15f * drift), side - up * .21f - forward * .58f, weight);
                    nod = -4 + 2 * drift;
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
                    // 치유 멀록은 작은 방패를 가슴에 붙이고 빈손을 올려 아군 쪽을 살핀다.
                    Brace(left, forward * .66f + side * .15f - up * .255f, inside, weight, .8f);
                    Brace(right, forward * .58f + side * .11f + up * (-.14f + .09f * drift), outside, weight, .65f);
                    turn = 8 + 5 * inhale;
                    nod = -6 + 4 * drift;
                    break;
                case EncounterSet.Move.Stone:
                    // 돌을 놓지 않고 어깨 앞에서 한 번 가볍게 들어 무게를 잰다.
                    float rock = .5f + .5f * drift;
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
                    // 창은 몸 옆에서 찌를 준비, 작살은 방패 뒤에서 낮게 밀 준비.
                    Brace(right, side * (paired ? .48f : .34f) - up * (.54f - .075f * drift - height)
                        + forward * (paired ? -.27f : .13f), outside, weight, .6f);
                    Brace(left, forward * (paired ? .82f : .7f) - up * (paired ? .19f : .31f)
                        + side * (paired ? -.15f : .38f), inside, weight, .78f);
                    Aim(point, forward + side * (paired ? .15f : -.24f)
                        + up * ((paired ? .05f : .24f) + .08f * drift + height), weight);
                    turn = paired ? 8 : 15;
                    break;
            }
            chest.rotation = Quaternion.AngleAxis(turn * weight, up) * chest.rotation;
            head.rotation = Quaternion.AngleAxis(nod * weight, side)
                          * Quaternion.AngleAxis(-turn * weight * .78f, up) * head.rotation;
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
                Aim(point, Vector3.Slerp(originalAxis.normalized, target.normalized, weight), 1);
        }

        // 돌팔매는 차례를 기다릴 때 선행 공격을 눈으로 따라간다.
        internal void Watch(float yaw)
        {
            if (yaw != 0) head.rotation = Quaternion.AngleAxis(yaw, Vector3.up) * head.rotation;
        }

        // 팔꿈치로 당기고 손목으로 던진다. 창을 수평에 가깝게 유지해 등 뒤로 자루가 솟지 않게 한다.
        internal void Throw(Transform root, Transform point, float at, float release, float strength)
        {
            float cock = Ease(release - 43, release - 25, at);
            float snap = Ease(release - 10, release, at);
            float w = strength * cock * (1 - Ease(release, release + 11, at));
            if (w <= 0) return;
            // 이탈한 창의 높이를 팔 계산에 되먹이지 않는다.
            var pos = root.InverseTransformPoint(right.position);
            float lower = Mathf.Max(0, pos.y - (1.13f + .15f * snap));
            var target = right.position + root.TransformVector(new Vector3(.055f, -lower, .045f - .08f * (1 - snap)));
            var rotation = right.rotation;
            Reach(right, target, root.right * .8f - root.forward - root.up * .47f, w);
            right.rotation = rotation;
            if (at <= release)
                Aim(point, root.forward + root.right * (.27f - .25f * snap) + root.up * (.33f - .32f * snap), w);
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
                var goal = center + unit * (down + sign * cradle * radius);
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
