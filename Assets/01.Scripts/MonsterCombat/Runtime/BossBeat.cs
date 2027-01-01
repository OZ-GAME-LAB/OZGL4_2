using UnityEngine;
using static UnityEngine.Mathf;
using static OZGL4.Monsters.BossMove;

namespace OZGL4.Monsters
{
    // One continuous gesture per cast, even when several projectiles hit. Sample before the
    // phase skin, so the larger silhouette, grounded feet and hand sockets keep following it.
    internal sealed partial class BossBeat
    {
        internal readonly BossMove Move;
        internal readonly BossAlly Ally;
        internal readonly MonsterUnit Actor;
        internal readonly bool Soft, Entrance;
        internal bool Blocked { get; private set; }
        internal int Part { get; private set; }
        internal readonly int Power, SavedMana, RainCount, RainShots;
        readonly Vector3 ignition;
        readonly int rainMask;
        internal int DropSlot(int order)
        {
            // 꼬리가 먼저 닿는 쪽부터, 요격당한 자리는 건너뜁니다.
            for (int i = 0; i < 3; ++i)
                if ((rainMask & (1 << i)) != 0 && order-- == 0) return i;
            return 1;
        }
        internal readonly int BossHpChange;
        // These tickets still settle, but none should show a second attack on a successful counter.
        internal bool Dissipates => Ally == BossAlly.None && !Entrance &&
            (Move == Mirror || Move is (Rain or Eclipse) && Power <= 0);
        internal float ContactAt { get; private set; }
        // Fraction of the recovery during which the returning object is still in flight.
        internal float ReturnAt => Move == Pitch ? .655f : .548f;
        internal bool Settled => Landed && (Ally != BossAlly.None ||
            Phase >= Lerp(ContactAt, 1, ReturnAt));
        internal float Phase { get; private set; }
        internal bool Landed { get; private set; }
        internal bool Done => Phase >= 1;
        internal Vector3 Origin => member ? member.Origin : Actor ? Actor.transform.position : Vector3.zero;

        readonly BossCompanion member;
        readonly MonsterAppearance body;
        readonly Transform player;
        readonly AnimationClip clip;
        internal bool HasWingStrike { get; }
        readonly BossMoveArt art;
        readonly float duration, start, finish;
        readonly bool reduced;
        readonly System.Action hit;
        readonly ChaTierView stage;
        readonly Transform flightRoot;
        readonly Vector3 flightRest;
        // Extra actions extend recovery without creating more combat tickets or hits.
        readonly float followLength;
        internal float Elapsed { get; private set; }
        internal float FollowTime { get; private set; } = -1;
        internal float Duration => duration;
        internal Transform Talon(bool right) => right ? frontRight : frontLeft;
        internal Transform Pelvis => pelvis;
        internal Transform WingPalm(bool right) => right ? wingR : wingL;
        internal BossCompanion Member => member;
        internal bool IsSupport => Ally is BossAlly.Shell or BossAlly.Bud or BossAlly.Flower or BossAlly.Ash;
        internal bool StrikingSupport => Ally is BossAlly.Shell or BossAlly.Bud;
        internal bool HasGift => BossHpChange > 0 || BossTurn.Protection(Ally) > 0;
        internal bool Following => followLength > 0;
        internal const float BindTime = 1.592f, DrainTime = .848f;
        internal bool DelaysResult => Following && FollowTime < (Move == Grove ? BindTime : DrainTime);

        float age, overshoot;
        float flightTime;

        internal BossBeat(ChaTierView stage, BossMoveArt art, MonsterUnit unit, MonsterAppearance view,
            BossMove move, MonsterActionResolver.Step step, bool reduced, System.Action onContact, int shots, BossTurn arrival = null)
        {
            this.stage = stage;
            this.art = art;
            this.reduced = reduced;
            body = view;
            Actor = unit;
            player = stage.player;
            Move = move;
            Part = step?.Part ?? 0;
            Ally = step?.Ally ?? BossAlly.None;
            Blocked = step?.FullyBlocked == true;
            Soft = step?.Disrupted == true;
            Power = step?.Action.value ?? 0;
            SavedMana = step?.SavedMana ?? 0;
            RainCount = step?.RainCount ?? 0;
            rainMask = step?.RainMask ?? 0;
            RainShots = move == Rain ? shots : 0;
            EclipseHits = move == Eclipse && Power > 0 ? shots : 0;
            firstDrop = Part;
            BossHpChange = step?.BossHpChange ?? 0;
            hit = onContact;
            Entrance = step == null;
            if (!reduced && arrival != null)
            {
                if (Entrance && move == Grove && arrival.BoundItem != null) followLength = 2.147f;
                if (Entrance && move == Nest && arrival.ManaDrained > 0) followLength = 1.37f;
                if (IsSupport && HasGift) followLength = StrikingSupport ? .996f : .52f;
            }
            if (Ally != BossAlly.None)
            {
                member = unit.GetComponent<BossCompanion>();
                ContactAt = .64f;
                duration = reduced ? .29f : Ally switch
                {
                    BossAlly.Bud or BossAlly.Shell => .91f,
                    BossAlly.Thorn or BossAlly.Ember => .78f, _ => .66f
                };
                if (member) member.Cast(duration);
                return;
            }
            if (Dissipates)
            {
                duration = reduced ? .26f : move == Eclipse ? .89f : .54f;
                ContactAt = .56f;
                return;
            }
            (clip, duration, ContactAt, start, finish) = move switch
            {
                Grove => (art.sprout, 1.56f, .586f, .196f, .778f),
                Sap => (art.clap, 1.31f, .512f, .018f, .931f),
                Nest => (art.cradle, 1.49f, .553f, .031f, .817f),
                Altar => (art.shield, 1.47f, .524f, .067f, .751f),
                Roots when Part == 0 => (art.overhand, 1.52f, .631f, 0f, .97f),
                Roots => (art.rootCast, 1.01f, .482f, .09f, .79f),
                Pitch when Part == 0 => (art.throwBark, 1.69f, .647f, .412f, .922f),
                Pitch => (art.punch, 1.23f, .618f, .17f, .84f),
                Bark => (art.smash, 1.68f, .621f, .083f, .723f),
                Quake => (art.stomp ? art.stomp : art.rootCast, 1.29f, .563f, .48f, .856f),
                Drain => (art.drawSap, 1.61f, .442f, .114f, .736f),
                Dive when Part == 0 => (art.dive, DiveLength, DiveContact / DiveLength, 0f, .99f),
                Dive => (art.tail, 1.84f, .454f, .095f, .941f),
                Wing => (art.wing, 1.45f, reduced ? .604f : Soft ? .679f : .697f, .38f, .522f),
                Rain => (art.tail, RainLength, DropContact(0), .078f, .94f),
                Eclipse => (art.eclipse, EclipseLength, RayContact(0), 0f, 1f),
                _ => (art.punch, .96f, .51f, .02f, .91f)
            };
            if (reduced)
            {
                duration = Entrance ? .25f : duration * .56f;
                // Shortening a flying clip speeds up its roll. Use grounded
                // shoulder and breath gestures for skip and reduced motion.
                if (move == Dive) clip = art.eclipse;
                if (move == Wing) clip = art.shield;
            }
            if (!body || !body.Facing) return;
            if (move == Wing && !reduced && Actor.Grade == MonsterGrade.FinalBoss)
            {
                var strike = Resources.Load<AnimationClip>("GameLab/BlackDragonWingStrike");
                if (strike && body.AddPresentationClip(strike))
                {
                    clip = strike;
                    HasWingStrike = true;
                }
            }
            if (!HasWingStrike) body.AddPresentationClip(clip);
            if (!reduced && move == Eclipse && Power > 0) BindFlight();
            bool flying = !reduced && move is (Dive or Wing);
            if (flying && move == Dive)
            {
                body.AddPresentationClip(art.landing);
                body.AddPresentationClip(art.takeoff);
                body.AddPresentationClip(art.retreat);
                follow = Part == 0 && !Blocked && stage.TailFollows;
            }

            var parts = body.Facing.GetComponentsInChildren<Transform>(true);
            Transform Find(string id)
            {
                foreach (var joint in parts) if (joint.name == id) return joint;
                return null;
            }
            if (Actor.Grade != MonsterGrade.FinalBoss)
            {
                pelvis = Find("TreantPelvis");
                leftFoot = Find("TreantLFoot");
                rightFoot = Find("TreantRFoot");
            }
            else
            {
                pelvis = Find("YoungDragonPelvis");
                leftFoot = Find("YoungDragonLLegAnkle");
                rightFoot = Find("YoungDragonRLegAnkle");
                frontLeft = Find("YoungDragonLArmPalm");
                frontRight = Find("YoungDragonRArmPalm");
                if (flying || move is Nest or Rain)
                {
                    wingL = Find("YoungDragonLWingPalm");
                    wingR = Find("YoungDragonRWingPalm");
                }
                if (move is Eclipse or Wing or Rain or Dive)
                {
                    neck = Find("YoungDragonNeck1");
                    head = Find("YoungDragonHead");
                }
                // Capture before the first sample. At high speed a short clip
                // can move a toe noticeably between entry and its first frame.
                if (HasFeet && (!flying || Part == 0 || move == Dive))
                    launch = new Stance(pelvis, leftFoot, rightFoot, frontLeft, frontRight);
                if (move == Rain && !reduced)
                {
                    var lens = stage.GetComponent<GameLab.UI.BattleStageDirector>()?.view;
                    if (lens)
                    {
                        int first = DropSlot(0);
                        var right = Vector3.ProjectOnPlane(lens.transform.right, Vector3.up).normalized;
                        var target = BossCompanion.OrbBase(stage.AdventurerHome, Actor.transform.position, right, first);
                        target.y = stage.GroundAt(target) + BossCompanion.OrbHeight(first);
                        ignition = target;
                    }
                    tail = Find("YoungDragonTail5");
                    tailBase = Find("YoungDragonTail1");
                }
                if (!flying || HasWingStrike) return;
                flightRoot = pelvis;
                if (flightRoot)
                {
                    // A queued second hit starts from the first landing, never from the distant idle.
                    if (Part == 0) stage.FlightAnchor = flightRoot.position - Actor.transform.position;
                    flightRest = stage.FlightAnchor;
                }
                tail = Find("YoungDragonTail5");
                tailBase = Find("YoungDragonTail1");
                Sole Foot(Transform ankle, string prefix, bool hind) =>
                    new(ankle, Find(prefix + "Toe1"), Find(prefix + "Toe2"), Find(prefix + "Toe3"), hind);
                clawL = Foot(frontLeft, "LArm", false);
                clawR = Foot(frontRight, "RArm", false);
                rearL = Foot(leftFoot, "LLeg", true);
                rearR = Foot(rightFoot, "RLeg", true);
            }
        }

        readonly bool follow;
        readonly Transform frontLeft, frontRight;
        readonly Transform tail, tailBase, wingL, wingR, pelvis, leftFoot, rightFoot, neck, head;
        bool HasFeet => pelvis && leftFoot && rightFoot && frontLeft && frontRight;
        internal const float DiveSide = .93f;
        internal Vector3 LeadingClaw => frontLeft ? frontLeft.position : Origin;
        internal Vector3 StampingFoot => rightFoot ? rightFoot.position : Origin;
        internal Vector3 TailTip => tail ? tail.position : Origin;
        internal Vector3 WingTip(bool right) => (right ? wingR : wingL) is { } wing && wing ? wing.position : Origin;
        internal bool Linked => follow;
        internal bool GroundStrike => Ally == BossAlly.None &&
            (Move == Roots && Part == 0 || Move == Bark || Move == Pitch && Part > 0);
        internal float ReleaseAt => Move switch
        {
            Grove => .417f, Sap => .329f, Nest => .38f, Altar => .349f,
            Roots when Part == 0 => .463f, Bark => .441f,
            Pitch when Part == 0 => .447f, Pitch => .418f,
            Rain => RainRelease / RainLength,
            Wing => .417f, Quake => .453f, Eclipse => (Intake + RayLaunch) / EclipseLength, _ => .28f
        };

        static float Ease(float a, float b, float t) => SmoothStep(0, 1, InverseLerp(a, b, t));
        internal void Tick()
        {
            if (Done) return;
            if (!Actor || !player || Ally == BossAlly.None && (!body || !body.Facing || body.Dying))
            {
                Phase = 1;
                return;
            }
            float delta = Time.deltaTime;
            if (!reduced && stage && stage.ActionSpeed > 1f)
            {
                // 불비의 첫 명중부터 마지막 명중까지는 원래 연타 간격을 유지한다.
                bool falling = RainShots > 1 && age >= DropContact(0) * duration &&
                    age < DropContact(RainShots - 1) * duration;
                if (EclipseHits > 0)
                {
                    // 시전과 귀환만 배속하고 연타 간격은 지킨다.
                    if (EclipseTime < RayLaunch)
                        delta = stage.MotionStep(RayLaunch - EclipseTime, delta);
                    else if (EclipseTime > LastRay)
                        delta = stage.MotionStep(LastRay - EclipseTime, delta);
                }
                else if (!falling) delta = stage.MotionStep(ContactAt * duration - age, delta);
            }
            // 스토리 묘목의 공격이 닿은 뒤 지원 동작과 효과를 같은 속도로 재생한다.
            else if (!reduced && stage && StrikingSupport && Following && Landed && !Dungeon.RunMode.Endless)
                delta *= GameLab.UI.BattlePace.StoryBossRecovery(age - ContactAt * duration);
            Elapsed += delta;
            if (!reduced && Move == Wing && Ally == BossAlly.None && Phase < .965f)
            {
                float windup = Ease(.06f, .274f, Phase) * (1 - Ease(.326f, .409f, Phase));
                float drive = Ease(.384f, .47f, Phase) * (1 - Ease(.655f, .747f, Phase));
                float recoil = Ease(ContactAt - .023f, ContactAt + .003f, Phase)
                    * (1 - Ease(ContactAt + .007f, ContactAt + .043f, Phase));
                float rest = Ease(.73f, .806f, Phase) * (1 - Ease(.9f, .962f, Phase));
                delta *= 1 - (.35f * windup + .273f * drive + .21f * rest + .405f * recoil) * (Soft ? .9133f : 1);
            }
            age += delta;
            if (Following && age >= duration * .942f)
            {
                float release = duration * .942f;
                if (FollowTime < 0) FollowTime = age - release;
                else FollowTime += delta;
                age = release + Max(0, FollowTime - followLength);
            }
            float t = Clamp01(age / duration);
            if (!Landed && t >= ContactAt)
            {
                // 낮은 프레임률에서 타격이 밀려도 마지막 타격 뒤의 착지 시간을 남긴다.
                if (EclipseHits > 0) age = Min(age, ContactAt * duration + RayInterval * .5f);
                overshoot = t - ContactAt;
                t = ContactAt;
            }
            else if (BossHpChange != 0 && Ally == BossAlly.None && !Settled && Landed)
                t = Min(t, Lerp(ContactAt, 1, ReturnAt));
            Phase = t;
            if (body && clip && !HasWingStrike && !body.IsGroggy && !body.Reacting) Pose(t);
            if (!Landed && t >= ContactAt)
            {
                Landed = true;
                if (RainShots > 0 && Blocked) shieldedDrops |= 1 << (Part - firstDrop);
                if (Entrance) stage.RevealCompanions();
                hit?.Invoke();
            }
        }

        // Nominal animation seconds. Scaling the complete gesture keeps each
        // projectile, sound and hit on the same clock in reduced motion or hit stop.
        internal const float RainRelease = .70f, RainFlight = .38f, RainGap = 1f / 6f;
        const float Recovery = .43f;
        readonly int firstDrop;
        int shieldedDrops;
        float RainLength => RainRelease + (RainShots - 1) * RainGap + RainFlight + Recovery;
        float DropContact(int index) => (RainRelease + index * RainGap + RainFlight) / RainLength;
        internal float RainTime => Phase * RainLength;
        internal int DropsLanded => Part - firstDrop + (Landed ? 1 : 0);
        internal bool NextDrop => Landed && DropsLanded < Max(RainShots, EclipseHits);
        internal bool Shielded(int index) => (shieldedDrops & (1 << index)) != 0;
        internal void FollowDrop(MonsterActionResolver.Step step)
        {
            Part = step.Part;
            Blocked = step.FullyBlocked;
            ContactAt = EclipseHits > 0 ? RayContact(Part - firstDrop) : DropContact(Part - firstDrop);
            Landed = false;
        }

        void Fly(Vector3 offset, float blend)
        {
            if (!flightRoot) return;
            // Strip only baked travel. Keep a little of the wing stroke in the shoulders.
            var goal = Actor.transform.position + flightRest + offset;
            var residual = Vector3.ClampMagnitude(flightRoot.position - goal, .113f) * blend;
            flightRoot.position = goal + residual;
        }

        const float DiveContact = 1.26f;
        float DiveLength => DiveContact + (Blocked ? 1f : .53f);
        internal float DiveFraming
        {
            get
            {
                if (reduced || Part != 0 || Move != Dive || Ally != BossAlly.None) return 0;
                float v = flightTime / ContactAt;
                return Ease(.048f, .466f, v) * (1 - Ease(.569f, 1, v));
            }
        }

        // Keep the head on its approach to the hero as the two stock clips crossfade.
        // Pitch the whole body about the pelvis, never translate the head by itself.
        void AimDive(Vector3 direction, float v)
        {
            if (!head || !flightRoot || v <= .12f || v >= 1) return;
            var spine = head.position - flightRoot.position;
            float angle = Atan2(spine.y, Max(.01f, Vector3.Dot(spine, direction))) * Rad2Deg;
            float aim = 14 - 16 * Ease(.25f, .54f, v) - 25 * Ease(.56f, .81f, v);
            float blend = Ease(.12f, .36f, v) * (1 - Ease(.802f, .997f, v));
            var hinge = Vector3.Cross(direction, Vector3.up);
            flightRoot.rotation = Quaternion.AngleAxis(Clamp(aim - angle, -54, 54) * blend, hinge) * flightRoot.rotation;
        }

        void DiveAndTurn(float u, Vector3 axis, float length)
        {
            float reach = Max(0, length - 3.1f);
            // Strike with the near claw instead of putting the hero under the ribcage.
            // Carry that landing through the join and recenter only during the hop.
            var sidestep = (Vector3.Cross(Vector3.up, axis) * DiveSide - axis * 1.035f) * Clamp01(reach);
            float y, z;
            if (Part == 0)
            {
                float v = Min(1, u / ContactAt);
                float recoil = InverseLerp(ContactAt, 1, u);
                float vault = Ease(.135f, .547f, v);
                float descent = InverseLerp(.574f, 1, v);
                float plunge = descent * descent * (1.225f - .225f * descent);
                float press = Sin(PI * InverseLerp(.012f, .282f, v));
                y = 4.87f * (vault - plunge) - .29f * press - .21f * Sin(PI * InverseLerp(0, .45f, recoil));
                z = reach * Ease(.284f, 1, v) - .18f * press;
                float push = Ease(.227f, .964f, recoil);
                if (follow) z -= .31f * Ease(.22f, .95f, recoil);
                else
                {
                    z *= 1 - push;
                    y += 1.43f * Sin(PI * push);
                }
                float shift = Ease(.29f, .966f, v) * (follow ? 1 : 1 - push);
                var at = axis * z + Vector3.up * y + sidestep * shift;
                float diveSample = Lerp(.188f, .35f, Ease(.255f, .892f, v)) * art.dive.length;
                if (v < .555f)
                {
                    float dive = Ease(.216f, .542f, v);
                    body.SamplePresentation(art.takeoff, Lerp(.018f, .355f, v / .53f) * art.takeoff.length,
                        Ease(0, .126f, v), art.dive, diveSample, dive, at, null, true);
                }
                else
                {
                    float landing = Lerp(.696f, .811f, InverseLerp(.61f, 1, v)) + recoil * .066f;
                    if (follow || recoil <= .18f)
                        body.SamplePresentation(art.dive, diveSample, 1, art.landing, landing * art.landing.length,
                            Ease(.555f, .956f, v), at, null, true);
                    else
                        body.SamplePresentation(art.landing, landing * art.landing.length,
                            1 - Ease(.48f, 1, recoil), art.retreat, Lerp(.055f, .596f, recoil) * art.retreat.length,
                            Ease(.181f, .513f, recoil) * .744f * (1 - Ease(.691f, 1, recoil)), at, null, true);
                }
                Fly(at, Ease(.08f, .29f, v) * (1 - Ease(.78f, 1, v)));
                return;
            }

            float wind = Ease(.064f, .452f, u);
            float leave = Ease(.575f, .977f, u);
            float turn = Ease(.093f, .541f, u) * (1 - Ease(.56f, .922f, u));
            float twist = Sin(PI * InverseLerp(.025f, .277f, u));
            float recovery = Ease(.475f, .712f, u);
            float sample = u < ContactAt ? Lerp(.087f, .572f, u / ContactAt) : Lerp(.572f, .932f, InverseLerp(ContactAt, .74f, u));
            z = (reach - .31f - .93f * wind + .24f * recovery) * (1 - leave);
            y = -.652f * wind * (1 - recovery) + 1.41f * Sin(PI * leave);
            var offset = axis * z + Vector3.up * y + sidestep * (1 - Ease(.087f, .386f, u));
            float bank = 8 * twist - 69 * turn;
            if (u < .551f)
                body.SamplePresentation(art.landing, .877f * art.landing.length, 1, art.tail,
                    sample * art.tail.length, Ease(0, .187f, u), offset, null, true);
            else
                body.SamplePresentation(art.retreat, Lerp(.056f, .739f, InverseLerp(.551f, 1, u)) * art.retreat.length,
                    1 - Ease(.816f, 1, u), art.tail, sample * art.tail.length, 1 - Ease(.551f, .738f, u), offset, null, true);
            Fly(offset, 0);
            if (!flightRoot || !tail) return;
            flightRoot.rotation = Quaternion.AngleAxis(bank, Vector3.up) * flightRoot.rotation;
            // Keep the tip moving across the target. Only compensate for model scale around contact.
            float meet = Ease(.381f, ContactAt, u) * (1 - Ease(ContactAt, .537f, u));
            if (meet > 0) flightRoot.position += axis * (.025f * meet);
        }

        void PoseRain()
        {
            // One grounded backswing, one contact, one follow-through. The
            // number of surviving cores changes only the recovery window.
            float t = RainTime;
            float approach = InverseLerp(0, RainRelease, t);
            float sweep = InverseLerp(RainRelease, RainRelease + .432f, t);
            float recover = InverseLerp(RainRelease + .432f, RainLength, t);
            float sample = Lerp(.079f, .538f, approach * (.77f + .23f * approach))
                + .298f * sweep + .11f * recover;
            float weight = Ease(0, .235f, t) * (1 - Ease(RainLength - .46f, RainLength, t));
            flightTime = Phase;
            body.SamplePresentation(null, 0, 0, clip, sample * clip.length, weight, default);
        }

        void BraceRain()
        {
            float t = RainTime;
            float load = Ease(.06f, .42f, t) * (1 - Ease(.44f, .68f, t));
            float snap = Ease(.369f, .712f, t) * (1 - Ease(.824f, RainLength - .08f, t));
            pelvis.rotation = Quaternion.AngleAxis(9 * load - 18 * snap, Vector3.up) * pelvis.rotation;
            launch.Brace(1 - Ease(.917f, 1, Phase), .36f, .238f);
            RaiseWing(wingL, 11 * load + 8 * snap);
            RaiseWing(wingR, 8 * load + 15 * snap);
            var axis = Vector3.ProjectOnPlane(player.position - Actor.transform.position, Vector3.up).normalized;
            // Align the authored arc with the first surviving core, preserving
            // the length of the tail and the four planted contact points.
            float angle = Ease(.517f, RainRelease + .012f, t) * (1 - Ease(RainRelease + .015f, 1.069f, t));
            if (tail && tailBase && angle > 0 && ignition != Vector3.zero)
            {
                var direction = tail.position - tailBase.position;
                var target = ignition - tailBase.position;
                var aim = Quaternion.FromToRotation(direction, target);
                var steering = Quaternion.RotateTowards(Quaternion.identity, aim, 42);
                tailBase.rotation = Quaternion.Slerp(Quaternion.identity, steering, angle) * tailBase.rotation;
            }
            LiftTail(axis);
        }

        void Pose(float t)
        {
            var dir = Vector3.ProjectOnPlane(player.position - Actor.transform.position, Vector3.up);
            var axis = dir.normalized;
            if (reduced)
            {
                float push = RainShots > 0
                    ? Ease(0, RainRelease, RainTime) * (1 - Ease(RainLength - Recovery, RainLength, RainTime))
                    : Ease(0, ContactAt, t) * (1 - Ease(ContactAt, 1, t));
                float sampleAt = Move switch
                {
                    Dive or Eclipse => Lerp(.108f, .343f, push),
                    Rain => Lerp(.083f, .928f, t),
                    Wing or Mirror or Altar => Lerp(.172f, .367f, push),
                    _ => SampleAt(t)
                };
                float gain = Entrance ? .19f : Move == Dive && Part == 0 ? .56f : .37f;
                body.SamplePresentation(null, 0, 0, clip, sampleAt * clip.length, gain * push, default, null, false);
                return;
            }
            if (Move == Dive)
            {
                // The damage event samples exactly on contact. Ease any fraction of
                // a frame left over back into the recovery, avoiding a whip on the next frame.
                flightTime = t - (Landed ? overshoot * (1 - Ease(ContactAt, .954f, t)) : 0);
                DiveAndTurn(flightTime, axis, dir.magnitude);
                return;
            }
            if (Move == Rain && RainCount > 0)
            {
                PoseRain();
                return;
            }
            flightTime = t;
            float blend = Ease(0, .168f, t) * (1 - Ease(.792f, 1, t));
            float sample = SampleAt(t);
            Vector3 offset = default;
            bool air = Move == Wing;
            if (Move == Wing)
            {
                // Follow a single downstroke from FlyAttack. The hind feet take the
                // preload, push off as the wings turn, and absorb the landing.
                sample = .392f + .055f * Ease(.014f, .337f, t) +
                    .068f * Ease(.328f, .531f, t) + .01f * Ease(.531f, .758f, t);
                float open = Ease(.045f, .311f, t) * (1 - Ease(.72f, .943f, t));
                blend = open * (Soft ? .48f : .79f);
                float jump = Ease(.171f, .531f, t) * (1 - Ease(.564f, .915f, t));
                float squat = Sin(PI * InverseLerp(0, .237f, t));
                float absorb = Sin(PI * InverseLerp(.841f, .999f, t));
                float shove = Ease(.412f, .643f, t) * (1 - Ease(.652f, .938f, t));
                offset = Vector3.up * ((Soft ? .71f : 1.24f) * jump - .15f * squat - .141f * absorb)
                    - axis * ((Soft ? .16f : .37f) * shove);
            }
            else if (Move == Eclipse && Power > 0)
            {
                if (flightRig != null)
                {
                    SampleEclipse(axis);
                    return;
                }
                sample = .34f * Ease(0, .4f, t) + .6f * Ease(.78f, 1, t);
            }
            if (BossHpChange < 0)
            {
                float f = InverseLerp(Lerp(ContactAt, 1, ReturnAt), 1, t);
                float recoil = Ease(0, .29f, f) * (1 - Ease(.31f, 1, f));
                offset -= axis * ((Move == Pitch ? .31f : .17f) * recoil);
                blend = Max(blend, recoil * .61f);
                sample -= .052f * recoil;
            }
            body.SamplePresentation(null, 0, 0, clip, sample * clip.length, blend, offset, null, air);
            if (air) Fly(offset, blend);
        }

        // Keep the original motion curves around the characteristic pose. Only retime
        // the lead and recovery. The travelling effect has its own time to reach the hero.
        float SampleAt(float u)
        {
            float strike = Move switch
            {
                Grove => .495f, Sap => .317f, Nest => .371f, Altar => .34f,
                Roots when Part == 0 => .524f, Bark => .355f, Quake => .698f,
                Pitch when Part == 0 => .726f, Pitch => .448f,
                _ => -1
            };
            if (strike < 0) return Lerp(start, finish, u);
            float release = ReleaseAt;
            if (u < release)
            {
                float windup = u / release;
                // Let the weight hang behind the wrist. Keep the release sample
                // unchanged so the actual projectile still leaves from the hand.
                if (Move == Pitch && Part == 0)
                    windup *= .68f + .32f * windup;
                return Lerp(start, strike, windup);
            }
            float f = InverseLerp(release, 1, u);
            if (Move == Quake) return Lerp(strike, finish, f * .53f);
            return Lerp(strike, finish, f * (.55f + .45f * f));
        }

        // Phase 2 increases the scale of the pelvis after sampling. Lock the stance only
        // after this scale change, using the animated knee plane, never the mesh bounds.
        bool planted;
        Vector3 hipRest;
        Support left, right;

        // Cache the joint plane and the toes from the last planted pose. The body
        // can push against that stance without lengthening either leg segment.
        internal readonly struct Support
        {
            readonly Transform ankle, knee, hip;
            readonly Quaternion turn;
            readonly (Transform bone, Quaternion rest, Vector3 pivot)[] toes;
            readonly Vector3 fold, calfAxis;
            readonly Quaternion calfRest;
            internal readonly Vector3 at;

            internal Support(Transform foot, float pad = 0, bool rooted = false)
            {
                ankle = foot;
                knee = foot.parent;
                hip = knee.parent;
                at = foot.position - Vector3.up * pad;
                turn = foot.rotation;
                calfAxis = rooted ? at - knee.position : Vector3.zero;
                calfRest = rooted ? knee.rotation : Quaternion.identity;
                fold = Vector3.ProjectOnPlane(knee.position - hip.position, at - hip.position).normalized;
                // The dragon rolls each foot through three intermediate joints
                // before the individual claws. The treant has a single toe.
                var parts = foot.GetComponentsInChildren<Transform>(true);
                toes = new (Transform, Quaternion, Vector3)[parts.Length - 1];
                for (int i = 1; i < parts.Length; i++)
                    toes[i - 1] = (parts[i], parts[i].localRotation, parts[i].localPosition);
            }

            internal float Drop(Vector3 target)
            {
                var d = hip.position - target;
                float span = (Vector3.Distance(hip.position, knee.position) +
                    Vector3.Distance(knee.position, ankle.position)) * .995f;
                return Max(0, d.y - Sqrt(Max(0, span * span - d.x * d.x - d.z * d.z)));
            }

            internal void Hold(float weight) => Hold(weight, at, Quaternion.identity);

            internal void Hold(float weight, Vector3 target, Quaternion tilt)
            {
                if (weight <= .0001f) return;
                target = Vector3.Lerp(ankle.position, target, weight);
                var dir = target - hip.position;
                float reach = dir.magnitude;
                if (reach < .001f) return;
                dir /= reach;
                float a = Vector3.Distance(hip.position, knee.position);
                float b = Vector3.Distance(knee.position, ankle.position);
                float dist = Clamp(reach, Abs(a - b) + .0001f, a + b - .0001f);
                float along = (dist * dist + a * a - b * b) / (2 * dist);
                var pose = Vector3.ProjectOnPlane(knee.position - hip.position, dir);
                var bend = Vector3.ProjectOnPlane(fold, dir).normalized;
                var pole = Vector3.Lerp(pose.normalized, bend, weight).normalized;
                if (pole.sqrMagnitude < .001f) pole = bend;
                var joint = dir * along + pole * Sqrt(Max(0, a * a - along * along));
                var angle = Quaternion.Slerp(ankle.rotation, tilt * turn, weight);
                hip.rotation = Quaternion.FromToRotation(knee.position - hip.position, joint) * hip.rotation;
                var shin = target - knee.position;
                var aim = Quaternion.FromToRotation(ankle.position - knee.position, shin) * knee.rotation;
                // The treant's root tips share calf weights. Keep the bend, but
                // don't let the throwing wind-up twist the planted bark with it.
                if (calfAxis.sqrMagnitude > .00001f)
                    aim = Quaternion.Slerp(aim, Quaternion.FromToRotation(calfAxis, shin) * calfRest, weight);
                knee.rotation = aim;
                ankle.rotation = angle;
                foreach (var toe in toes)
                {
                    if (!toe.bone) continue;
                    toe.bone.SetLocalPositionAndRotation(
                        Vector3.Lerp(toe.bone.localPosition, toe.pivot, weight),
                        Quaternion.Slerp(toe.bone.localRotation, toe.rest, weight));
                }
            }
        }

        // The full-size dragon and the hatchlings share the same skeleton. Scale the
        // travel limits with the stance, including when the treant sprouts use it.
        internal readonly struct Stance
        {
            readonly Transform root;
            readonly Vector3 home;
            readonly Support l, r, foreL, foreR;
            readonly bool four;
            readonly float height;

            internal Stance(Transform pelvis, Transform left, Transform right, Transform armL, Transform armR,
                bool touchdown = false)
            {
                root = pelvis;
                home = root.position;
                // Measured skin clearance of the folded pads in IdleLanding.
                // The toes unroll for the second strike and need no extra offset.
                float hind = touchdown ? .038f : 0;
                float front = touchdown ? .014f : 0;
                l = new Support(left, hind);
                r = new Support(right, hind);
                four = armL && armR;
                foreL = four ? new Support(armL, front) : default;
                foreR = four ? new Support(armR, front) : default;
                height = Max(.1f, home.y - (l.at.y + r.at.y) * .5f);
            }

            internal void Brace(float weight, float travel, float dip)
            {
                if (!root || weight <= 0) return;
                var movement = root.position - home;
                var lateral = Vector3.ProjectOnPlane(movement, Vector3.up);
                var allowed = lateral * travel + Vector3.up * Clamp(movement.y, -dip * height, .17f * height);
                root.position = Vector3.Lerp(root.position, home + allowed, weight);
                float adjust = Max(l.Drop(l.at), r.Drop(r.at));
                if (four) adjust = Max(adjust, Max(foreL.Drop(foreL.at), foreR.Drop(foreR.at)));
                root.position -= Vector3.up * (Min(adjust, height * .47f) * weight);
                l.Hold(weight);
                r.Hold(weight);
                if (!four) return;
                foreL.Hold(weight);
                foreR.Hold(weight);
            }
        }

        readonly Stance launch;
        Stance stance;

        // Palm, pad and three claw tips in the YoungDragon bind pose. Sample only
        // these landmarks: the wrist changes height as the claws roll onto the floor.
        readonly struct Sole
        {
            readonly Transform heel, inner, middle, outer;
            readonly bool hind;

            internal Sole(Transform joint, Transform first, Transform second, Transform third, bool rear)
            {
                heel = joint;
                hind = rear;
                inner = first;
                middle = second;
                outer = third;
            }

            static float Toe(Transform toe, float length, float tip, float pad)
            {
                if (!toe) return float.PositiveInfinity;
                var m = toe.localToWorldMatrix;
                return m.m13 + Min(-m.m10 * length - m.m12 * tip, -m.m12 * pad);
            }

            internal float Gap(ChaTierView view)
            {
                if (!heel) return float.PositiveInfinity;
                var m = heel.localToWorldMatrix;
                float sole = hind ? Min(m.m12 * .57f - m.m11 * .079f, m.m12 * .227f - m.m11 * .202f)
                    : Min(m.m12 * .216f - m.m11 * .086f, m.m12 * .15f - m.m11 * .084f);
                float lowest = Min(m.m13 + sole, hind ? Toe(inner,.16f,.044f,.072f) : Toe(inner,.147f,.036f,.062f));
                lowest = Min(lowest, hind ? Toe(middle,.172f,.041f,.075f) : Toe(middle,.149f,.052f,.068f));
                lowest = Min(lowest, hind ? Toe(outer,.161f,.053f,.068f) : Toe(outer,.114f,.055f,.063f));
                return lowest - view.GroundAt(heel.position);
            }
        }

        readonly Sole clawL, clawR, rearL, rearR;

        void Land()
        {
            float settle = 0;
            if (Move == Dive)
            {
                if (Part == 0)
                {
                    float v = Clamp01(flightTime / ContactAt);
                    float recoil = InverseLerp(ContactAt, 1, flightTime);
                    float press = 1 - Ease(.135f, .35f, v);
                    float land = Ease(.918f, 1, v) * (follow ? 1 : 1 - Ease(.18f, .396f, recoil));
                    settle = press + land;
                }
                else settle = 1 - Ease(.581f, .681f, flightTime);
            }
            float gap = Min(Min(clawL.Gap(stage), clawR.Gap(stage)), Min(rearL.Gap(stage), rearR.Gap(stage)));
            if (!float.IsFinite(gap)) return;
            float lift = Clamp(.005f - gap, -1.24f, .51f);
            if (lift > 0 || settle > 0)
                flightRoot.position += Vector3.up * (lift * (lift > 0 ? 1 : settle));
        }

        // Transfer weight onto a new set of footprints at each impact. Keep
        // the feet free in the air, including the hop that powers the tail turn.
        void Grip()
        {
            if (!HasFeet) return;
            float t = flightTime;
            if (Move != Dive)
            {
                if (Move == Wing)
                {
                    float toes = 1 - Ease(.156f, .32f, t);
                    float landing = Ease(.798f, .918f, t) * (1 - Ease(.973f, 1, t));
                    launch.Brace(toes + landing, .55f, .29f);
                    return;
                }
                launch.Brace(1 - Ease(.028f, .137f, t), .48f, .23f);
                if (RainCount > 0)
                {
                    float kick = InverseLerp(.047f, .233f, t);
                    flightRoot.position += Vector3.up * (.215f * Sin(PI * kick));
                }
                return;
            }
            bool sweep = Part != 0;
            float push = sweep ? 1 - Ease(.062f, .144f, t) : 1 - Ease(.132f, .261f, t / ContactAt);
            launch.Brace(push, .46f, .39f);
            if (!sweep)
            {
                float v = t / ContactAt;
                float jump = InverseLerp(.128f, .357f, v);
                flightRoot.position += Vector3.up * (.205f * Sin(PI * jump));
            }
            else
            {
                float hop = InverseLerp(.068f, ContactAt, t);
                flightRoot.position += Vector3.up * (.93f * Sin(PI * hop));
            }
            if (t < ContactAt) return;
            if (!planted)
            {
                stance = new Stance(pelvis, leftFoot, rightFoot, frontLeft, frontRight, touchdown: !sweep);
                planted = true;
            }
            float brace = sweep ? 1 - Ease(.54f, .638f, t) :
                follow ? 1 : 1 - Ease(.19f, .399f, InverseLerp(ContactAt, 1, t));
            stance.Brace(brace, sweep ? .68f : .44f, .42f);
            if (!sweep && follow) return;

            // The rear toes leave on the push, then touch down after forward
            // momentum has slowed. The retreat clip otherwise scrapes the floor.
            float returning = sweep ? InverseLerp(.546f, .992f, t) :
                InverseLerp(.169f, .993f, InverseLerp(ContactAt, 1, t));
            float air = Sin(PI * returning);
            flightRoot.position += Vector3.up * (.82f * air * (1 - .76f * air));
        }

        // Fold the length of the tail around the terrain during the backward wing beat.
        // Rotating the chain preserves segment lengths and keeps the end off the floor.
        // The clip pitches its whole body down in flight. Raise the base of the
        // neck towards the horizon without stretching it or translating the head.
        void SightGust()
        {
            if (Move != Wing || !neck || !head) return;
            Vector3 reach = head.position - neck.position;
            var horizontal = Vector3.ProjectOnPlane(reach, Vector3.up);
            if (horizontal.sqrMagnitude < .001f || reach.y >= 0) return;
            float load = Ease(.087f, .217f, flightTime) * (1 - Ease(.51f, .827f, flightTime));
            var aim = Vector3.RotateTowards(reach, horizontal.normalized * reach.magnitude,
                33f * Deg2Rad, 0);
            var turn = Quaternion.FromToRotation(reach, aim);
            neck.rotation = Quaternion.Slerp(Quaternion.identity, turn, load * .84f) * neck.rotation;
        }

        void LiftTail(Vector3 axis)
        {
            if (!tail || !tailBase) return;
            float height = stage.GroundAt(tail.position) + .32f;
            if (Move == Dive && Part != 0)
            {
                // Raise the whip from its base, independently of the landing stance.
                float strike = Ease(.367f, .444f, flightTime) * (1 - Ease(.468f, .556f, flightTime));
                height = Lerp(height, player.position.y + .84f, strike);
            }
            float lift = height - tail.position.y;
            if (lift <= 0) return;
            var d = tail.position - tailBase.position;
            float length = d.magnitude;
            if (length < .1f) return;
            var ground = Vector3.ProjectOnPlane(d, Vector3.up);
            float limit = Clamp(height - tailBase.position.y, -length, length);
            // A nearly vertical tail has no stable azimuth. Follow the pelvis yaw
            // through the recovery instead of normalizing a vanishing projection.
            float unwind = Ease(.608f, .879f, flightTime);
            float bank = Move == Dive && Part != 0 ? -109 * (1 - unwind) : 0;
            var back = Quaternion.AngleAxis(bank, Vector3.up) * -axis;
            float steer = Ease(.01f, 1.97f, lift) * (1 - Ease(2.57f, 4.61f, ground.magnitude));
            if (Move == Dive && Part != 0 && flightTime < .58f) steer = 0;
            if (Move == Dive)
                steer = Max(steer, Ease(.613f, .665f, flightTime) * (1 - Ease(.819f, .921f, flightTime)));
            var flat = steer > .999f || ground.sqrMagnitude < .001f
                ? back : Vector3.Slerp(ground.normalized, back, steer);
            var to = flat * Sqrt(Max(0, length * length - limit * limit)) + Vector3.up * limit;
            var turn = Quaternion.FromToRotation(d, to);
            tailBase.rotation = turn * tailBase.rotation;
        }

        static void RaiseWing(Transform palm, float pitch)
        {
            if (pitch <= .01f || !palm || !palm.parent || !palm.parent.parent) return;
            var shoulder = palm.parent.parent;
            var hinge = Vector3.Cross(palm.position - shoulder.position, Vector3.up);
            if (hinge.sqrMagnitude > .001f)
                shoulder.rotation = Quaternion.AngleAxis(pitch, hinge) * shoulder.rotation;
        }

        void ClearWing(Transform palm, Vector3 side)
        {
            if (!palm || !palm.parent || !palm.parent.parent) return;
            var shoulder = palm.parent.parent;
            float height = stage.GroundAt(palm.position) + 1.86f;
            if (palm.position.y >= height) return;
            var d = palm.position - shoulder.position;
            if (d.sqrMagnitude < .01f) return;
            float y = height - shoulder.position.y;
            var outward = Vector3.ProjectOnPlane(d, Vector3.up);
            float brace = Ease(0, 1.47f, height - palm.position.y);
            var projected = Vector3.Slerp(outward.sqrMagnitude > .001f ? outward.normalized : side, side, brace);
            var goal = projected * Sqrt(Max(.01f, d.sqrMagnitude - y * y)) + Vector3.up * y;
            shoulder.rotation = Quaternion.FromToRotation(d, goal) * shoulder.rotation;
        }

        internal void FinishPose()
        {
            if (Dissipates || !body || !Actor || !player || body.Reacting || body.IsGroggy) return;
            // The grounded strike owns both the wing joints and the membrane.
            // Sample it after the phase's idle fan, before the wind reads the palms.
            if (HasWingStrike)
            {
                float weight = Soft ? 1 - .26f * Ease(.05f, .31f, Phase) * (1 - Ease(.72f, .94f, Phase)) : 1;
                body.SamplePresentation(null, 0, 0, clip, Phase * clip.length, weight, default);
                return;
            }
            if (flightRoot)
            {
                var approach = Vector3.ProjectOnPlane(player.position - Actor.transform.position, Vector3.up).normalized;
                if (Move == Dive && Part == 0) AimDive(approach, flightTime / ContactAt);
                Land();
                Grip();
                SightGust();
                LiftTail(approach);
                if (Move == Wing)
                {
                    var side = Vector3.Cross(Vector3.up, approach);
                    ClearWing(wingL, -side);
                    ClearWing(wingR, side);
                }
                return;
            }
            if (HasFeet && flightRig == null)
            {
                float grip = 1 - Ease(.954f, 1, Phase);
                if (reduced)
                {
                    launch.Brace(grip, .23f, .17f);
                    return;
                }
                if (Move == Rain && RainCount > 0)
                {
                    BraceRain();
                    return;
                }
                launch.Brace(grip, Move == Nest ? .295f : 1, Move == Nest ? .31f : .42f);
                if (Move is not (Eclipse or Nest)) return;
            }
            if (Move == Nest)
            {
                float open = Ease(.218f, .426f, Phase) * (1 - Ease(.634f, .887f, Phase));
                RaiseWing(wingL, 38 * open);
                RaiseWing(wingR, 31 * open);
                return;
            }
            if (Move == Eclipse && (Power <= 0 || !neck || !head)) return;
            if (Move == Eclipse)
            {
                // The breath clip stays braced. Its last few degrees follow the real target.
                if (flightRig != null)
                {
                    AimEclipse();
                    return;
                }
                float pressure = Ease(.29f, .493f, Phase) * (1 - Ease(.802f, .941f, Phase));
                var aim = (player.position + Vector3.up * .89f - head.position).normalized;
                float f = InverseLerp(ReleaseAt, .842f, Phase);
                float spring = Sin(PI * f) * (.023f * Sin(age * 47) + .014f * Sin(age * 73));
                var delta = Quaternion.FromToRotation(head.forward, aim);
                neck.rotation = Quaternion.Slerp(Quaternion.identity, delta, .34f * pressure) * neck.rotation;
                head.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(head.forward, aim),
                    pressure) * head.rotation;
                head.position += Vector3.up * spring;
                return;
            }
            if (Actor.Grade == MonsterGrade.FinalBoss || !pelvis || !leftFoot || !rightFoot) return;
            if (!planted)
            {
                planted = true;
                hipRest = pelvis.position;
                left = new Support(leftFoot, rooted: true);
                right = new Support(rightFoot, rooted: true);
            }
            var axis = Vector3.ProjectOnPlane(player.position - Actor.transform.position, Vector3.up).normalized;
            float w = Ease(0, .064f, Phase) * (1 - Ease(.91f, 1, Phase));
            float strength = reduced ? .32f : 1;
            float load = strength * Ease(.086f, ReleaseAt, Phase) * (1 - Ease(ContactAt, .92f, Phase));
            var goal = Vector3.Lerp(hipRest, pelvis.position, .29f) + axis * (load * (GroundStrike ? .21f : .08f));
            float crouch = GroundStrike ? .18f : Move == Quake ? .25f : .072f;
            goal.y = Min(hipRest.y - crouch * load, Lerp(hipRest.y, pelvis.position.y, .82f));
            pelvis.position = Vector3.Lerp(pelvis.position, goal, w);
            // Release the feet only once the sampled upper body is back at rest.
            float lockFeet = Ease(0, .036f, Phase) * (1 - Ease(.973f, 1, Phase));
            float push = 0;
            if (Move == Quake)
            {
                float lift = Ease(.057f, .208f, Phase) * (1 - Ease(.366f, ReleaseAt, Phase));
                push = strength * Sin(PI * lift * .5f);
            }
            var step = right.at + (axis * .27f + Vector3.up * 1.12f) * push;
            float lower = Max(left.Drop(left.at), right.Drop(step));
            pelvis.position -= Vector3.up * (Min(.35f, lower) * lockFeet);
            left.Hold(lockFeet);
            right.Hold(lockFeet, step, Quaternion.AngleAxis(-10 * push, Vector3.Cross(Vector3.up, axis)));
        }
    }
}
