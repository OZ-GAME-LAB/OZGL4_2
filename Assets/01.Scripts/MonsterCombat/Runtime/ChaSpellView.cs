using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Key = MonsterActionKey;

namespace OZGL4.Monsters
{
    // 시안의 60fps 키 시각을 실제 경과 시간으로 환산한다. 전투 판정과 독립적이다.
    internal sealed class ChaSpellView
    {
        internal const float Release = 98f;
        const float SampleRate = 60f;
        const float End = Release + 76;
        readonly IEnumerable<MonsterUnit> party;
        readonly ChaSpellGlow glow;
        float spearDip;

        MonsterUnit caster, recipient;
        MonsterAppearance view;
        // 현재 일반 어인의 창과 주문에만 적용한다. 정예의 별도 무기 연출은 그대로 둔다.
        bool NormalFishAttack => action == Key.Attack && caster && caster.Grade == MonsterGrade.Normal
            && !knight && performance && performance.clip && performance.bakedFootScale > 0
            && performance.effect is MonsterPerformance.Effect.Arcane or MonsterPerformance.Effect.Contact;

        FishmanHands hands;
        ChaRoleMotion role;
        internal static float LowStance(Collider target, Vector3 side = default)
        {
            if (!target) return 0;
            var player = target.GetComponentInParent<PlayerAnimation>();
            var rig = player ? player.VisualAnimator : null;
            if (!rig) return 0;
            if (!rig.avatar || !rig.avatar.isValid || !rig.isHuman) return player.Assassin ? 1 : 0;
            var head = rig.GetBoneTransform(HumanBodyBones.Head);
            if (!head) return 0;
            float height = head.position.y - player.transform.position.y;
            // 웅크린 상대에게만 팔을 내린다. 피격 동작을 따라가며 무기를 재조준하지 않는다.
            if (height <= .5f || height >= 1.22f) return 0;
            float lowered = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.22f, 1.04f, height));
            if (side == Vector3.zero) return lowered;
            // 창이 옆으로 비껴갈 때만 손목을 돌린다. 이미 창끝 쪽으로 기울어 있으면 그대로 찌른다.
            float lateral = Vector3.Dot(head.position - target.bounds.center, side);
            return lowered * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, -.045f, lateral));
        }

        Collider player;
        Key action;
        Quaternion home, aimed;
        AllyTurn allyTurn;
        float strikeLead;

        KnightVeil herald;
        TideBolt tide;

        FishmanSpell fishSpell;
        Vector3 start, finish;
        internal float Frame => frame;
        internal float ImpactFrame => performance ? performance.contact : 0;
        float frame, previousStep;
        bool released;
        MonsterSpeedProfile profile;
        MonsterPerformance performance;
        readonly ChaTierView stage;
        KnightVeil knight;
        KnightShadow shadow;
        TreantStrike treant;
        bool playingTreant;
        const int LeadIn = 14;
        MonsterSpeedProfile.Motion variant;
        int speed;
        readonly Vector3[] trail = new Vector3[10];
        int trailCount;
        float elapsed;
        const float VariantFrames = 156;
        // 12/26 전찬우 · 한 동작에서 실제로 뒤로 이동하기 시작하는 지점. AI 검토 시 사용자에게 공유.
        int retreatFrame;
        // 12/18 전찬우 수정 · 마법·브레스·역할별 근접 타격과 HUD 동기화
        // 후속 AI 인계 · 이 파일 검토 시 사용자에게 변경 내용과 이유 안내
        System.Action onImpact;

        public ChaSpellView(Transform parent, IEnumerable<MonsterUnit> units)
        {
            party = units;
            stage = parent.GetComponent<ChaTierView>();
            glow = new ChaSpellGlow(parent);
        }

        public IEnumerator Play(MonsterUnit unit, MonsterAppearance look, FishmanHands rig,
            // 12/18 전찬우 수정 · 공격별 적중 콜백
            // Key key, MonsterUnit ally, Collider target, ChaRoleMotion motion = null)
            Key key, MonsterUnit ally, Collider target, ChaRoleMotion motion = null, System.Action impact = null,
            MonsterSpeedProfile preset = null, MonsterSpeedProfile.Motion selected = null, int speedIndex = 0)
        {
            if (!look.Facing || (key == Key.Heal && (!ally || ally.IsDead))) yield break;
            profile = preset;
            performance = profile ? profile.Performance(key) : null;
            // 발을 고정한 시안은 이동 IK나 대기 자세를 중복 적용하지 않는다.
            if (performance && performance.HasBakedFootwork) look.ActionFeet = null;
            variant = selected;
            speed = speedIndex;
            trailCount = 0;
            retreatFrame = 0;
            elapsed = 0;
            if (profile) profile.Bind(look);
            caster = unit;
            view = look;
            hands = rig;
            role = motion;
            recipient = ally;
            player = target;
            action = key;
            frame = 0;
            released = false;
            onImpact = key is Key.Attack or Key.HeavyAttack ? impact : null;
            home = aimed = view.Facing.rotation;
            if (performance && !performance.clip && stage && profile.treantVfx)
            {
                if (treant == null || !treant.Matches(profile.treantVfx))
                {
                    treant?.Release();
                    treant = new TreantStrike(stage, profile.treantVfx);
                }
                playingTreant = treant.Bind(view, performance);
            }
            if (performance && !performance.clip && !playingTreant) performance = null;
            allyTurn = AllyTurn.Prepare(stage ? stage.transform : null, unit, view, ally, key);
            if (performance && unit.TryGetComponent<FishmanRelic>(out var relic) && relic.Matches(performance))
                fishSpell = new FishmanSpell(relic, stage, unit);
            strikeLead = 0;
            // 지원형의 내려찍기는 낮은 머리 높이까지 내리는 데 한 프레임도 채 걸리지 않는다.
            if (key == Key.HeavyAttack && unit.Type == MonsterType.Support &&
                unit.TryGetComponent<KnightVeil>(out _)) strikeLead = .7f * LowStance(player);
            // 뒤로 기울어 창과 가슴이 떨어지는 자세에 한해 맞기 직전 동작을 조금 당긴다.
            if (NormalFishAttack && performance.effect == MonsterPerformance.Effect.Contact &&
                stage && stage.DirectHit && player && player.GetComponentInParent<PlayerAnimation>() is { } hero)
                strikeLead = hero.Berserker ? 1.65f : hero.Lucia ? 1.3f : 0;

            if (key == Key.AllyDamageUp && stage) herald = unit.GetComponent<KnightVeil>();
            if (key == Key.Attack && performance && stage && unit.TryGetComponent<KnightVeil>(out var veil) &&
                veil.Begin(view, player, stage.ground))
            {
                knight = veil;
                shadow ??= new KnightShadow(stage.transform, knight.motion);
            }
            if (action == Key.Heal && ally != unit)
            {
                var delta = Vector3.ProjectOnPlane(ally.transform.position - unit.transform.position, Vector3.up);
                if (delta.sqrMagnitude > .001f) aimed = Quaternion.LookRotation(delta);
            }
            spearDip = NormalFishAttack && performance.effect == MonsterPerformance.Effect.Contact
                ? LowStance(player, view.Facing.right) : 0;

            while (view) yield return null;
            Cancel();
        }

        public void Cancel()
        {
            onImpact = null;
            if (view && view.Facing) view.Facing.rotation = home;
            if (profile) profile.SetBlade(0);
            if (herald) herald.EndSeal();
            herald = null;
            fishSpell?.Close();
            fishSpell = null;
            allyTurn = null;
            if (knight) knight.Finish();
            knight = null;
            shadow?.Clear();
            if (playingTreant) treant.Clear();
            playingTreant = false;
            performance = null;
            profile = null;
            variant = null;
            view = null;
            hands = null;
            role = null;
            caster = recipient = null;
            player = null;
            tide?.Clear();

            glow.Clear();
        }

        void DrawStance(bool guard, float u)
        {
            var root = view.Facing;
            var up = Vector3.up;
            var side = root.right;
            var forward = root.forward;
            float power = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.11f,.42f,u)) *
                Mathf.SmoothStep(1,0,Mathf.InverseLerp(.69f,.93f,u));
            if (power <= 0) return;
            if (guard)
            {
                var center = root.position + up*1.48f + forward*1.79f;
                var axis = (forward*.61f-side*.79f).normalized;
                var blue = new Color(.25f,.73f,1);
                for (int i=0; i<144; i++)
                {
                    float angle = i*Mathf.PI/72, z = Mathf.Cos(angle);
                    var edge = center + (axis*Mathf.Sin(angle)*(1+.24f*z)+up*z*1.29f)*power;
                    glow.Dot(edge,.105f,blue,.65f*power);
                    glow.Dot(Vector3.Lerp(edge,center,.1f),.07f,Color.white,.48f*power);
                }
                glow.Dot(center,2.38f,blue,.25f*power);
                for (int i=-20; i<=20; i++)
                {
                    glow.Dot(center+up*i*.0345f*power,.078f,Color.white,.57f*power);
                    glow.Dot(center+axis*i*.024f*power+up*.16f,.078f,Color.white,.57f*power);
                }
                return;
            }
            for (int i=0; i<48; i++)
            {
                float a = i*2.39996f+u*3, v = Mathf.Repeat(i*.37f+u*1.7f,1);
                var point = root.position+up*(.13f+v*3.89f)+(side*Mathf.Cos(a)+forward*Mathf.Sin(a))*1.48f*(1-.54f*v);
                glow.Dot(point,.21f*Mathf.Sin(v*Mathf.PI)*power,new Color(1,.69f,.16f),.82f);
            }
        }

        public void Dispose()
        {
            fishSpell?.Close();
            fishSpell = null;
            shadow?.Dispose();
            treant?.Release();
            tide?.Dispose();

            glow.Dispose();
        }

        static Vector3 Chest(MonsterUnit unit)
        {
            var body = unit.GetComponentInChildren<Collider>();
            return body ? body.bounds.center : unit.HitPoint(unit.transform.position);
        }

        void DrawWave(Vector3 center, float progress, Color color)
        {
            if (progress >= 1) return;
            center.y = view.Facing.position.y + .10f;
            for (int j=0; j<160; j++)
            {
                float a = 2*Mathf.PI*j/160;
                glow.Dot(center + new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*progress*5.5f,
                    .19f,color,1-progress*progress);
            }
        }

        void DrawFire(Vector3 mouth, Vector3 end, float release, float arrival)
        {
            var flame = new Color(1,.32f,.08f);
            var side = view.Facing.right;
            float u = frame / VariantFrames;
            float front = (frame-release)/(arrival-release);
            float Smooth(float a,float b,float x) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));
            float charge = Smooth(.07f,release/VariantFrames-.02f,u)*(1-Smooth(0,.07f,u-release/VariantFrames));
            if (charge > 0)
            {
                glow.Dot(mouth,.59f,flame,charge*.85f);
                glow.Dot(mouth,.21f,Color.white,charge*.82f);
                for (int i=0; i<28; i++)
                {
                    float angle = i*2.4f+u*3;
                    var ray = side*Mathf.Cos(angle)+Vector3.up*Mathf.Sin(angle)+view.Facing.forward*.45f;
                    glow.Dot(mouth+ray*(1-Mathf.Repeat(i*.137f+u*3,1))*1.22f,.135f*charge,flame,charge*.69f);
                }
            }
            if (!released) return;
            if (front <= 1.63f)
                for (int i=0; i<=164; i++)
                {
                    float x = i/164f;
                    float intensity = Smooth(x-.08f,x,front)*(1-Smooth(1.04f+x*.17f,1.32f+x*.31f,front));
                    if (intensity <= 0) continue;
                    var at = Vector3.Lerp(mouth,end,x);
                    glow.Dot(at,(.52f+.73f*x)*intensity,flame,.63f);
                    glow.Dot(at,(.22f+.23f*x)*intensity,new Color(1,.84f,.34f),.82f);
                    if (i%5 == 0)
                        glow.Dot(at+(side*Mathf.Cos(i+u*40)+Vector3.up*Mathf.Sin(i-u*32))*(.16f+.26f*x),
                            .28f*intensity,flame,.56f);
                }
            float rise = Mathf.Clamp01((frame-arrival)/(.29f*VariantFrames));
            if (rise > 0 && rise < 1)
                for (int i=0; i<34; i++)
                {
                    float angle = i*2.4f;
                    var spark = Vector3.up*(1+i%5)*.58f+side*Mathf.Cos(angle)*1.28f+view.Facing.forward*Mathf.Sin(angle);
                    glow.Dot(end+spark*rise,.16f*(1-rise),flame,.75f);
                }
        }

        void DrawBreath(Vector3 mouth, Vector3 end, float front, float time, Color color)
        {
            if (front > 3.2f) return;
            for (int j=0; j<=154; j++)
            {
                float p = j/154f, age = front-p;
                if (age < 0 || age > 2.2f) continue;
                float fade = Mathf.SmoothStep(0,1,age/.24f)*(1-Mathf.SmoothStep(0,1,(age-1.8f)/.4f));
                float width = (.26f+.72f*p)*fade;
                var point = Vector3.Lerp(mouth,end,p);
                glow.Dot(point,width*2,color,.18f);
                glow.Dot(point,width*.61f,Color.white,.55f);
                float angle = 24*p-15*time;
                var curl = view.Facing.right*Mathf.Sin(angle)+Vector3.up*Mathf.Cos(angle);
                glow.Dot(point+curl*width*.31f,width*.75f,Color.cyan,.54f);
            }
        }

        // 클립과 검광은 같은 시각을 사용한다. 프레임이 건너뛰어도 접촉 자세를 한 번 평가한다.
        void SampleKnight()
        {
            var motion = knight.motion;
            float time = elapsed * SampleRate;
            elapsed += MotionStep((LeadIn + motion.contact - time) / SampleRate, Time.deltaTime);
            float next = Mathf.Clamp(time - LeadIn, 0, motion.Last);
            // 누적 오차로 접촉이 다음 틱에 두 번 샘플링되는 것을 방지한다.
            float whole = Mathf.Round(next);
            if (Mathf.Abs(next - whole) < .001f) next = whole;
            // 12/26 전찬우 · 기사의 공격은 이어 가고 귀환 연출만 반격 뒤에 실행한다. AI 검토 시 사용자에게 공유.
            float active = view.BeforeRetreat(frame, next, motion.contact, motion.returning);
            elapsed -= (next - active) / SampleRate;
            next = active;
            frame = frame < motion.contact && next >= motion.contact ? motion.contact : next;
            glow.Begin();
            float weight = Mathf.SmoothStep(0, 1, time / LeadIn) *
                Mathf.SmoothStep(0, 1, (motion.Last - frame) / 11f);
            knight.Sample(frame, weight, profile, shadow, glow);
            if (stage)
            {
                stage.Cue(MonsterCue.Veil, frame, 17, 7);
                stage.Cue(MonsterCue.Armor, frame, 43, caster.Type == MonsterType.Support ? 6 : 2);
                stage.Cue(MonsterCue.Cleave, frame, motion.contact - 3, 4);
            }

            if (!released && frame >= motion.contact)
            {
                released = true;
                finish = player.ClosestPoint(player.bounds.center - view.Facing.forward * player.bounds.size.magnitude)
                    + view.Facing.forward * .06f;
            }
            shadow.Strike(frame - motion.contact, finish, view.Facing);
            glow.EndFrame();
            if (released && onImpact != null)
            {
                var notify = onImpact;
                onImpact = null;
                notify();
            }
        }

        float MotionStep(float untilHit, float dt) => stage ? stage.MotionStep(untilHit, dt) : dt;

        void SamplePerformance()
        {
            var p = performance;
            // 시간 누적 오차로 적중 직전 자세를 두 번 보여 주는 것을 막는다.
            float rate = playingTreant ? profile.treantVfx.frameRate : p.clip.frameRate;
            float next = Mathf.Min(p.Last, elapsed * rate);
            float nearest = Mathf.Round(next);
            if (Mathf.Abs(next - nearest) < .001f) next = nearest;
            if (frame < p.contact && next >= p.contact)
            {
                next = p.contact;
                elapsed = next / rate;
            }
            // 12/26 전찬우 · 창을 거두는 동안 관절, 발과 무기 효과를 같은 시각으로 평가한다. AI 검토 시 사용자에게 공유.
            if (view.HoldingRiposte && retreatFrame > p.contact)
            {
                next = view.BeforeRetreat(frame, next, p.contact, retreatFrame);
                elapsed = next / rate;
            }
            frame = next;
            float Ease(float a, float b) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, frame));
            // 어인은 몸과 무기, 투사체를 같은 시각으로 평가한다. 발이 땅을 짚는 박자는 유지한다.
            float pace = 1;
            if (NormalFishAttack)
            {
                if (p.effect == MonsterPerformance.Effect.Arcane && p.IsCast)
                {
                    // 양손이 앞으로 모이는 마지막 여섯 프레임은 남기고 이동은 실제 거리에 맞춘다.
                    // 첫걸음은 천천히 딛고 양발이 닿은 뒤 손을 모으는 정지 구간을 당긴다.
                    pace += .15f * Ease(4, 14) * Ease(p.release - 5, p.release - 18);
                    pace += .50f * Ease(p.release - 36, p.release - 24) * Ease(p.release - 7, p.release - 15);
                    if (released && frame < p.contact)
                    {
                        float distance = Vector3.Distance(start, finish);
                        float flight = Mathf.Clamp(.114f + distance * .027f, .246f, .337f);
                        float travel = (p.contact - p.release) / (rate * flight);
                        pace += (Mathf.Clamp(travel, 1, 3) - 1) * Ease(p.release - 2, p.release + 5)
                            * Ease(p.contact + 2, p.contact - 6);
                    }
                    pace += .24f * Ease(p.contact + 9, p.contact + 23) * Ease(p.Last, p.Last - 18);
                }
                if (p.effect == MonsterPerformance.Effect.Contact)
                {
                    pace += .34f * Ease(p.contact - 33, p.contact - 21) * Ease(p.contact - 2, p.contact - 12);
                    if (!view.HoldingRiposte)
                        pace += .21f * Ease(p.contact + 6, p.contact + 15) * Ease(p.returning + 5, p.returning);
                }
            }
            // 거목 내려찍기에서만 양팔을 묶고 정점에서 무게를 싣는다. 원본의
            // 접촉 키와 반격 대기, 지하 복귀는 다른 트랜트 동작과 같은 시계를 쓴다.
            bool greatSlam = playingTreant && action == Key.HeavyAttack && stage &&
                stage.PlayingMove == BossMove.Slam && stage.ReducePatternMotion != null &&
                !stage.ReducePatternMotion() && p.contact > 0;
            if (greatSlam)
            {
                float hit = p.contact;
                float gather = Ease(0, .108f * hit) * Ease(.61f * hit, .298f * hit);
                float clutch = Ease(.42f * hit, .631f * hit) * Ease(.934f * hit, .812f * hit);
                float stop = frame >= hit ? Ease(hit + 5.4f, hit + 1.41f) : 0;
                pace *= 1f - .288f * gather;
                pace *= 1f - .614f * clutch;
                pace *= 1f - .801f * stop;
            }
            elapsed += MotionStep((p.contact - frame) / rate, Time.deltaTime * pace);
            if (stage && action is Key.Heal or Key.ChargeHeavyAttack or Key.AllyDamageUp or Key.SelfBuff)
                stage.Cue(action == Key.Heal ? MonsterCue.Heal :
                    action == Key.ChargeHeavyAttack ? MonsterCue.Charge : MonsterCue.Rally, frame, p.release,
                    action == Key.Heal ? 10 : action == Key.ChargeHeavyAttack ? 15 : 2);

            bool heal = p.effect == MonsterPerformance.Effect.Heal;
            bool charge = p.effect == MonsterPerformance.Effect.Charge;
            float turn = Ease(0, p.release * .65f) * (1 - Ease(p.contact, p.Last));
            view.Facing.rotation = allyTurn?.Aim(frame, p.release, p.contact, p.Last, home) ?? Quaternion.Slerp(home, aimed, turn);
            var delta = heal || charge || p.IsCast ? Vector3.zero :
                Vector3.ProjectOnPlane(player.bounds.center - view.transform.position, Vector3.up);
            float radius = 0;
            if (delta.sqrMagnitude > .001f)
            {
                var contactPoint = player.ClosestPoint(player.bounds.center - delta);
                radius = Vector3.Dot(player.bounds.center - contactPoint, delta.normalized);
            }
            // 명중 이벤트와 총 길이는 그대로 두고 이동과 관절을 같은 시각으로 읽는다.
            float poseTime = frame;
            if (strikeLead > 0)
                poseTime += strikeLead * Ease(p.contact - 6, p.contact) * Ease(p.contact + 6, p.contact);
            var offset = p.Offset(poseTime, delta, radius, view.Model.transform.lossyScale.y);
            if (playingTreant)
            {
                // 지하 구간까지 베이크한 높이를 사용해 일반 지면 보정이 잠행을 취소하지 않게 한다.
                if (frame == 0) treant.Prepare(p, view, delta, radius, view.Model.transform.lossyScale.y);
                var position = view.transform.position + offset;
                position.y = stage.GroundAt(view.transform.position) + offset.y;
                if (greatSlam)
                {
                    // 망치가 방패 바로 앞에 닿게 해 숙인 몸통으로 플레이어를 덮지 않는다.
                    float reach = Ease(.39f*p.contact, p.contact) * Ease(p.contact+46, p.contact+20);
                    position -= delta.normalized * (Mathf.Min(2.54f, delta.magnitude*.304f) * reach);
                }
                view.Facing.position = position;
                if (stage && action is Key.Attack or Key.HeavyAttack)
                {
                    if (action == Key.Attack)
                    {
                        stage.Cue(MonsterCue.Branch, frame, p.release - 13, 2);
                        stage.Cue(MonsterCue.Roots, frame, p.release, 2);
                    }
                    else
                    {
                        stage.Cue(MonsterCue.Branch, frame, 19, 2);
                        stage.Cue(MonsterCue.Roots, frame, p.contact - 41, 2);
                        stage.Cue(MonsterCue.Swing, frame, p.contact - 4, 5);
                    }
                }

                treant.Sample(frame);
            }
            else
            {
                // 발걸음이 들어 있는 클립은 출발 전과 원위치에 선 뒤에만 대기 자세를 섞는다.
                float weight = !p.HasBakedFootwork ? Ease(0, 6) * (1 - Ease(p.Last - 7, p.Last)) :
                    NormalFishAttack
                    ? Ease(0, p.IsCast ? 4 : 2.5f) * Ease(p.Last, p.Last - (p.IsCast ? 12 : 10))
                    : 1;
                view.SamplePresentation(null, 0, 0, p.clip, poseTime / rate, weight, offset,
                    airborne: p.Flying && offset.y > .001f);
            }
            allyTurn?.Pose();
            fishSpell?.Pose(frame);
            if (action == Key.Attack)
            {
                profile.LeanIntoStrike(delta, Ease(p.contact - 17, p.contact) * (1 - Ease(p.contact + 2, p.contact + 18)));
                if (spearDip > 0)
                    profile.DipSpear(view.Facing, spearDip * Ease(p.contact - 15, p.contact - 1) *
                        Ease(p.contact + 16, p.contact + 2));
            }
            if (stage && action == Key.HeavyAttack && !playingTreant && p.clip)
            {
                stage.Cue(MonsterCue.Armor, frame, p.departure + 5, 2);
                stage.Cue(MonsterCue.Stride, frame, p.contact - 26, 12);
                stage.Cue(MonsterCue.Cleave, frame, p.contact - 4, 5);
            }

            int i = (int)frame;
            float intensity = Mathf.Lerp(p.light[i], p.light[Mathf.Min(i + 1, p.Last)], frame - i);
            float wave = frame < p.departure + 5 ? Ease(1, p.departure + 5) : Ease(p.release - 13, p.contact + 2);
            profile.SetBlade(intensity, Mathf.Lerp(.07f, 1.65f, wave));
            if (stage && NormalFishAttack)
            {
                if (p.effect == MonsterPerformance.Effect.Arcane)
                {
                    // 물살이 모이는 소리의 정점과 손에서 놓는 짧은 바람을 맞춘다.
                    stage.Cue(MonsterCue.Tide, frame, p.release, 23);
                    bool spray = !released && Time.timeScale > 0f && Time.timeScale <= 1.75f &&
                        frame < p.release - 2f * Mathf.Max(.5f, Time.timeScale);
                    stage.Cue(MonsterCue.Spray, frame, p.release, 8, audible: spray);
                    stage.Cue(MonsterCue.Ripple, frame, p.release, 2);
                }
                else if (p.effect == MonsterPerformance.Effect.Contact)
                    stage.Cue(MonsterCue.Thrust, frame, p.contact - 3, 5);
            }

            if (!released && frame >= p.release)
            {
                released = true;
                start = fishSpell != null ? fishSpell.Source : p.IsCast ? view.Facing.TransformPoint(p.castOrigin[p.release]) : profile.HasBlade ? profile.SwordTip : profile.Emitter;
                finish = heal ? Chest(recipient) : charge || p.effect == MonsterPerformance.Effect.Empower ? start : player.ClosestPoint(start);
            }
            if (frame >= p.contact && onImpact != null)
            {
                var notify = onImpact;
                onImpact = null;
                notify();
                // returning은 준비 동작이 시작되는 시점이다. 이동 곡선이 실제로 줄기 직전까지 흘려보낸다.
                if (view.HoldingRiposte && !p.IsCast && p.returning > p.contact && p.returning < p.Last)
                {
                    retreatFrame = p.returning;
                    while (retreatFrame < p.Last && p.progress[retreatFrame + 1] >= p.progress[p.contact])
                        retreatFrame++;
                }
            }
            if (playingTreant)
            {
                treant.Draw(p, frame, player.bounds.center);
                return;
            }
            glow.Begin();
            if (herald && herald.DrawSeal(stage, frame * VariantFrames / p.Last))
            {
                glow.EndFrame();
                return;
            }
            if (fishSpell != null) fishSpell.Draw(frame, p.release, p.contact, finish);
            else if (p.IsCast) DrawCast(p, i, intensity);
            else if (released && !charge)
            {
                float front = (frame - p.release) / Mathf.Max(1, p.contact - p.release);
                var color = new Color(1, .62f, .2f);
                switch (p.effect)
                {
                    case MonsterPerformance.Effect.Wind:
                    case MonsterPerformance.Effect.Breath:
                        color = p.effect == MonsterPerformance.Effect.Wind ?
                            new Color(.56f,.86f,1) : new Color(1,.31f,.04f);
                        DrawBreath(profile.Emitter, finish, front, elapsed, color);
                        break;
                    case MonsterPerformance.Effect.Heal:
                    case MonsterPerformance.Effect.Bolt:
                        color = new Color(.25f,.97f,.66f);
                        if (front < 1)
                            glow.Ball(Vector3.Lerp(start, finish, front) + Vector3.up *
                                (.17f * Mathf.Sin(Mathf.PI * front)), heal ? .094f : .22f, color);
                        break;
                }
                float pulse = Ease(p.contact-1, p.contact+2) * (1-Ease(p.contact+3, p.contact+17));
                if (pulse > 0)
                {
                    float rise = Ease(p.contact, p.contact+22);
                    if (heal) glow.Heal(finish, color, pulse, rise);
                    else glow.Burst(finish, view.Facing.forward, color, pulse*.66f, rise, false);
                }
            }
            glow.EndFrame();
        }


        // 구체의 출발점은 시전 클립과 함께 저장한 모델 기준 좌표를 쓴다.
        void DrawCast(MonsterPerformance p, int index, float strength)
        {
            bool attack = p.effect == MonsterPerformance.Effect.Arcane;
            bool heal = p.effect == MonsterPerformance.Effect.Heal;
            if (attack && NormalFishAttack && stage)
            {
                if (stage.HideSignals?.Invoke() == true) tide?.Clear();
                else
                {
                    tide ??= new TideBolt(stage.transform);
                    var cast = released ? start : view.Facing.TransformPoint(
                        Vector3.Lerp(p.castOrigin[index], p.castOrigin[Mathf.Min(index + 1, p.Last)], frame - index));
                    if (tide.Draw(glow, hands, cast, finish, view.Facing.forward, frame, p.release, p.contact, strength))
                        return;
                }
            }

            var color = attack ? new Color(.66f, .32f, 1) : heal ? new Color(.18f, 1, .7f) : new Color(1, .69f, .16f);
            var forward = view.Facing.forward;
            if (!released)
            {
                var origin = Vector3.Lerp(p.castOrigin[index], p.castOrigin[Mathf.Min(index+1, p.Last)], frame-index);
                var orb = view.Facing.TransformPoint(origin);
                glow.Ball(orb, (attack ? .134f : .085f) * strength, color);
                if (attack) glow.Gather(orb, forward, elapsed, strength, color, hands);
                return;
            }

            if (frame < p.contact)
            {
                float t = Mathf.InverseLerp(p.release, p.contact, frame);
                Vector3 Path(float u)
                {
                    // 공격구는 손을 떠날 때 천천히 가속한다. 잔상도 같은 경로를 따른다.
                    if (attack) u *= .25f + u * (1.5f - .75f * u);
                    float height = heal ? .38f : attack ? .09f : .12f;
                    return Vector3.Lerp(start, finish, u) + Vector3.up * (height * Mathf.Sin(Mathf.PI * u));
                }
                glow.Ball(Path(t), heal ? .084f : .134f * strength, color);
                if (attack)
                {
                    for (int j = 1; j < 25; j++)
                    {
                        float q = j / 25f;
                        glow.Dot(Path(Mathf.Max(0, t-q*.21f)), .228f*strength*(1-q), color, .48f);
                    }
                    if (frame < p.release+14)
                        glow.Dot(start, .28f*(1-(frame-p.release)/14), Color.Lerp(color, Color.white, .5f), .6f);
                }
                return;
            }

            float rise = Mathf.InverseLerp(p.contact, p.contact+36, frame);
            float pulse = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(p.contact-1, p.contact+3, frame)) *
                          Mathf.SmoothStep(1, 0, Mathf.InverseLerp(p.contact+8, p.contact+42, frame));
            if (pulse <= 0) return;
            if (attack) glow.Burst(finish, forward, color, pulse, rise, false);
            else if (heal)
            {
                glow.Heal(finish, color, pulse*.7f, rise);
                glow.Ring(finish, color, pulse*.72f, rise, true);
            }
            else
                foreach (var unit in party)
                    if (unit && !unit.IsDead) glow.Ring(Chest(unit), color, pulse*.72f, rise, false);
        }

        public void Tick()
        {
            if (!view) return;
            if (!view.isActiveAndEnabled || !caster || caster.IsDead || frame >= (knight ? knight.motion.Last : performance ? performance.Last : variant != null ? VariantFrames : role != null ? 240 : End) || ((performance || role != null || variant != null) && view.Reacting) ||
                (action == Key.Heal && (!recipient || recipient.IsDead)) ||
                (action is Key.Attack or Key.HeavyAttack && !player))
            {
                Cancel();
                return;
            }

            if (knight)
            {
                if (!knight.isActiveAndEnabled || view.IsGroggy) Cancel();
                else SampleKnight();
                return;
            }
            if (performance) { SamplePerformance(); return; }
            bool support = action is not (Key.Attack or Key.HeavyAttack);
            bool healing = action == Key.Heal;
            bool melee = variant != null ? !support && !variant.shot : role != null && role.Melee(action);
            bool breath = variant?.breath ?? (role != null && role.Breath(action));
            bool wave = role != null && support && !healing;
            float release = role?.ReleaseAt(action) ?? Release;
            if (variant != null)
            {
                float windup = variant.breath && action == Key.HeavyAttack ? (speed == 2 ? .14f : .225f)
                    : speed == 0 ? .23f : speed == 1 ? .17f : .105f;
                release = VariantFrames * (variant.impact - (variant.shot ? windup : 0));
                // 12/26 전찬우 · 배속과 복귀가 같은 공격 패턴을 사용한다. AI 검토 시 사용자에게 공유.
                // float durationScale = profile.FindPattern(action) is { } pattern ? (float)VariantFrames / pattern.frames : 1f;
                var pattern = profile.FindPattern(action);
                float durationScale = pattern != null ? (float)VariantFrames / pattern.frames : 1f;
                float next = MonsterSpeedProfile.Phase(elapsed * durationScale, variant.impact, speed) * VariantFrames;
                float contact = variant.impact * VariantFrames;
                // 12/26 전찬우 · 이동형 변형 공격도 복귀 시점만 늦춘다. AI 검토 시 사용자에게 공유.
                if (melee && view.HoldingRiposte && next > frame)
                {
                    float back = MonsterSpeedProfile.RetreatPhase(variant, speed, pattern != null) * VariantFrames;
                    float active = view.BeforeRetreat(frame, next, contact, back);
                    elapsed -= previousStep * ((next - active) / (next - frame));
                    next = active;
                }
                frame = frame < contact && next >= contact ? contact : next;
                previousStep = MotionStep((contact - frame) / (SampleRate * durationScale), Time.deltaTime);
                elapsed += previousStep;
            }
            float Ease(float a, float b) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a,b,frame));
            float turn = role == null ? Ease(0,30)*(1-Ease(Release+40,End)) : Ease(2,41)-Ease(191,239);
            if (variant != null) turn = Ease(0,30) * (1-Ease(124,VariantFrames));
            float impactFrame = variant != null ? variant.impact * VariantFrames : release + 26;
            if (stage && support)
            {
                var cue = action switch
                {
                    Key.Heal => MonsterCue.Heal,
                    Key.Defend => MonsterCue.Ward,
                    Key.ChargeHeavyAttack => MonsterCue.Charge,
                    Key.SelfBuff or Key.AllyDamageUp => MonsterCue.Rally,
                    _ => MonsterCue.Weaken
                };
                stage.Cue(cue, frame, release, healing ? 10 : cue == MonsterCue.Charge ? 15 : 2);
            }

            float endFrame = variant != null ? VariantFrames : role != null ? 240 : End;
            view.Facing.rotation = allyTurn?.Aim(frame, release, impactFrame, endFrame, home)
                ?? Quaternion.Slerp(home, aimed, turn);
            var dir = view.Facing.forward;
            var destination = support ? Chest(healing ? recipient : caster) : player.bounds.center;
            var anchor = variant != null
                ? profile.Sample(view, variant, speed, frame / VariantFrames, destination, action, hands)
                : role != null ? role.Pose(view, action, frame, destination) :
                hands != null && !view.Reacting ? hands.Pose(action, dir, frame)
                : Chest(caster) + Vector3.up * .42f + dir * .3f;
            allyTurn?.Pose();
            if (!released && frame >= release)
            {
                released = true;
                start = anchor;
                finish = support ? destination : player.ClosestPoint(start);
            }
            float arrival = variant != null ? variant.impact * VariantFrames : release + (melee ? 0 : breath ? 22 : wave ? 23 : support ? 33 : 39);
            // 12/18 전찬우 수정 · 발사 후 실제 도달 시 한 번만 전달
            if (onImpact != null && frame >= arrival)
            {
                var hitPlayer = onImpact;
                onImpact = null;
                hitPlayer();
            }
            float flight = arrival == release && released ? 1 : Mathf.InverseLerp(release, arrival, frame);
            Vector3 Path(float t) => Vector3.Lerp(start, finish, t) +
                Vector3.up * (role != null ? (support ? .96f : .35f) : support ? .72f : .12f) * Mathf.Sin(Mathf.PI*t);
            var orb = released ? Path(flight) : anchor;
            var color = melee ? new Color(1,.43f,.2f) : breath ? new Color(.16f,.73f,1) : healing ? new Color(.18f, 1, .7f) :
                support ? new Color(1, .69f, .16f) : new Color(.66f, .32f, 1);
            float time = frame / SampleRate;
            float power = support ? Ease(23, Release-4) :
                Ease(36, Release-23) * (1 - .2f*Ease(77,91) + .24f*Ease(91,Release));
            power *= 1 - Ease(arrival, arrival+8);
            glow.Begin();
            if (herald && herald.DrawSeal(stage, frame))
            {
                glow.EndFrame();
                return;
            }
            if (action is Key.Defend or Key.SelfBuff)
            {
                DrawStance(action == Key.Defend, frame / VariantFrames);
                glow.EndFrame();
                return;
            }
            if (action == Key.HeavyAttack && breath)
            {
                DrawFire(anchor, finish, release, arrival);
                glow.EndFrame();
                return;
            }
            if (action == Key.HeavyAttack && frame >= arrival)
            {
                float spread = Ease(arrival,arrival+35);
                if (spread < 1) glow.Ring(player.bounds.min + new Vector3(player.bounds.extents.x,.1f,player.bounds.extents.z),
                    new Color(1,.57f,.18f),1-spread,spread,false);
            }
            if (variant != null || role != null) power = Ease(37,release)*(1-Ease(arrival,arrival+8));
            if (variant != null && profile.sword && melee)
            {
                color = new Color(.27f,.68f,1);
                float light = Ease(arrival-34,arrival-12) * (1-Ease(arrival+14,arrival+34));
                if (profile.HasBlade && light > 0)
                {
                    var tip = profile.SwordTip;
                    for (int i = 1; i <= 20; i++)
                        glow.Dot(Vector3.Lerp(anchor,tip,i*.05f),.14f*light,color,.16f);
                    trailCount = Mathf.Min(trailCount + 1, trail.Length);
                    for (int i = trailCount-1; i > 0; i--) trail[i] = trail[i-1];
                    trail[0] = tip;
                    for (int i = 0; i < trailCount; i++)
                        glow.Dot(trail[i],.038f*(trailCount-i)*light,color,.58f);
                }
            }
            if (breath && released)
                DrawBreath(anchor, finish, (frame-release)/(arrival-release), time, color);
            else if (wave && released)
                DrawWave(destination, Mathf.InverseLerp(release,arrival+9,frame), color);
            else if (!melee && power > 0)
            {
                float size = (support ? .177f : .188f)*power*(1+.06f*Mathf.Sin(time*14));
                glow.Ball(orb, size, color);
                if (!released)
                {
                    glow.Gather(orb, dir, time, power, color, support ? null : hands);
                }
                else
                {
                    for (int j = 1; j < 25; j++)
                    {
                        float q = j / 25f;
                        glow.Dot(Path(Mathf.Max(0, flight-q*.21f)), size*(1-q)*1.7f, color, .48f);
                    }
                    glow.Dot(start, .66f*(1-(frame-release)/14), Color.Lerp(color, Color.white, .5f), .6f);
                }
            }
            float hit = released ? Ease(arrival-1,arrival+3)*(1-Ease(arrival+8,arrival+(melee ? 21 : breath ? 58 : 42))) : 0;
            if (hit > 0)
            {
                float rise = Ease(arrival, arrival+36);
                glow.Burst(finish, dir, color, hit, rise, support);
                if (healing) glow.Heal(finish, color, hit, rise);
                if (support)
                    foreach (var unit in party)
                    {
                        if (!unit || unit.IsDead || (healing && unit != recipient)) continue;
                        glow.Ring(Chest(unit), color, hit, rise, healing);
                    }
            }
            glow.EndFrame();
            // 12/26 전찬우 · 기본 역할 모션도 공격 자세가 아닌 복귀 구간에서 기다린다. AI 검토 시 사용자에게 공유.
            // if (variant == null) frame += Time.deltaTime * SampleRate * (role?.Rate(action, destination, frame) ?? 1f);
            if (variant == null)
            {
                float dt = Time.deltaTime * (role?.Rate(action, destination, frame) ?? 1f);
                float next = frame + MotionStep((arrival - frame) / SampleRate, dt) * SampleRate;
                frame = melee ? view.BeforeRetreat(frame, next, release, role.RetreatFrame) : next;
            }
        }
    }
}
