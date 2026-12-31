using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using U = UnityEngine.Object;

namespace OZGL4.Monsters
{
    // Samples are ground-relative transforms, followed by jaw, landing and contact channels.
    // The damage result belongs to the battle controller, not to this visual clock.
    internal sealed class DragonPlayback : IDisposable
    {
        const int Channels = 16, TransformWidth = 7;
        const int Hips = 15, Chest = 44, Left = 59, Right = 88, Head = 70, Jaw = 71;
        const float Fps = 30;
        readonly Transform parent;
        GameObject effects;
        DragonVfx library;
        DragonCast cast;
        DragonParticles particles;
        DragonLight surface;
        DragonGlints accents, flame;
        DragonMist dust;
        DragonBreath breath;
        DragonSupport support;
        DragonWingDust wingDust;
        Camera lens;
        float[] pressure;
        MonsterUnit actor, ally;
        MonsterAppearance view;
        Collider target;
        Transform camera;
        Transform[] rig;
        Pose[] rest;
        Vector3 origin, forward;
        Vector3? healCenter;
        Quaternion turn;
        AllyTurn allyTurn;
        internal float Frame => frame;
        internal float OfferingTime { get; private set; }
        internal bool Empowered => charged;
        internal bool LongFlight => Playing && cast.boss && cast.Strike && cast.landFrame >= 130;
        internal float Touchdown => Playing ? cast.landFrame : 0;
        internal float ToWave => Playing ? (WaveFrame - clock) / (cast.sampleRate > 0 ? cast.sampleRate : Fps) : 0;
        // 12/26 전찬우 · 비행 중 반격이 명패에 묻히지 않게 시전 중인 용의 목을 겨냥한다. AI 검토 시 사용자에게 공유.
        internal Vector3? RipostePoint => Playing
            ? Vector3.Lerp(rig[Chest].position, rig[Head].position, .84f)
            : (Vector3?)null;
        // The cast clock drives the live jet, while the sampled skeleton keeps its
        // complete sweep. Only the airborne discharge expands between the contacts.
        bool charged;
        int waves;
        float discharge;
        internal int Wave { get; private set; }
        float WaveFrame => cast.hitFrame + (Wave - 1) * DragonBreath.WaveGap;
        internal bool NeedsWave => charged && Playing && onImpact == null && Wave < waves &&
            clock >= WaveFrame + DragonBreath.WaveGap - 18;
        internal float Framing => charged && Playing
            ? .69f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(9, 84, frame)) *
                (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(cast.landFrame - 48, cast.landFrame + 12, frame))) : 0;

        internal void ArmWave(Action contact)
        {
            if (!NeedsWave) return;
            Wave++;
            onImpact = contact;
        }

        float PoseTime(float time)
        {
            if (!charged || time <= cast.hitFrame || waves <= 1) return time;
            float extra = DragonBreath.Extended(waves);
            float u = Mathf.InverseLerp(cast.hitFrame, cast.hitFrame + 38 + extra, time);
            float easing = Mathf.Lerp(u, Mathf.SmoothStep(0, 1, u), .32f);
            return time - extra * easing;
        }

        void ResistJet(float time)
        {
            float fired = time - cast.eventFrame;
            float until = DragonBreath.FireEnd(waves) - fired;
            float energy = Mathf.SmoothStep(0,1,Mathf.InverseLerp(-6,4,fired)) *
                Mathf.SmoothStep(0,1,Mathf.InverseLerp(-6,6,until));
            if (energy <= .001f) return;
            float impact = 0;
            for (int i = 0; i < waves; i++)
            {
                float age = fired - i * DragonBreath.WaveGap;
                if (age > 0) impact += Mathf.Sin(age * .277f) * Mathf.Exp(-age * .106f);
            }
            Transform skull = rig[Head];
            Vector3 side = Vector3.Cross(Vector3.up, (target.bounds.center - skull.position).normalized).normalized;
            float effort = .38f * Mathf.Sin(fired * .99f) + .29f * Mathf.Sin(fired * 1.43f);
            skull.rotation = Quaternion.AngleAxis((-3.12f * impact + effort) * energy, side) * skull.rotation;
        }

        float frame, clock, travelCorrection;
        // 12/26 전찬우 · 목과 브레스는 계속 움직이고, 귀환 비행만 반격을 기다린다. AI 검토 시 사용자에게 공유.
        float liftOff;

        int retreatFrame;
        int stride, last;
        NativeArray<float> data;
        Action onImpact;
        public bool Playing => actor != null && cast != null;

        readonly ChaTierView stage;

        public DragonPlayback(Transform parent)
        {
            this.parent = parent;
            stage = parent.GetComponent<ChaTierView>();
        }

        public bool Begin(MonsterUnit unit, MonsterAppearance model, MonsterUnit recipient, Collider player,
            float ground, DragonVfx library, DragonCast cast, Action contact, bool flameAltar, int hits = 1)
        {
            if (!player || !model.Facing || !Camera.main || (cast.kind == DragonTechnique.Heal && !recipient))
                return false;
            var names = library.rig;
            var nodes = Resolve(model.Facing, names);
            stride = names.Length * TransformWidth + Channels;
            data = cast.motion.GetData<float>();
            if (nodes == null || data.Length % stride != 0)
            {
                Debug.LogError($"Invalid dragon rig or motion on {unit.name}", unit);
                return false;
            }
            last = data.Length / stride - 1;
            if (last <= cast.eventFrame || last <= cast.hitFrame)
                return false;
            if (this.library != library)
            {
                Dispose();
                this.library = library;
            }
            if (!effects && cast.sampleRate == 0)
            {
                effects = new GameObject("Dragon effects");
                effects.transform.SetParent(parent, true);
                particles = new DragonParticles(effects.transform, library);
                dust = new DragonMist(effects.transform, library);
                flame = new DragonGlints(effects.transform, library);
                accents = new DragonGlints(effects.transform, library);
            }
            if (effects) effects.SetActive(cast.sampleRate == 0);
            actor = unit;
            ally = recipient;
            view = model;
            target = player;
            this.cast = cast;
            lens = Camera.main;
            camera = lens.transform;
            model.ActionFeet = null;
            rig = nodes;
            rest = Capture(rig);
            origin = unit.transform.position;
            origin.y = ground;
            var path = Vector3.ProjectOnPlane(player.bounds.center - origin, Vector3.up);
            forward = path.sqrMagnitude > .0001f ? path.normalized : model.Facing.forward;
            allyTurn = AllyTurn.Prepare(parent, unit, model, recipient, cast.action, rig);
            if (allyTurn != null) allyTurn.Airborne = !cast.receiverMotion;
            turn = Quaternion.LookRotation(forward) * Quaternion.Inverse(Quaternion.LookRotation(cast.heading));
            travelCorrection = Mathf.Clamp(path.magnitude / cast.reach - 1, -.62f, .5f);
            charged = flameAltar && cast.boss && cast.kind == DragonTechnique.Inferno && cast.sampleRate > 0;
            waves = charged ? Mathf.Clamp(hits, 1, 3) : 1;
            Wave = 1;
            OfferingTime = 0;
            discharge = frame = clock = 0;
            liftOff = FirstLift();

            retreatFrame = 0;
            onImpact = cast.Strike ? contact : null;
            if (cast.HasDust && library.breathShader)
            {
                wingDust ??= new DragonWingDust(parent, library);
                wingDust.Reset();
            }
            if (cast.Crest)
                surface = new DragonLight(library.crestShader, model.Facing, library.warp);
            if (cast.sampleRate > 0)
            {
                if (cast.kind is DragonTechnique.Heal or DragonTechnique.Rally)
                {
                    support ??= new DragonSupport(parent, library);
                    support.Start(cast, unit, recipient, FloorAt, player.bounds.center);
                }
                if (!cast.receiverMotion)
                {
                    breath ??= new DragonBreath(parent, library);
                    if (pressure == null || pressure.Length < last + 1) pressure = new float[last + 1];
                    for (int i = 0; i <= last; ++i) pressure[i] = data[i * stride + stride - Channels];
                    breath.Reset(cast, pressure, charged, waves);
                }
                return true;
            }
            if (cast.kind is not (DragonTechnique.Curse or DragonTechnique.Drain or DragonTechnique.ChargedBolt))
                surface = new DragonLight(library.scales, cast.kind == DragonTechnique.Heal ? recipient.transform : model.Facing);
            return true;
        }

        // 뒷발이 지면을 떠난 구간에만 왕복 이동을 실어 준다. 실제 클립에서 양발이
        // 처음 함께 들리는 시각을 찾아 거리와 체형이 달라도 같은 자세에서 출발한다.
        float FirstLift()
        {
            if (!cast.Strike || cast.sampleRate <= 0 || cast.landFrame <= cast.hitFrame)
                return -1;
            const int left = 18 * TransformWidth + 1, right = 33 * TransformWidth + 1;
            for (int i = 1; i < cast.hitFrame; i++)
                if (data[i * stride + left] - data[left] > .04f &&
                    data[i * stride + right] - data[right] > .04f)
                    return i;
            return -1;
        }

        Vector3 FlightOffset(Vector3 offset, Quaternion facing)
        {
            if (liftOff < 0) return offset;
            float rise = Mathf.InverseLerp(liftOff + 17, liftOff, frame);
            float land = Mathf.InverseLerp(cast.landFrame - 28, cast.landFrame + 3, frame);
            float weight = Mathf.SmoothStep(0, .975f, Mathf.Max(rise, land));
            if (weight <= 0) return offset;
            float Ankles(int index)
            {
                int left = 18 * TransformWidth + index, right = 33 * TransformWidth + index;
                float Delta(int k) => Read(data, stride, frame, k) - data[k];
                return .5f * (Delta(left) + Delta(right));
            }
            // 전신과 날개 먼지의 기준점만 평면에서 옮긴다. 발목 회전과 착지 높이는 클립을 따른다.
            var drift = facing * new Vector3(Ankles(0), 0, Ankles(2));
            return Vector3.LerpUnclamped(offset, -drift, weight);
        }

        float FloorAt(Vector3 position)
        {
            if (stage && stage.ground && stage.ground.TryGetComponent<Terrain>(out var terrain))
                return stage.ground.position.y + terrain.SampleHeight(position);
            return origin.y;
        }

        float MotionRate()
        {
            float Ramp(float a, float b) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, frame));
            // 비늘을 세우고 푸는 동작만 다듬고 광택이 도는 순간은 남긴다.
            if (cast.kind is DragonTechnique.Scale or DragonTechnique.Shell or DragonTechnique.Mantle
                or DragonTechnique.Power or DragonTechnique.Guard or DragonTechnique.Reflect)
            {
                float crest = cast.eventFrame;
                float gather = Ramp(0, 10) * Ramp(crest - 2, crest - 11);
                float settle = Ramp(crest + 4, crest + 19) * Ramp(last, last - 13);
                return 1 + .54f * gather + .90f * settle;
            }
            if (!cast.Strike || cast.sampleRate <= 0) return 1;
            if (cast.boss && cast.kind == DragonTechnique.Inferno)
                return 1 + .24f * Ramp(0, 12) * Ramp(cast.eventFrame - 20, cast.eventFrame - 44);
            if (cast.landFrame <= cast.hitFrame) return 1;
            float depart = Ramp(0, 11) * Ramp(cast.eventFrame - 3, cast.eventFrame - 25);
            float bank = Ramp(cast.hitFrame + 6, cast.hitFrame + 21) * Ramp(cast.landFrame - 1, cast.landFrame - 19);
            float folded = Ramp(cast.landFrame + 13, cast.landFrame + 35) * Ramp(last, last - 18);
            if (cast.boss) return 1 + .22f * depart + .17f * bank + .75f * folded;
            return 1 + .23f * depart + .26f * bank + .92f * folded;
        }

        public void Tick(float groundedLift = 0)
        {
            support?.Tick(lens);
            if (cast == null)
                return;
            if (!actor || actor.IsDead || !view || !view.isActiveAndEnabled || view.Reacting || view.IsGroggy ||
                !target || !camera || (cast.kind == DragonTechnique.Heal && (!ally || ally.IsDead)) || frame >= last)
            {
                End();
                return;
            }
            if (!charged && view.HoldingRiposte && retreatFrame > cast.hitFrame)
                clock = view.BeforeRetreat(frame, clock, cast.hitFrame, retreatFrame);
            if (stage && !cast.Strike)
            {
                var cue = cast.kind switch
                {
                    DragonTechnique.Heal => MonsterCue.Heal,
                    DragonTechnique.Reflect or DragonTechnique.Guard or DragonTechnique.Scale or
                    DragonTechnique.Shell or DragonTechnique.Mantle => MonsterCue.Ward,
                    DragonTechnique.Power or DragonTechnique.Rally => MonsterCue.Rally,
                    _ => MonsterCue.Weaken
                };
                float lead = cue == MonsterCue.Heal ? .17f : cue == MonsterCue.Weaken ? .11f : .03f;
                stage.Cue(cue, clock, cast.eventFrame, lead * (cast.sampleRate > 0 ? cast.sampleRate : Fps));
            }

            if (NeedsWave) clock = Mathf.Min(clock, WaveFrame + DragonBreath.WaveGap - 16);
            discharge = onImpact == null ? clock : Mathf.Min(clock, WaveFrame);
            frame = Mathf.Min(last, PoseTime(discharge));
            float rate = cast.sampleRate > 0 ? cast.sampleRate : Fps;
            float step = Time.deltaTime;
            if (stage && stage.ActionSpeed > 1)
            {
                // 강화 브레스는 다음 타격을 대기열에서 꺼내기 전에도 앞뒤 두 접촉을 보호한다.
                float contact = cast.Strike ? WaveFrame : cast.eventFrame;
                float next = (contact - clock) / rate;
                float previous = Wave > 1 ? (clock - (contact - DragonBreath.WaveGap)) / rate : float.PositiveInfinity;
                if (charged && onImpact == null && Wave < waves)
                {
                    previous = -next;
                    next += DragonBreath.WaveGap / rate;
                }
                step = Mathf.Min(stage.MotionStep(next, step), step * GameLab.UI.BattlePace.After(stage.ActionSpeed, previous));
            }
            // 스토리 흑룡만 마지막 적중 뒤 복귀를 앞당긴다. 연타 간격과 기존 배속은 유지한다.
            else if (stage && cast.boss && cast.Strike && actor.Grade == MonsterGrade.FinalBoss &&
                Wave == waves && onImpact == null && !Dungeon.RunMode.Endless)
                step *= GameLab.UI.BattlePace.StoryBossRecovery((clock - WaveFrame) / rate);

            // The surviving flame altar feeds the wind-up. All three contacts are
            // still evaluated on this same clock, including pauses for a counter.
            if (charged && stage && stage.ShowOffering && OfferingTime < 1.032f)
            {
                float release = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.655f, .981f, OfferingTime));
                OfferingTime += step;
                step *= Mathf.Lerp(.154f, 1, release);
            }
            clock += step * rate * MotionRate();
            if (stage && cast.boss && cast.Strike)
            {
                if (cast.landFrame > 0) stage.Cue(MonsterCue.Gale, frame, 45, 8);
                stage.Cue(MonsterCue.Roar, frame, cast.eventFrame - 17, 15);
                stage.Cue(MonsterCue.Ember, frame, cast.eventFrame, 13);
                if (cast.kind == DragonTechnique.Inferno)
                    stage.Cue(MonsterCue.Thunder, frame, cast.hitFrame - 11, 8);
                if (cast.landFrame > 0) stage.Cue(MonsterCue.HeavyLand, frame, cast.landFrame, 1);
            }

            if (stage && !cast.boss && cast.Strike)
            {
                stage.Cue(MonsterCue.Wing, frame, 16, 2);
                if (cast.kind == DragonTechnique.ChargedBolt)
                    stage.Cue(MonsterCue.Thunder, frame, cast.eventFrame - 20, 8);
                var voice = cast.kind switch
                {
                    DragonTechnique.Gale => MonsterCue.Gale,
                    DragonTechnique.Frost => MonsterCue.Frost,
                    _ => MonsterCue.Bolt
                };
                stage.Cue(voice, frame, cast.eventFrame, voice == MonsterCue.Bolt ? 3 : 7);
                if (cast.landFrame > 0) stage.Cue(MonsterCue.Land, frame, cast.landFrame, 2);
            }

            if (cast.sampleRate > 0)
            {
                var offset = forward * (travelCorrection * Read(data, stride, frame, stride - Channels + 1));
                var castRotation = allyTurn?.Aim(frame, cast.eventFrame, cast.eventFrame + 10, last, turn) ?? turn;
                offset = FlightOffset(offset, castRotation);

                // 광폭화 이전의 월드 좌표 트랙은 커진 발바닥 높이만큼 기준점을 올린다.
                SampleFlight(origin + offset + Vector3.up * groundedLift, castRotation);
                if (allyTurn != null && allyTurn.Airborne) allyTurn.Flight();
                allyTurn?.Pose();
                PresentDust(Read(data, stride, frame, stride - Channels));
                if (cast.Crest)
                {
                    var axis = Vector3.ProjectOnPlane(rig[Chest].position - rig[Hips].position, Vector3.up);
                    surface.ApplyCrest(cast.kind == DragonTechnique.Power, frame - cast.eventFrame,
                        rig[Chest].position, axis.normalized);
                }
                if (cast.kind is DragonTechnique.Heal or DragonTechnique.Rally)
                    support.Present(lens, rig, origin, frame);
                if (!cast.receiverMotion)
                {
                    var aim = target.ClosestPoint(target.bounds.center - forward * .5f + Vector3.up * .2f);
                    var spellFocus = cast.kind == DragonTechnique.Heal ? support.Focus : rig[Chest].position;
                    if (charged) ResistJet(discharge);
                    breath.Draw(lens, rig, aim, (int)frame, origin.y, spellFocus, (int)discharge);
                }
                SignalImpact();
                return;
            }
            int a = (int)frame, b = Mathf.Min(last, a + 1);
            float t = frame - a;
            float Value(int k) => Mathf.LerpUnclamped(data[a * stride + k], data[b * stride + k], t);
            Vector3 V(int k) => new Vector3(Value(k), Value(k + 1), Value(k + 2));

            // Move the entire skeleton by the same offset for other formation slots.
            // Never stretch the bones or move the unit collider.
            var shift = Vector3.zero;
            if (cast.landFrame > 0 && cast.kind != DragonTechnique.Heal)
            {
                float advance = Vector3.Dot(V(Hips * TransformWidth), cast.heading);
                shift = forward * (Mathf.Max(0, advance) * travelCorrection);
            }
            shift += Vector3.up * groundedLift;
            Vector3 World(int k) => origin + shift + turn * V(k);
            SampleFlight(origin + shift, turn);
            int fx = stride - Channels;
            float Channel(int k) => Value(fx + k);
            Vector3 mouth = World(fx);
            if (cast.breath < 0)
            {
                var upper = rig[Head].TransformPoint(new Vector3(0, .0867904f, .499944f) / .9027f);
                var lower = rig[Jaw].TransformPoint(new Vector3(0, -.329856f, -.084666f) / .9027f);
                mouth = Vector3.Lerp(upper, lower, .44f);
            }
            var goal = target.bounds.center;
            float progress = 0;
            if (cast.Strike)
            {
                goal = target.ClosestPoint(goal + turn * V(fx + 13));
                float phase = Channel(12);
                progress = (phase - cast.release) / (cast.contact - cast.release);
            }
            var hips = rig[Hips].position;
            var chest = rig[Chest].position;
            var right = rig[Right].position;
            var recipient = origin;
            if (cast.kind == DragonTechnique.Heal && frame >= cast.eventFrame - 6)
            {
                healCenter ??= FindHealCenter(ally);
                recipient = ally.transform.position + healCenter.Value - Vector3.up * 1.01f;
            }
            particles.Clear();
            dust.ResetCloud();
            bool landing = cast.landFrame > 0 && frame >= cast.landFrame - 6;
            bool gust = landing || frame < cast.eventFrame - 20;
            if (gust) dust.Draw(hips, origin.y, Channel(10) * .68f * library.DustGain(cast.boss), Channel(11), cast.size);
            PresentDust(gust ? Channel(10) * 1.25f : 0);
            var focus = cast.kind == DragonTechnique.Heal ? recipient + Vector3.up * 1.05f : chest;
            surface?.Apply(cast, frame - cast.eventFrame, focus, forward, -camera.forward);
            if (cast.breath >= 0)
            {
                var jet = (turn * V(fx + 3)).normalized;
                if (Mathf.Abs(travelCorrection) > .01f)
                    jet = Vector3.Slerp(jet, (goal - mouth).normalized, Mathf.Clamp01(Mathf.Abs(travelCorrection) * 2));
                particles.Emit(cast, mouth, goal, progress, jet, Channel(6));
                flame.Show(cast.breath, mouth, jet, goal, Channel(6), Channel(9), Channel(7), Channel(8),
                    (Channel(12) - cast.contact) / 60, (Channel(12) - cast.release) / 60, cast.boss, target.bounds.min.y);
            }
            accents.Compose(cast, frame, mouth, chest, goal, recipient, forward, right, hips, progress, camera);
            particles.Present(cast, frame, hips, chest, goal, recipient, forward, origin.y, rig[Left].position, right, camera.right);
            SignalImpact();
        }

        Pose[] idle;

        // 비행 클립은 월드 좌표가 들어 있다. 대기로 돌아갈 때 목과 꼬리의 길이가 바뀌지 않게
        // 클립의 자세를 전부 적용한 뒤 같은 프레임의 로컬 회전과 위치를 섞는다.
        void SampleFlight(Vector3 anchor, Quaternion rotation)
        {
            float rate = cast.sampleRate > 0 ? cast.sampleRate : Fps;
            float t = Mathf.Min(frame / (.125f * rate), (last - frame) / ((cast.boss ? .32f : .24f) * rate));
            if (t >= 1)
            {
                PoseAt(rig, data, frame, stride, anchor, rotation);
                return;
            }
            if (idle == null || idle.Length < rig.Length) idle = new Pose[rig.Length];
            for (int i = 0; i < rig.Length; i++)
                idle[i] = new Pose(rig[i].localPosition, i == 0 ? rest[i].rotation : rig[i].localRotation);
            PoseAt(rig, data, frame, stride, anchor, rotation);
            float weight = Mathf.SmoothStep(0, 1, t);
            for (int i = 0; i < rig.Length; i++)
            {
                var joint = rig[i];
                joint.SetLocalPositionAndRotation(
                    Vector3.LerpUnclamped(idle[i].position, joint.localPosition, weight),
                    Quaternion.SlerpUnclamped(idle[i].rotation, joint.localRotation, weight));
            }
        }

        void PresentDust(float strength)
        {
            if (!cast.HasDust || wingDust == null) return;
            float Lift(int foot) => rig[foot].position.y - origin.y - data[foot * TransformWidth + 1];
            float clearance = Mathf.Min(Mathf.Min(Lift(18), Lift(33)), Mathf.Min(Lift(48), Lift(77)));
            wingDust.Present(lens, rig, cast, frame, origin.y, strength, clearance, last);
        }

        void SignalImpact()
        {
            if (onImpact != null && discharge >= WaveFrame)
            {
                var signal = onImpact;
                onImpact = null;
                signal();
                // 12/26 전찬우 · 비행 데이터의 수평 이동이 최대일 때가 귀환의 경계다. AI 검토 시 사용자에게 공유.
                if (view && view.HoldingRiposte && cast.sampleRate > 0 && cast.landFrame > cast.hitFrame)
                {
                    int advance = stride - Channels + 1;
                    retreatFrame = cast.hitFrame;
                    for (int i = cast.hitFrame + 1; i <= Mathf.Min(last, cast.landFrame); i++)
                        if (data[i * stride + advance] > data[retreatFrame * stride + advance])
                            retreatFrame = i;
                }
            }
        }

        internal static Transform[] Resolve(Transform facing, string[] names) =>
            names.Length > Right ? ResolveRig(facing, names) : null;

        internal static Transform[] ResolveRig(Transform facing, string[] names)
        {
            var nodes = new Transform[names.Length];
            int index = 0;
            foreach (var node in facing.GetComponentsInChildren<Transform>(true))
            {
                if (index == names.Length) break;
                if (index == 0 || node.name == names[index] ||
                    (index == 3 && node.name.StartsWith("BlackDragon", StringComparison.Ordinal)))
                    nodes[index++] = node;
            }
            return index == names.Length ? nodes : null;
        }

        internal static Pose[] Capture(Transform[] nodes)
        {
            var poses = new Pose[nodes.Length];
            for (int i = 0; i < nodes.Length; i++)
                poses[i] = new Pose(nodes[i].localPosition, nodes[i].localRotation);
            return poses;
        }

        internal static void Restore(Transform[] nodes, Pose[] poses)
        {
            for (int i = 0; i < nodes.Length; i++)
                if (nodes[i]) nodes[i].SetLocalPositionAndRotation(poses[i].position, poses[i].rotation);
        }

        static float Read(NativeArray<float> values, int width, float stamp, int index)
        {
            int row = (int)stamp;
            int a = row * width + index;
            return a + width < values.Length
                ? Mathf.LerpUnclamped(values[a], values[a + width], stamp - row)
                : values[a];
        }

        internal static void PoseAt(Transform[] nodes, NativeArray<float> values, float stamp,
            int width, Vector3 anchor, Quaternion rotation)
        {
            int row = (int)stamp;
            int a = row * width, b = Mathf.Min(a + width, values.Length - width);
            float t = stamp - row;
            Vector3 Point(int k) => new Vector3(values[k], values[k + 1], values[k + 2]);
            Quaternion Q(int k) => new Quaternion(values[k], values[k + 1], values[k + 2], values[k + 3]);
            for (int j = 0; j < nodes.Length; j++)
            {
                int k = j * TransformWidth;
                var p = Vector3.LerpUnclamped(Point(a + k), Point(b + k), t);
                var q = Quaternion.SlerpUnclamped(Q(a + k + 3), Q(b + k + 3), t);
                nodes[j].SetPositionAndRotation(anchor + rotation * p, rotation * q);
            }
        }

        // Sample once, when the first motes start. Pivots are at different heights on each skin.
        static Vector3 FindHealCenter(MonsterUnit unit)
        {
            var points = new List<Vector3>();
            var mesh = new Mesh();
            Vector3 sum = default;
            int count = 0;
            foreach (var skin in unit.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!skin.enabled || !skin.sharedMesh || skin.forceRenderingOff || skin.name == "Scale light")
                    continue;
                skin.BakeMesh(mesh, false);
                mesh.GetVertices(points);
                var matrix = skin.transform.localToWorldMatrix;
                foreach (var vertex in points)
                    sum += matrix.MultiplyPoint3x4(vertex);
                count += points.Count;
            }
            U.Destroy(mesh);
            return count == 0 ? Vector3.up : sum / count - unit.transform.position;
        }

        void End()
        {
            if (cast == null)
                return;
            if (frame < last) Restore(rig, rest);
            breath?.Hide();
            wingDust?.Hide();
            support?.Finish(frame >= last);
            surface?.Dispose();
            surface = null;
            if (effects)
            {
                particles.Clear();
                accents.Clear();
                flame.Clear();
                dust.ResetCloud();
                effects.SetActive(false);
            }
            onImpact = null;
            charged = false;
            cast = null;
            allyTurn = null;
            data = default;
            rig = null;
            rest = null;
            view = null;
            actor = ally = null;
            healCenter = null;
            target = null;
        }

        public void Dispose()
        {
            End();
            breath?.Dispose();
            wingDust?.Dispose();
            wingDust = null;
            support?.Dispose();
            breath = null;
            support = null;
            lens = null;
            library = null;
            if (!effects)
                return;
            dust.Dispose();
            flame.Dispose();
            accents.Dispose();
            U.Destroy(effects);
            effects = null;
        }
    }
}
