using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;
using static OZGL4.Monsters.TreantRole;

namespace OZGL4.Monsters
{
    public sealed partial class TreantGrowth
    {
        bool Raising => Protector && move?.Action.key == MonsterActionKey.Defend;
        bool Footfall => role == Husk && move != null && !Raising && move.Action.key != MonsterActionKey.HeavyAttack;
        bool CloseStrike => role is Knuckle or Edge or Ward || role == Husk && !Footfall;
        bool Drives => CloseStrike && !Raising && !quiet && victim;
        Transform LeadingPalm => rightPalm;

        Vector3 Touch(bool big)
        {
            if (role == Ward || (role == Husk && big)) return (leftPalm.position + rightPalm.position) * .5f;
            return LeadingPalm.position;
        }

        internal Vector3? CounterPoint
        {
            get
            {
                if (!IsMoving || !victim) return null;
                if (!Drives) return pelvis ? pelvis.position + up * .42f : Crown;
                bool rush = move.Action.key == MonsterActionKey.HeavyAttack;
                var point = Touch(rush);
                if (role != Ward && !(role == Husk && rush) && LeadingPalm.parent)
                    point = Vector3.Lerp(point, LeadingPalm.parent.position, .24f);
                return point + up * .052f + direction * .081f;
            }
        }

        AnimationClip action;
        Vector3 advance, support, strideStart, idleSupport;
        bool measuredReturn, landed;
        Vector3 stepAnchor;
        bool Mending => role == Sap && move?.Action.key == MonsterActionKey.Heal;
        float windup, swing, firstFrame, lastFrame, reachFrame;
        MonsterFooting.ActionIK feet;

        // 각 동작의 시작, 실제 접촉(또는 발사), 끝, 재생 시간. 긴 클립은 연속된 한 동작만 쓴다.
        // 손·팔·척추의 궤적은 원본 클립에 맡기고 출발 위치와 이동 거리만 맞춘다.
        void PlanAction(bool big, bool heal)
        {
            // 동료를 보호할 때만 땅을 찍는다. 자신에게 껍질을 입힐 때는 원본 방어 동작으로 팔을 모은다.
            bool bracing = Raising && offhand;
            // 둘째 턴에는 자란 한쪽 손날만 쓴다. 연속 휘두르기에서 첫 타와 거두기까지만 재생한다.
            bool slash = role == Edge && big && move.Growth < .8f && offhand;
            action = bracing || slash ? offhand : Raising ? prepare : heal ? mend : big ? heavy : strike;
            (firstFrame, reachFrame, lastFrame, swing) = role switch
            {
                Root or Hook => (0f, .485f, .99f, RootStroke),
                Ward or Husk when bracing => (0.059f, 0.539f, 0.988f, 1.218f),
                Ward or Husk when Raising => (.017f, .524f, .99f, 1.419f),
                Ward => (.01f, .34f, .946f, 1.125f),
                Sap when heal => (.288f, .493f, .752f, 1.48f),
                Sap => (.322f, .527f, .662f, 1.392f),
                Edge when slash => (0.103f, 0.273f, 0.444f, 1.072f),
                Edge when big => (.602f, .669f, .777f, 1.046f),
                Edge => (.104f, .336f, .623f, 1.313f),
                Knuckle when big => (.157f, .372f, .644f, 1.167f),
                Knuckle => (.187f, .451f, .728f, 1.08f),
                Husk when big => (.015f, .246f, .944f, .672f),
                _ => (.486f, .699f, .867f, 1.226f)
            };
            float launch = InverseLerp(firstFrame, lastFrame, reachFrame);
            float flight = CloseStrike ? 0 : heal ? .39f : Vines ? (big ? .157f : .143f) : .316f;
            advance = zero;
            windup = 0;
            route = TreantTravel.Default;
            if (Drives)
            {
                model.SamplePresentation(null, 0, 0, action, action.length * (role == Edge && big && !slash ? .679f : reachFrame), 1, zero);
                float rim = role switch
                {
                    Knuckle when big => .85f,
                    Edge when slash => 0.696f, Edge when big => Lerp(.37f, .93f, shown),
                    Ward => .54f + .32f * shown, Husk => 0.671f, _ => .306f
                };
                float radius = rim * body.transform.lossyScale.y + (move.FullyBlocked ? .22f : 0);
                var offset = ProjectOnPlane(Destination - Touch(big), up);
                float range = ProjectOnPlane(Destination - transform.position, up).magnitude;
                float distance = Clamp(Dot(offset, direction) - radius, 0, Max(0, range - 1.03f));
                advance = direction * distance + ClampMagnitude(offset - direction * Dot(offset, direction), .64f);

                PlanTransit(launch * swing);
                feet ??= MonsterFooting.ActionIK.Bind(model.Model);
                feet?.Reset();
            }
            if (route == TreantTravel.Default && !quiet)
            {
                support = Footfall ? leftFoot.position : rightFoot.position;
                strideStart = Footfall ? rightFoot.position : leftFoot.position;
                measuredReturn = landed = lifted = false;
            }
            float castAt = windup + launch * swing;
            if (Vines && !quiet)
            {
                // 가시가 가라앉고 흙이 양손까지 되돌아온 다음 두세 프레임 더 누른다.
                uprootAt = castAt + flight * RootReturnEnd + .057f;
                swing = uprootAt + .524f;
            }
            if (route == TreantTravel.Default) length = swing;
            windTime = (castAt - (CloseStrike ? .19f : 0)) / length;
            contactTime = (castAt + flight) / length;
        }

        internal float IdleRate => role switch
        {
            Knuckle => .52f, Ward => .58f, Root => .60f, Sap => .68f,
            Edge => .46f, Husk => .54f, _ => .53f
        };

        // 원본의 보폭과 상체 자세를 유지한다. 지지발 쪽으로 모델을 옮겨 발목의 수평 밀림만 되돌린다.
        void PlaceFeet(float blend, float recovery, float clock)
        {
            var fixedFoot = Footfall ? leftFoot : rightFoot;
            var freeFoot = Footfall ? rightFoot : leftFoot;
            if (Mending)
            {
                AnchorPair(support, strideStart, blend);
                return;
            }

            var heel = measuredReturn ? Vector3.Lerp(support, idleSupport, recovery) : support;
            var planar = ProjectOnPlane(heel - fixedFoot.position, up);
            model.Facing.position += planar * (measuredReturn ? 1f : Ease(0, .31f, blend));
            float clearance = Footfall ? rightLift : leftLift;
            if (!float.IsFinite(clearance)) return;
            // 디딘 발은 원본이 발목을 들어 올리는 순간에만 놓는다.
            if (clearance > .082f) lifted = true;
            if (!lifted && !Footfall)
                SetFoot(freeFoot, strideStart, blend * Ease(.082f, .012f, clearance), .257f);

            float left = swing - clock;
            float release = role == Sap ? .268f : .315f;
            if (lifted && !landed && clearance < .045f && left > release)
            {
                stepAnchor = freeFoot.position;
                landed = true;
            }
            if (landed)
            {
                float hold = Ease(release - .098f, release + .026f, left);
                SetFoot(freeFoot, stepAnchor, hold * Ease(.114f, .039f, clearance), .147f);
            }
            // 실제 보폭이 큰 쪽만 뒤꿈치를 조금 뗀다. 상체와 뻗는 발의 궤적은 클립을 따른다.
            float draw = Ease(release, release * .50f, left) * Ease(0, release * .39f, left);
            float stride = ProjectOnPlane(freeFoot.position - strideStart, up).magnitude;
            float lift = lifted ? draw * .117f * Ease(.014f, .269f, stride) : 0;
            float load = !lifted ? Ease(.077f, .026f, clearance) : landed ? Ease(.104f, .042f, clearance) : 0;
            float adjust = (lift - clearance) * load;
            if (Abs(adjust) > .001f)
                MonsterFooting.Bend(freeFoot, freeFoot.position + up * adjust, freeFoot.rotation);
            if (TrySole(out float minimum))
            {
                model.Facing.position += up * (stage.GroundAt(fixedFoot.position) - minimum);
                if (lift < .001f) SeatSoles();
            }
        }

        // 키와 다리 길이가 달라진 뒤에도 양쪽 발바닥이 같이 흙에 닿도록 한다.
        // 한쪽이 이미 들렸거나 땅을 떠난 동작은 여기에 들어오지 않는다.
        void SeatSoles()
        {
            float gap = Max(leftLift, rightLift);
            if (gap < .0008f || gap >= .085f || !float.IsFinite(gap)) return;
            Transform foot = leftLift > rightLift ? leftFoot : rightFoot;
            float down = gap * Ease(.085f, .037f, gap);
            MonsterFooting.Bend(foot, foot.position - up * down, foot.rotation);
            if (TrySole(out float floor))
                model.Facing.position += up * (stage.GroundAt(transform.position) - floor);
        }

        static void SetFoot(Transform foot, Vector3 point, float hold, float maxOffset)
        {
            var offset = ClampMagnitude(ProjectOnPlane(point - foot.position, up), maxOffset) * hold;
            if (offset.sqrMagnitude > .000002f) MonsterFooting.Bend(foot, foot.position + offset, foot.rotation);
        }

        // 회복과 낚아채기는 두 발 사이로 무게를 돌린다. 원본이 들어 올린 발은 당기지 않는다.
        void AnchorPair(Vector3 right, Vector3 left, float blend)
        {
            var offset = (right - rightFoot.position + left - leftFoot.position) * .5f;
            model.Facing.position += ProjectOnPlane(offset, up) * Ease(0, .39f, blend);
            SetFoot(leftFoot, left, blend * Ease(.091f, .018f, leftLift), .194f);
            SetFoot(rightFoot, right, blend * Ease(.091f, .018f, rightLift), .194f);
            if (TrySole(out float low)) model.Facing.position += up * (stage.GroundAt(transform.position) - low);
        }

        // 동료를 지킨 뒤 일어설 때 지지발은 두고 내디딘 발만 거둔다.
        // 팔을 찍는 원본과 보폭을 따르되 두 자세가 섞이는 순간 발바닥이 흙을 끌지 않게 한다.
        void BraceStep(float weight)
        {
            var brace = ProjectOnPlane(anchorFoot - rightFoot.position, up);
            model.Facing.position += brace * Ease(0, .063f, weight);
            if (!TrySole(out _) || !float.IsFinite(leftLift) || !float.IsFinite(rightLift)) return;
            float stride = ProjectOnPlane(leftFoot.position - braceStart, up).magnitude;
            float step = Sin(PI * Clamp01(weight));
            float raise = .119f * step * Ease(.003f, .137f, stride);
            float clearance = leftLift - rightLift;
            if (clearance < .161f)
            {
                float delta = Clamp(raise - clearance, -.079f, .108f);
                if (Abs(delta) > .001f)
                    MonsterFooting.Bend(leftFoot, leftFoot.position + up * delta, leftFoot.rotation);
            }
            if (TrySole(out float bottom))
                model.Facing.position += up * (stage.GroundAt(rightFoot.position) - bottom);
        }

        bool hasFootprints;
        Vector3 leftPrint, rightPrint;

        // 보스의 하체 보정 뒤에 남은 발목 밀림만 줄인다. 걷는 중이거나 발이 뜨면 원래 자세를 따른다.
        void HoldContact()
        {
            if (move != null || stage.PlayingEntrances || model.IsGroggy || unit.IsDead ||
                Protector && Guarding || Vines && steal < 1 || !leftFoot || !rightFoot)
            {
                hasFootprints = false;
                return;
            }
            // 원래 피격 클립의 복귀 구간까지 발을 받쳐 한 프레임에 발목이 튀지 않게 한다.
            float hold = model.Reacting ? 1 : role == Sap ? Ease(0, SapRelease, sapRest) : 0;
            if (hold <= 0)
            {
                leftPrint = leftFoot.position - transform.position;
                rightPrint = rightFoot.position - transform.position;
                hasFootprints = true;
                return;
            }
            if (!hasFootprints) return;
            BraceAnkle(leftFoot, leftPrint, leftLift, hold);
            BraceAnkle(rightFoot, rightPrint, rightLift, hold);
            if (TrySole(out float low))
                model.Facing.position += up * (stage.GroundAt(transform.position) - low);
        }

        void BraceAnkle(Transform foot, Vector3 print, float lift, float hold)
        {
            if (!float.IsFinite(lift) || lift > .163f) return;
            var drift = ProjectOnPlane(transform.position + print - foot.position, up);
            if (drift.sqrMagnitude > .36f * .36f) return;
            float weight = .889f * Ease(.163f, .109f, lift) * hold;
            var change = (drift - up * lift) * weight;
            if (change.sqrMagnitude <= .000002f) return;
            // 무릎을 끝까지 펴지 않고 닿을 수 있는 곳까지만 발목을 돌린다.
            var knee = foot.parent;
            var hip = knee.parent.position;
            float span = Vector3.Distance(hip, knee.position) + Vector3.Distance(knee.position, foot.position);
            float reach = Max(span * .988f, Vector3.Distance(hip, foot.position));
            var goal = hip + ClampMagnitude(foot.position + change - hip, reach);
            MonsterFooting.Bend(foot, goal, foot.rotation);
        }

        const float RootStroke = 1.38f;
        // 땅을 찍은 순간 0, 명중 1. 일반과 강타 모두 이 시각을 쓴다.
        const float RootSink = 1.826f, RootBuried = 2.414f;
        const float RootReturn = RootBuried + .155f, RootReturnEnd = RootReturn + .811f;
        float uprootAt;

        // VerticalAttack에서 땅을 찍는 순간까지는 그대로 재생한다. 체중이 실린 구간만
        // 천천히 통과하고, 모험가 쪽 뿌리가 사라지면 같은 클립의 일어서는 동작을 잇는다.
        float RootStrokeTime(float time)
        {
            float castAt = windTime * length;
            if (time <= castAt) return time / RootStroke;
            float pressed = Min(time, uprootAt) - castAt;
            float loaded = (castAt + pressed / (1f + 4.31f * pressed)) / RootStroke;
            if (time <= uprootAt) return loaded;
            float t = InverseLerp(uprootAt, swing, time);
            return Lerp(loaded, 1, t * (.104f + t * (1.69f - .794f * t)));
        }

        void SampleAction(float time)
        {
            float clock = time - windup;
            float play = Vines && !quiet ? RootStrokeTime(clock) : Clamp01(clock / swing);
            float at = Lerp(firstFrame, lastFrame, play) * action.length;
            if (route == TreantTravel.Default)
            {
                float fade = Min(.154f, swing * .16f);
                float settle = !quiet && (Vines || Raising || role == Sap && !Mending) ? .266f : fade;
                float blend = Ease(0, fade, clock) * (1 - Ease(swing - settle, swing, clock));
                // 손을 거두는 동안 지지발을 대기 자세로 돌려 놓는다. 마지막 두 프레임에 보정이 몰리지 않게 한다.
                bool plant = !quiet && (Vines || Raising || Footfall || role == Sap);
                float recovery = Ease(swing - .302f, swing, clock);
                if (plant && !Mending && !measuredReturn && recovery > 0)
                {
                    model.SamplePresentation(null, 0, 0, action, at, 0, zero);
                    idleSupport = Footfall ? leftFoot.position : rightFoot.position;
                    measuredReturn = true;
                }
                float weight = quiet ? .43f * blend : blend;
                if (role == Sap && shown > .001f)
                {
                    // 동작 전후에 손을 내렸다 다시 올리지 않도록 같은 높이에서 이어 준다.
                    if (Mending) model.SamplePresentation(strike, HighTime, CanopyHigh, action, at, weight, zero);
                    else model.SamplePresentation(mend, OpenTime, CanopyOpen, action, at, weight, zero);
                    LiftBranches(1 - weight * (Mending ? .731f : .96f));
                }
                else model.SamplePresentation(null, 0, 0, action, at, weight, zero);
                if (plant) PlaceFeet(blend, recovery, clock);
                return;
            }
            TravelAndStrike(time, at);
        }
    }
}
