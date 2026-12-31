using UnityEngine;
using static UnityEngine.Mathf;
using static OZGL4.Monsters.TreantRole;

namespace OZGL4.Monsters
{
    public sealed partial class TreantGrowth
    {
        // 덩굴목은 머리 위로 뻗은 가지가 상단 안내 영역까지 올라간다. 들어 올리는 동안만 손옆으로 비운다.
        internal float ClearHands => Vines && IsMoving && !quiet ?
            Ease(0, .192f, age) * Ease(.827f, .591f, age) : 0;

        // 손을 들어 내리찍는 원본 동작은 그대로 둔다. 손목부터 땅까지 남은 거리만 뿌리 모핑에 쓴다.
        float rootLag, rootSpeed;
        bool rootedInSoil;
        // 손가락 세 개의 마지막 두 마디를 읽는다. 원본 리그의 회전과 길이는 바꾸지 않는다.
        // 나무결이 각 손끝에서 자라고, 길게 뻗은 끝부분만 땅속의 고정점을 따라간다.
        sealed class RootHand
        {
            readonly Transform[] joints = new Transform[3], bases;
            public readonly SkinnedMeshRenderer skin;
            public bool Valid => bases is { Length: 4 } && joints[0] && joints[1] && joints[2];
            public Vector3 Center => (Socket(0) + Socket(1) + Socket(2)) / 3;
            Vector3 buriedAt, trailing, speed;
            bool following;

            public RootHand(SkinnedMeshRenderer mesh, Transform[] rig, string side)
            {
                skin = mesh;
                bases = mesh.bones;
                foreach (var bone in rig)
                {
                    if (!bone) continue;
                    string name = bone.name;
                    if (name == side + "13") joints[0] = bone;
                    else if (name == side + "23") joints[1] = bone;
                    else if (name == side + "33") joints[2] = bone;
                }
            }

            Vector3 Socket(int i) => Vector3.Lerp(joints[i].parent.position, joints[i].position, .73f);

            public float Scale => Max(.01f, Abs(skin.transform.lossyScale.y));

            public void ResetTrail() => following = false;

            // 늘어진 끝은 손이 멈춘 다음에 돌아온다. 잡은 물건 곁에서는 오른쪽 세 가닥만 오므린다.
            public void Trail(int sign, float free, float curl, float breeze)
            {
                if (skin.sharedMesh.blendShapeCount < 5) return;
                var here = Center;
                if (free < .001f || !following || (trailing - here).sqrMagnitude > 2.25f)
                {
                    trailing = here;
                    speed = Vector3.zero;
                }
                following = free >= .001f;
                if (following)
                    MoreMountains.Tools.MMMaths.Spring(ref trailing, here, ref speed, .65f, 3.1f, Min(.066f, Time.deltaTime));
                var lag = Quaternion.Inverse(skin.transform.rotation) * (trailing - here);
                float drift = breeze + sign * 2.8f * lag.x + 2.41f * lag.z - .711f * lag.y;
                VineBend(skin, 2, Clamp(drift, -1, 1) * free, curl * free);
            }

            public void Pose(Vector3 top, Vector3 front, float span, float flex, float reach, bool pressed, bool wasPressed, float spread)
            {
                if (!skin || !Valid) return;
                if (pressed && !wasPressed) buriedAt = top;
                var pose = Quaternion.LookRotation(front, Vector3.up);
                // 가지 끝만 양옆으로 벌린다. 첫 마디는 원래 손가락을 그대로 따라간다.
                top += pose * new Vector3(spread, 0, .464f * Abs(spread));
                var drift = Vector3.ProjectOnPlane(buriedAt - top, Vector3.up);
                if (pressed || wasPressed) drift = Vector3.ClampMagnitude(drift, .418f) * reach;
                else drift = Vector3.zero;
                skin.transform.SetPositionAndRotation(top + drift, pose);
                for (int i = 0; i < 3; i++)
                {
                    var p = Socket(i);
                    var along = (joints[i].position - joints[i].parent.position).normalized;
                    // 손가락이 위를 향해도 자란 끝은 아래로 처진다.
                    var down = Vector3.Lerp(Vector3.down, along, Lerp(.406f, .26f, reach)).normalized;
                    var tilt = Quaternion.FromToRotation(Vector3.down, down);
                    bases[i].SetPositionAndRotation(p, tilt * pose);
                }
                skin.SetBlendShapeWeight(0, 100 * Clamp01(span / 1.846f));
                skin.SetBlendShapeWeight(1, 100 * flex * Min(1, span * 1.62f));
            }
        }

        // 두 방향의 휨과 말림을 분리해 줄기 끝이 방향을 바꿀 때 매끄럽게 잇는다.
        static void BendPair(SkinnedMeshRenderer part, int first, float amount)
        {
            part.SetBlendShapeWeight(first, 100 * Clamp01(amount));
            part.SetBlendShapeWeight(first + 1, 100 * Clamp01(-amount));
        }

        static void VineBend(SkinnedMeshRenderer part, int first, float side, float curl)
        {
            BendPair(part, first, side);
            part.SetBlendShapeWeight(first + 2, 100 * Clamp01(curl));
        }

        RootHand leftHand, rightHand;
        void BindHands()
        {
            if (!Vines || !leftRoots || !rightRoots || leftHand != null) return;
            var skeleton = body.bones;
            leftHand = new RootHand(leftRoots, skeleton, "TreantLDigit");
            rightHand = new RootHand(rightRoots, skeleton, "TreantRDigit");
        }

        bool Joined => leftHand?.Valid == true && rightHand?.Valid == true;
        Vector3 Fingertips => Joined ? (leftHand.Center + rightHand.Center) * .5f : (leftPalm.position + rightPalm.position) * .5f;


        void TendRoots()
        {
            if (!Joined || !leftPalm || !rightPalm) return;
            bool attacking = move is { Strike: true } && !quiet;
            float fromStrike = attacking ? age - windTime * length : 1;
            float release = attacking ? age - uprootAt : 1;
            // 손끝이 땅에 박힌 뒤 반대편 가시가 모두 들어가야 뽑을 수 있다.
            float reach = Ease(-.229f, -.012f, fromStrike) * (1 - Ease(.005f, .203f, release));
            float lift = attacking ? Ease(.019f, .244f, age) * (1 - reach) * Ease(.614f, .178f, fromStrike) : 0;
            float active = model.IsGroggy || unit.IsDead ? 0 : Max(shown, reach);
            bool visible = active > .026f;
            leftRoots.enabled = rightRoots.enabled = visible;
            if (!visible)
            {
                rootLag = rootSpeed = 0;
                leftHand.ResetTrail();
                rightHand.ResetTrail();
                rootedInSoil = false;
                return;
            }

            float avg = Fingertips.y;
            if (quiet || rootLag == 0 || Abs(rootLag - avg) > 1.07f)
            {
                rootLag = avg;
                rootSpeed = 0;
            }
            else MoreMountains.Tools.MMMaths.Spring(ref rootLag, avg, ref rootSpeed, .69f, 4.4f, Min(.066f, Time.deltaTime));
            float curve = quiet ? 0 : Clamp((avg - rootLag) * .83f, -.48f, .49f);
            bool plant = attacking && fromStrike >= -.014f && release < .129f;
            Vector3 front = Vector3.ProjectOnPlane(stage.player ? stage.player.position - transform.position : transform.forward, Vector3.up).normalized;
            // 물건을 건져 올리는 오른손만 흙에 묻는다. 왼손은 지면 가까이 펴서 무게를 받친다.
            float take = quiet || attacking ? 0 : Ease(.014f, .253f, steal) * Ease(.868f, .661f, steal);
            bool taking = take > .816f;
            Place(leftHand, -1);
            Place(rightHand, 1);
            rootedInSoil = plant || taking;

            void Place(RootHand fingers, int sign)
            {
                Vector3 top = fingers.Center;
                float gap = Max(.014f, top.y - stage.GroundAt(top));
                float open = Min(1, active * 1.2f) * (1 - lift * .43f) * (1 - take * .29f);
                // 대기 중에는 손가락 안쪽에서부터 발목 위까지, 땅을 찌르는 순간에만 더 길게 뻗는다.
                float rest = role == Hook ? 1.414f : 1.202f;
                // 짧아진 팔 아래로 손끝이 더 내려오되 대기할 때는 흙에 닿지 않는다.
                float lower = role == Hook ? .936f : .904f;
                float idle = Min(Min(gap * lower, Max(0, gap - .076f)), rest) * open;
                float buried = Min(1.832f, gap + (role == Hook ? .578f : .475f));
                float span = Lerp(idle, buried, reach);
                float sink = sign > 0 ? take : take * .415f;
                span = Lerp(span, Min(1.844f * fingers.Scale, gap + .107f), sink);
                // 뿌리 모핑은 메시의 길이로 제작된다. 월드 높이를 한 번만 적용한다.
                span /= fingers.Scale;
                float wind = quiet ? 0 : Sin(1.94f * Time.time + Slot * 2.16f + sign);
                float bend = .136f * wind;
                float flex = Clamp01(.217f + bend + curve + reach * .33f);
                float width = role == Hook ? .113f + .104f * Ease(.38f, .82f, shown) * (1 - catchWeight) : .081f;
                float spread = sign * width * open * (1 - reach);
                float press = Max(reach, sink);
                fingers.Pose(top, front, span, flex + sink * .12f, press, plant || taking, rootedInSoil, spread);
                float hold = attacking ? Ease(-.215f, -.026f, fromStrike) * Ease(.267f, .13f, release) : take;
                float free = quiet ? 0 : Ease(.031f, .637f, span) * (1 - Ease(.012f, .816f, hold));
                float gather = sign > 0 ? catchWeight * Ease(.596f, .913f, steal) : 0;
                float curl = Max(.26f * (1 - wind) + .32f * lift, gather);
                fingers.Trail(sign, free, curl, (.463f - gather * .314f) * wind);
            }
        }

        // 발 접지가 끝난 뒤 HUD에서 읽는다. 회전하는 모델 원점과 전투 배치 좌표는 건드리지 않는다.
        internal Vector3 StanceCenter => leftFoot && rightFoot
            ? (leftFoot.position + rightFoot.position) * .5f : transform.position;
        internal float HudGrowth => shown;
        internal bool CanMeasureHud => HasPresenter && stage && !stage.PlayingEntrances &&
            model && !model.Reacting && !model.IsGroggy && !model.Dying && !IsMoving &&
            !(Protector && Guarding) && !(Vines && steal < 1);

        // 전투가 끝날 때 남기는 사망 연출에도 살아 있을 때의 재질을 넘긴다.
        internal SkinnedMeshRenderer DressFall(Transform clone)
        {
            var block = new MaterialPropertyBlock();
            SkinnedMeshRenderer shell = null;
            foreach (var copy in clone.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var source = copy.sharedMesh == body.sharedMesh ? body : copy.sharedMesh == bark.sharedMesh ? bark :
                    leaves && copy.sharedMesh == leaves.sharedMesh ? leaves : null;
                if (!source)
                {
                    if (leftRoots && copy.sharedMesh == leftRoots.sharedMesh ||
                        rightRoots && copy.sharedMesh == rightRoots.sharedMesh) copy.enabled = false;
                    continue;
                }
                source.GetPropertyBlock(block);
                copy.SetPropertyBlock(block);
                if (source == bark) shell = copy;
            }
            return shell;
        }

        void RefreshMotion(bool reduced)
        {
            if (quiet == reduced) return;
            quiet = reduced;
            SetBreeze();
        }

        void SetBreeze()
        {
            if (!leaves) return;
            var layer = new MaterialPropertyBlock();
            leaves.GetPropertyBlock(layer);
            layer.SetFloat("_Breeze", quiet ? 0 : .54f);
            leaves.SetPropertyBlock(layer);
        }

        float leafHeight, leafVelocity;

        // 한 가닥씩 밑동을 고정했다. 두 방향으로 휜 모양을 이어 어깨에서 등과 무릎까지 바람이 지나간다.
        void SwayTufts(float inertia)
        {
            int first = Vines ? 6 : 3;
            if (leaves.sharedMesh.blendShapeCount < first + 4) return;

            float a = 0, b = 0;
            if (!quiet)
            {
                bool dry = role is Knuckle or Edge;
                float rate = dry ? 2.59f : Protector ? 1.89f : Vines ? 1.74f : 2.09f;
                float t = Time.time * rate + Slot * 1.81f + (int)role * .48f;
                float wind = t + .24f * Sin(t * .77f) + .067f * Sin(t * 2.16f);
                float strength = (dry ? .61f : .76f) + .121f * Sin(t * .63f) + .055f * Cos(t * 1.71f);
                a = strength * Cos(wind) + .35f * inertia;
                b = strength * Sin(wind) + .16f * inertia;
            }
            BendPair(leaves, first, a);
            BendPair(leaves, first + 2, b);

            if (role != Sap || !bark || bark.sharedMesh.blendShapeCount < 5) return;
            // 손에서 자란 잎은 쥐고 있던 가지가 다 펴질 때까지 짧게 움직인다.
            float crown = Max(0, shown - .5f) * 2 + .175f * (1 - Abs(2 * shown - 1));
            BendPair(bark, 1, (a * .925f + b * .34f) * crown);
            BendPair(bark, 3, (b * .925f - a * .34f) * crown);
        }

        // 큰 잎은 팔이 멈춘 뒤 움직이고 어깨 덩굴은 줄기부터 흔들린다.
        void SwayLeaves()
        {
            if (!leaves || leaves.sharedMesh.blendShapeCount < 3) return;
            float height = leftPalm.position.y * .36f + rightPalm.position.y * .34f + pelvis.position.y * .3f;
            if (!float.IsFinite(leafHeight) || quiet || stage.PlayingEntrances || Abs(height - leafHeight) > 1.45f)
            {
                leafHeight = height;
                leafVelocity = 0;
            }
            float dt = Min(.083f, Time.deltaTime);
            MoreMountains.Tools.MMMaths.Spring(ref leafHeight, height, ref leafVelocity, .53f, 3.05f, dt);
            float breeze = Sin(Time.time * 1.604f + Slot * .649f + (int)role * .34f - 1.33f) * .206f;
            float lag = quiet ? 0 : Clamp((leafHeight - height) * 3.2f + breeze, -.92f, .92f);
            BendPair(leaves, 0, lag);
            SwayTufts(Clamp((leafHeight - height) * 3.2f, -1, 1));
            leaves.SetBlendShapeWeight(2, quiet ? 0 : 28 * (1 - shown) + 14 * Abs(lag));
            if (Vines && leaves.sharedMesh.blendShapeCount >= 6)
            {
                // 어깨에서 자란 줄기와 붙어 있는 잎을 한 묶음으로 휜다. 가지, 버섯, 몸통에는 적용하지 않는다.
                float sway = quiet ? 0 : Clamp(lag + 1.05f * breeze, -.934f, .934f);
                float trail = quiet ? 0 : .225f + .214f * Sin(Time.time * 1.604f + Slot * .649f + (int)role * .34f - 2.75f);
                VineBend(leaves, 3, sway, trail + .32f * Abs(lag));
            }
        }

        MaterialPropertyBlock veinLayer, trunkLayer;
        static readonly int cambiumId = Shader.PropertyToID("_Cambium");
        bool coated;
        float struckAt, crownReturn;
        static readonly int lightId = Shader.PropertyToID("_WoodLight");
        static readonly int grainId = Shader.PropertyToID("_Heartwood");
        static readonly int shootId = Shader.PropertyToID("_Sprout");
        static readonly int breezeId = Shader.PropertyToID("_Breeze");

        void ColourBark()
        {
            if (!bark) return;
            // 몸통의 원래 재질은 공유한다. 부위별 성장 상태는 이 개체에만 보낸다.
            veinLayer ??= new MaterialPropertyBlock();
            struckAt = Time.time - 1;
            crownReturn = 1;
            bark.GetPropertyBlock(veinLayer);
            veinLayer.SetFloat(shootId, 1);
            bark.SetPropertyBlock(veinLayer);
            if (!Vines) return;
            veinLayer.SetFloat(shootId, .71f);
            if (leftRoots) leftRoots.SetPropertyBlock(veinLayer);
            if (rightRoots) rightRoots.SetPropertyBlock(veinLayer);
        }

        // 두 번째로 팔을 올릴 때 다리부터 양손까지 한 번 목질화한다.
        void CoatTrunk(Vector4 state)
        {
            if (!body || !coated && state.x <= 0) return;
            trunkLayer ??= new MaterialPropertyBlock();
            body.GetPropertyBlock(trunkLayer);
            trunkLayer.SetVector(cambiumId, state);
            body.SetPropertyBlock(trunkLayer);
            coated = state.x > 0;
        }

        void LightGrain()
        {
            if (veinLayer == null) return;
            var layer = Vines ? leftRoots : bark;
            if (!layer || !layer.enabled)
            {
                if (role == Sap && coated) CoatTrunk(Vector4.zero);
                return;
            }
            // 손목에서 끝으로 번진 빛이 가라앉으면 움푹 팬 결에만 약하게 남는다.
            bool calm = Hidden;
            float pulse = calm ? .5f : .5f + .5f * Sin(Time.time * 2.18f + Slot * 1.715f);
            float crest = desired > starting && change < 1 ? Sin(change * PI) : 0;
            float flash = calm ? 0 : 1 - Ease(.015f, .186f, Time.time - struckAt);
            float wave = calm ? .66f : Lerp(.514f + .229f * pulse, Clamp01(change) * .91f + .067f, crest);
            float bright = calm ? .455f : .758f + .225f * pulse + .487f * crest + .648f * flash;
            float size = Vines ? Max(shown, layer.GetBlendShapeWeight(0) * .012f) : shown;
            float tint = Ease(.075f, .697f, size) * bright;
            var colour = role switch
            {
                Edge => new Vector4(1.364f, .287f, .019f, 0),
                Husk => new Vector4(.271f, .368f, .154f, 0),
                Hook => new Vector4(.311f, .462f, .139f, 0),
                Knuckle => new Vector4(.876f, .162f, .015f, 0),
                Ward => new Vector4(.173f, .252f, .078f, 0),
                Root => new Vector4(.114f, .283f, .19f, 0),
                _ => new Vector4(.583f, .295f, .07f, 0)
            };
            colour *= tint;
            colour.w = wave;
            veinLayer.SetVector(lightId, colour);
            if (Protector) veinLayer.SetFloat(grainId, (role == Ward ? .807f : .982f) * Ease(.015f, .673f, shown));
            if (role == Sap && soles && soles.treePose is { Length: 41 })
            {
                veinLayer.SetFloat(breezeId, calm ? 0 : .541f * shown);
                float strength = Ease(.413f, .918f, shown);
                float rise = desired > .95f && starting < desired && !calm ?
                    Lerp(-.238f, 1.24f, Ease(.092f, 1, change)) : 1.27f;
                var wood = new Vector4(.945f * strength, rise,
                    calm ? .38f : .637f + .246f * pulse + .577f * crest, .201f);
                CoatTrunk(wood);
                veinLayer.SetVector(cambiumId, wood);
            }
            layer.SetPropertyBlock(veinLayer);
            if (Vines && rightRoots) rightRoots.SetPropertyBlock(veinLayer);
        }

        // 원본 TreePose1은 회전이 클립에 기록되지 않고 FBX의 관절에 남아 있다.
        // 다리는 대기 자세로 고정하고, 시전 동작 위에 같은 뼈의 원본 자세를 이어 붙인다.
        void LiftBranches(float amount, bool struck = false)
        {
            if (!soles || soles.treePose is not { Length: 41 } target) return;
            bones ??= body.bones;
            if (bones.Length != target.Length) return;
            float lift = Ease(.109f, .996f, shown) * amount * crownReturn;
            if (lift <= 0) return;
            for (int i = 0; i <= 34; i++)
            {
                // 원본 리그에서 손가락과 팔, 쇄골은 전부 쓰고, 척추와 목은 얼굴이 보일 만큼 남긴다.
                float weight = i switch
                {
                    12 or 14 or 34 => .8f,
                    28 or 29 => .45f,
                    30 or 31 or 32 or 33 => 0,
                    _ => 1
                };
                if (weight == 0) continue;
                if (struck)
                {
                    if (i is 12 or 14 or 28 or 29 or 34) continue;
                    weight *= .861f;
                }
                bones[i].localRotation = Quaternion.Slerp(bones[i].localRotation, target[i], lift * weight);
            }
        }

        // 꽃등목의 기본 체형과 자란 체형 모두 원작의 여덟 쌍으로 조절한다. 얼굴은 건드리지 않는다.
        void FillTrunk(float amount)
        {
            if (!body || !soles || soles.treePose is not { Length: 41 }) return;
            float growth = Ease(.024f, .984f, amount);
            Set(0, -73, 56);
            Set(1, 78, 79);
            Set(2, -73, 12);
            Set(3, -52, 32);
            Set(4, 11, 78);
            Set(5, -41, 61);
            Set(6, -75, 17);
            Set(7, -76, -72);

            void Set(int n, float seed, float full)
            {
                float w = Lerp(seed, full, growth);
                body.SetBlendShapeWeight(n * 2, Max(-w, 0));
                body.SetBlendShapeWeight(n * 2 + 1, Max(w, 0));
            }
        }

        float CrownBreath => quiet ? 0 : Sin(1.12f * Time.time + Slot * .54f);
        float CanopyOpen => Ease(0, .432f, shown) * crownReturn;
        float CanopyHigh => Ease(.405f, 1, shown) * .971f * crownReturn;
        float OpenTime => mend.length * (.203f + .096f * CanopyOpen + .009f * CrownBreath);
        float HighTime => strike.length * (.308f + .041f * CanopyHigh + .004f * CrownBreath);

        void CrownPose()
        {
            var r = rightFoot.position;
            var l = leftFoot.position;
            var rTurn = rightFoot.rotation;
            var lTurn = leftFoot.rotation;
            crownReturn = MoveTowards(crownReturn, 1, Time.deltaTime * 3.6f);
            float open = CanopyOpen;
            model.SamplePresentation(mend, OpenTime, open, strike, HighTime, CanopyHigh, Vector3.zero);
            LiftBranches(1);
            float plant = Ease(0, .51f, open);
            model.Facing.position += (r - rightFoot.position + l - leftFoot.position) * (.5f * plant);
            MonsterFooting.Bend(leftFoot, Vector3.Lerp(leftFoot.position, l, plant),
                Quaternion.Slerp(leftFoot.rotation, lTurn, plant));
            MonsterFooting.Bend(rightFoot, Vector3.Lerp(rightFoot.position, r, plant),
                Quaternion.Slerp(rightFoot.rotation, rTurn, plant));
            if (TrySole(out float floor))
                model.Facing.position += Vector3.up * (stage.GroundAt(transform.position) - floor);
            SeatSoles();
        }
    }
}
