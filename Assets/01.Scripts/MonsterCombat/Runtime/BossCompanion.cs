using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using GameLab.UI;

namespace OZGL4.Monsters
{
    // The model belongs to the target generation, never to the boss animator.
    [DisallowMultipleComponent, RequireComponent(typeof(MonsterUnit))]
    public sealed partial class BossCompanion : MonoBehaviour
    {
        [SerializeField] Transform body;
        [SerializeField] Transform emitter;
        [SerializeField] Animator animator;
        [SerializeField] AnimationClip idle, cast, hurt, fall;
        [SerializeField] Transform[] petals;
        [SerializeField] Transform[] shell;
        internal BossAlly Role { get; private set; }
        internal int Slot { get; private set; }
        internal Vector3 Origin => emitter ? emitter.position : transform.position + Vector3.up * .6f;
        internal Transform Ornament => shown && body && body.gameObject.activeInHierarchy ? body : null;
        internal bool ShowPlate => !dying && (Orb ? shown && demo && demo.Battle?.Turn == Arrived &&
            demo.Battle.Phase == OZGL4.BattleCore.BattlePhase.PlayerTurn : Ornament);
        internal bool Orb => Role == BossAlly.Fireball;
        // 흑룡이 모험가를 바라보는 방향으로 펼칩니다. 이동 중인 모험가를 따라가지 않습니다.
        internal static Vector3 OrbBase(Vector3 home, Vector3 dragon, Vector3 right, int index)
        {
            var forward = Vector3.ProjectOnPlane(home - dragon, Vector3.up).normalized;
            if (forward.sqrMagnitude < .5f) forward = -right;
            var side = Vector3.Cross(forward, Vector3.up);
            if (Vector3.Dot(side, right) < 0) side = -side;
            var offset = VolleyOffset(index);
            return dragon + forward * offset.z + side * offset.x;
        }

        static Vector3 VolleyOffset(int index) => index switch
        {
            0 => new Vector3(-2.46f, 1.28f, 4.89f),
            1 => new Vector3(0.10f, 1.20f, 5.77f),
            _ => new Vector3(2.84f, 1.13f, 5.63f)
        };
        internal static float OrbHeight(int index) => VolleyOffset(index).y;
        internal Vector3 Core => transform.position + Vector3.up * OrbHeight(Slot - 1);
        bool anchored;
        internal float Bloom => Mathf.SmoothStep(0, 1, bloom);
        internal float ShellPulse => reduced ? 0 : Mathf.Pow(Mathf.Max(0, Mathf.Sin(3.4f * age + Slot)), 8);
        internal Transform VinePalm { get; private set; }
        internal float Grip => !shown || dying ? 0 : reduced ? 1 : Ease(.21f, .57f, age);
        internal Transform LeftGuard { get; private set; }
        internal Transform RightGuard { get; private set; }
        internal int Arrived { get; private set; }
        internal bool Queued { get; set; }
        MonsterUnit unit, owner;
        ChaTierView stage;
        BattleDemo demo;
        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        AnimationClipPlayable action;
        AnimationClip playing;
        float elapsed, duration, age, exit, bloom;
        Vector3 baseScale, basePosition;
        Quaternion baseRotation;
        float remaining, castLength, recoil;
        Transform pelvis, heelL, heelR, frontL, frontR;
        BossBeat.Stance footing;
        bool rooted;
        bool shown, dying, reduced;
        Light accent;
        Transform shellRoot;
        Transform[] fragments;
        Vector3[] axes;
        Quaternion[] bases;
        Transform shellCore, nest;
        Vector3 coreScale, nestScale;
        bool hatching;
        internal float Footprint => Role switch
        {
            BossAlly.Ember or BossAlly.Ash => 1.13f,
            BossAlly.Fireball => .75f,
            BossAlly.FireEgg or BossAlly.AshEgg => .89f,
            BossAlly.Flame or BossAlly.Scale => 1.04f,
            _ => .95f
        };

        internal void Place(MonsterUnit boss, int slot, BossAlly role, int round, ChaTierView actors)
        {
            unit = GetComponent<MonsterUnit>();
            owner = boss;
            Role = role;
            DressBlossom();
            Slot = slot;
            Arrived = round;
            stage = actors;
            demo = actors ? actors.GetComponent<BattleDemo>() : null;
            baseScale = body.localScale;
            basePosition = body.localPosition;
            baseRotation = body.localRotation;
            if (animator)
            {
                foreach (var bone in body.GetComponentsInChildren<Transform>(true))
                {
                    switch (bone.name)
                    {
                        case "TreantLPalm" when role == BossAlly.Thorn: VinePalm = bone; break;
                        case "Heartwood" when role == BossAlly.Shell:
                            var arm = bone.parent ? bone.parent.parent : null;
                            if (!arm) break;
                            if (arm.name == "TreantLForearm") LeftGuard = bone;
                            else if (arm.name == "TreantRForearm") RightGuard = bone;
                            else break;
                            // Keep the original grip and casting animation, hide the round cut faces.
                            foreach (var ring in bone.GetComponentsInChildren<MeshRenderer>(true))
                                ring.enabled = false;
                            break;
                        case "TreantPelvis": case "YoungDragonPelvis": pelvis = bone; break;
                        case "TreantLFoot": case "YoungDragonLLegAnkle": heelL = bone; break;
                        case "TreantRFoot": case "YoungDragonRLegAnkle": heelR = bone; break;
                        case "YoungDragonLArmPalm": frontL = bone; break;
                        case "YoungDragonRArmPalm": frontR = bone; break;
                    }
                }
            }
            body.gameObject.SetActive(false);
            if (!Application.isPlaying || !stage || !stage.player || !stage.ground) return;
            transform.SetParent(stage.transform, true);
            transform.localScale = Vector3.one;
            var skin = owner.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (skin)
                foreach (var r in body.GetComponentsInChildren<Renderer>(true))
                    r.renderingLayerMask = skin.renderingLayerMask;
            unit.Health.Damaged += React;
            Layout();
        }

        // Keep the existing rig and its opening animation. Restrict the pale
        // reflection to the flower tips and the pollen between the petals.
        void DressBlossom()
        {
            if (Role is not (BossAlly.Bud or BossAlly.Flower or BossAlly.Spines)) return;
            var finish = new MaterialPropertyBlock();
            foreach (var part in body.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mesh = part.transform;
                Color hue;
                float glow;
                if (part.name == "Pollen" && mesh.parent && mesh.parent.name == "Rosette")
                {
                    mesh.localScale = new Vector3(.19f, .12f, .19f);
                    hue = new Color(.92f, .53f, .139f);
                    glow = .38f;
                }
                else if (part.name.StartsWith("Petal ", System.StringComparison.Ordinal))
                {
                    float depth = .5f + .5f * Mathf.Sin(2.44f * mesh.GetSiblingIndex());
                    hue = Color.Lerp(new Color(.93f, .449f, .378f), new Color(1, .83f, .594f), depth);
                    glow = .146f;
                }
                else if (part.name.StartsWith("Sepal ", System.StringComparison.Ordinal))
                {
                    hue = new Color(.264f, .466f, .201f);
                    glow = .074f;
                }
                else if (part.name == "Hot tip" && Role == BossAlly.Spines)
                {
                    hue = new Color(.96f, .331f, .115f);
                    glow = 1.46f;
                }
                else continue;
                part.GetPropertyBlock(finish);
                finish.SetColor("_BaseColor", hue);
                finish.SetColor("_EmissionColor", hue.linear * glow);
                finish.SetFloat("_Smoothness", .32f);
                part.SetPropertyBlock(finish);
            }
        }

        internal void Layout()
        {
            if (!stage || !owner) return;
            var lens = stage.GetComponent<BattleStageDirector>()?.view;
            if (!lens) return;
            if (Role.IsArm())
            {
                if (!anchored) PlaceArm(lens);
                return;
            }
            if (Orb)
            {
                if (anchored) return;
                var right = Vector3.ProjectOnPlane(lens.transform.right, Vector3.up).normalized;
                var basePoint = OrbBase(stage.AdventurerHome, owner.transform.position, right, Slot - 1);
                basePoint.y = stage.GroundAt(basePoint);
                transform.SetPositionAndRotation(basePoint, Quaternion.identity);
                transform.localScale = Vector3.one;
                var hit = transform.Find("HitPoint");
                var head = transform.Find("HPPoint");
                if (hit) hit.position = Core;
                if (head) head.position = Core + Vector3.up * .325f;
                if (TryGetComponent<CapsuleCollider>(out var shape))
                {
                    shape.radius = .568f;
                    shape.height = 2 * shape.radius;
                    shape.center = Vector3.up * OrbHeight(Slot - 1);
                }
                anchored = true;
                return;
            }
            bool dragon = owner.Grade == MonsterGrade.FinalBoss;
            // Solve the initial formation on the terrain. Do not chase the camera during a strike.
            var anchor = lens.WorldToViewportPoint(owner.transform.position);
            // Project an arc towards the party. Its centre is one step ahead of both flanks.
            // Foreshortening on this camera makes a centred row hide behind the dragon's forelegs.
            bool trio = Role is BossAlly.Bud or BossAlly.Shell or BossAlly.Thorn;
            float side = Slot == 1 ? -1 : Slot == 2 ? 1 : 0;
            float across = trio ? 210 : dragon ? 179 : 185;
            float advance = side == 0 ? 1.28f : trio ? .88f : dragon ? 1.36f : 1.13f;
            float fit = Mathf.Min(1f / 1080, lens.aspect / 1920);
            float x = -122 * advance + side * across;
            float y = 148 * advance + (side == 0 ? 66 : (trio ? 20 : 8) + side * 61);
            anchor.x = Mathf.Clamp(anchor.x + x * fit / lens.aspect, .469f, .879f);
            anchor.y = Mathf.Clamp(anchor.y - y * fit, .255f, .501f);
            var ray = lens.ViewportPointToRay(anchor);
            Vector3 point = owner.transform.position;
            for (int i = 0; i < 3; i++)
            {
                var plane = new Plane(Vector3.up, point);
                if (!plane.Raycast(ray, out float distance)) break;
                point = ray.GetPoint(distance);
                point.y = stage.GroundAt(point);
            }
            point.y = stage.GroundAt(point) + .015f;
            var aim = Vector3.ProjectOnPlane(stage.AdventurerHome - point, Vector3.up);
            var eye = Vector3.ProjectOnPlane(lens.transform.position - point, Vector3.up).normalized;
            // Face the adventurer at emergence. Neither the camera nor a passing melee
            // animation should turn planted feet. Stationary props keep their presentation.
            bool fighter = trio || Role is BossAlly.Ember or BossAlly.Ash;
            if (!fighter) aim = !animator ? eye : Vector3.Slerp(aim.normalized, eye, dragon ? .27f : .41f);
            if (aim.sqrMagnitude < .0001f) aim = eye;
            transform.SetPositionAndRotation(point, Quaternion.LookRotation(aim.normalized));
            rooted = false;
            float scale = Role switch
            {
                BossAlly.Ember or BossAlly.Ash => 2.08f,
                BossAlly.FireEgg or BossAlly.AshEgg => 1.29f,
                BossAlly.Flame or BossAlly.Scale => 1.25f,
                BossAlly.Flower or BossAlly.Spines => 1.3f,
                _ => 1.57f
            };
            transform.localScale = Vector3.one * scale;
            if (accent) return;
            accent = new GameObject("Companion key").AddComponent<Light>();
            accent.transform.SetParent(transform, true);
            accent.transform.position = point + eye * 1.28f + Vector3.up * 1.73f;
            accent.type = LightType.Point;
            accent.range = 3.17f;
            accent.shadows = LightShadows.None;
            accent.intensity = 0;
            accent.color = Role switch
            {
                BossAlly.Bud or BossAlly.Flower => new Color(1, .96f, .51f),
                BossAlly.Shell or BossAlly.Scale or BossAlly.AshEgg or BossAlly.Ash => new Color(.57f, .79f, 1),
                _ => new Color(1, .48f, .235f)
            };
        }

        // Preserve the empty shell for a few frames, without keeping the egg's HP, collider or target identity.
        internal void InheritShell(BossCompanion egg)
        {
            if (!Application.isPlaying || !stage || !egg || !egg.shown || egg.shell == null ||
                egg.shell.Length == 0 || Role is not (BossAlly.Ember or BossAlly.Ash)) return;
            shellRoot = egg.body;
            shellRoot.SetParent(transform, true);
            shellCore = egg.emitter;
            if (shellCore) coreScale = shellCore.localScale;
            nest = shellRoot.Find("Nest");
            if (nest) nestScale = nest.localScale;
            fragments = egg.shell;
            axes = new Vector3[fragments.Length];
            bases = new Quaternion[fragments.Length];
            for (int i = 0; i < fragments.Length; ++i)
            {
                var part = fragments[i];
                bases[i] = part.localRotation;
                axes[i] = part.localRotation * Vector3.forward;
            }
            hatching = true;
        }

        void Hatch(float time)
        {
            if (!shellRoot) return;
            float t = reduced ? 1 : Mathf.Clamp01(time / .906f);
            if (t >= 1)
            {
                Destroy(shellRoot.gameObject);
                shellRoot = shellCore = null;
                fragments = null;
                axes = null;
                bases = null;
                return;
            }
            float strain = Ease(0, .13f, t) * (1 - Ease(.15f, .37f, t));
            float fade = 1 - Ease(.74f, 1, t);
            shellRoot.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 39) * strain * 5);
            if (shellCore) shellCore.localScale = coreScale * (1 - Ease(.14f, .34f, t));
            if (nest) nest.localScale = nestScale * fade;
            for (int i = 0; i < fragments.Length; ++i)
            {
                var part = fragments[i];
                float phase = Mathf.Repeat(i * .618034f + Slot * .363f, 1);
                float chip = Mathf.Repeat(i * .37413f + Slot * .17f, 1);
                float f = Mathf.InverseLerp(.106f + .164f * phase, .831f + chip * .15f, t);
                float spread = 1 - Mathf.Pow(1 - f, 2.35f);
                var dir = axes[i];
                var spin = Vector3.Cross(Vector3.up, dir);
                float land = .394f + .271f * chip;
                float fallAt = Mathf.Min(1, f / land);
                float bounce = Mathf.Clamp01((f - land) / .203f);
                float height = fallAt * (1.03f + 2.64f * chip) * (1 - fallAt)
                    - .826f * fallAt * fallAt + (.137f + .24f * phase) * Mathf.Sin(Mathf.PI * bounce);
                float angle = (69 + phase * 41) * (1 - Mathf.Pow(1 - fallAt, 1.51f))
                    + 13 * Mathf.Sin(Mathf.PI * bounce);
                var roll = (i % 2 == 0 ? -1 : 1) * (41 + 162 * chip) * spread;
                var turn = Quaternion.AngleAxis(roll, dir) * Quaternion.AngleAxis(angle, spin) * bases[i];
                // Keep the centre of mass on the ballistic path while the curved plate spins.
                float shrink = (1 - (.47f + .26f * phase) * Ease(.017f, land, f)) * fade;
                var at = dir * (.85f + (1.12f + 1.47f * phase) * spread + .031f * strain)
                    + spin * ((chip - .45f) * 1.38f * spread)
                    + Vector3.up * (height - .29f * (1 - shrink));
                part.localRotation = turn;
                part.localScale = Vector3.one * shrink;
                part.localPosition = at - turn * Vector3.forward * (.85f * shrink);
            }
        }

        static float Ease(float a, float b, float v) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, v));

        internal void Reveal(bool still)
        {
            if (shown || !stage || !unit || unit.IsDead) return;
            Layout();
            shown = true;
            reduced = still;
            if (Orb) return;
            body.gameObject.SetActive(true);
            if (animator && idle)
            {
                animator.fireEvents = false;
                animator.applyRootMotion = false;
                graph = PlayableGraph.Create("Boss companion");
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var output = AnimationPlayableOutput.Create(graph, "Model", animator);
                mixer = AnimationMixerPlayable.Create(graph, 2);
                var rest = AnimationClipPlayable.Create(graph, idle);
                rest.SetTime(Slot * .28);
                rest.SetSpeed(still ? .45 : 1);
                graph.Connect(rest, 0, mixer, 0);
                mixer.SetInputWeight(0, 1);
                output.SetSourcePlayable(mixer);
                graph.Play();
                if (hatching && !reduced) Play(stage.HatchPose, .92f);
            }
            age = still ? 1 : -(Slot - 1) * (hatching ? .062f : .059f);
            Animate(0);
        }

        void React(MonsterHealth hp)
        {
            if (Orb || !shown || dying) return;
            if (Role.IsArm())
            {
                ReactArm(hp.CurrentHp == 0);
                return;
            }
            if (hp.CurrentHp == 0) BeginExit();
            else
            {
                recoil = .33f;
                remaining = 0;
                Play(hurt, .34f);
            }
        }

        internal void Cast(float seconds)
        {
            remaining = castLength = seconds;
            Play(cast, seconds);
        }

        void Play(AnimationClip clip, float seconds)
        {
            if (!clip || !graph.IsValid()) return;
            if (action.IsValid())
            {
                graph.Disconnect(mixer, 1);
                graph.DestroyPlayable(action);
            }
            action = AnimationClipPlayable.Create(graph, clip);
            graph.Connect(action, 0, mixer, 1);
            duration = seconds;
            elapsed = 0;
            playing = clip;
            action.SetSpeed(0);
        }

        void BeginExit()
        {
            dying = true;
            exit = 0;
            if (!reduced) Play(fall, .56f);
        }

        void LateUpdate()
        {
            if (!unit || !stage || !owner) return;
            if (Orb)
            {
                dying = unit.IsDead;
                return;
            }
            if (unit.IsDead && !dying && !Queued && armContacts == 0) BeginExit();
            if (!shown) return;
            Animate(Time.deltaTime);
        }

        void Animate(float dt)
        {
            age += dt;
            if (hatching) Hatch(age);
            bool egg = Role is BossAlly.FireEgg or BossAlly.AshEgg;
            bool pillar = Role is BossAlly.Flame or BossAlly.Scale;
            bool flower = Role is BossAlly.Flower or BossAlly.Spines;
            float emerge = reduced ? 1 : hatching ? Ease(.129f, .51f, age)
                : egg ? Ease(0, .175f, age) : Ease(0, pillar ? .41f : .353f, age);
            float size = reduced ? 1 : hatching ? Ease(.118f, .446f, age)
                : egg ? Ease(0, .138f, age) : flower ? Ease(.011f, .41f, age)
                : Ease(0, .151f, age);
            if (dying)
            {
                exit += dt;
                size *= 1 - Mathf.SmoothStep(0, 1, reduced ? exit * 12 :
                    (exit - (fall ? .32f : .11f)) / (fall ? .22f : .29f));
                if (size <= .001f)
                {
                    shown = false;
                    if (accent) accent.intensity = 0;
                    if (graph.IsValid()) graph.Destroy();
                    body.gameObject.SetActive(false);
                    return;
                }
            }

            if (Role.IsArm())
            {
                DriftArm(dt, size);
                return;
            }
            bool casting = remaining > 0 && !dying;
            remaining = Mathf.Max(0, remaining - dt);
            recoil = Mathf.Max(0, recoil - dt);
            float lead = casting ? 1 - remaining / castLength : 0;
            float push = reduced ? 0 : Ease(.05f, .31f, lead) * (1 - Ease(.35f, .85f, lead));
            float stagger = reduced ? 0 : Mathf.Sin(Mathf.PI * recoil / .33f) * recoil / .33f;
            float heave = reduced ? 0 : Mathf.Sin(Mathf.PI * Mathf.InverseLerp(.17f, .35f, age));
            var shift = Vector3.zero;
            float incline = 0;
            float tilt = 0;
            if (!reduced)
            {
                if (egg)
                {
                    float impact = Mathf.InverseLerp(.176f, .42f, age);
                    shift.y += (1 - emerge) * .733f + .061f * Mathf.Sin(impact * Mathf.PI);
                    tilt += (1 - impact) * 9 * Mathf.Sin(age * 19);
                }
                else if (hatching)
                {
                    shift.y -= (1 - emerge) * .154f;
                    incline -= 5.7f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(age / .69f));
                }
                else if (pillar || flower)
                {
                    shift.y -= (1 - emerge) * (pillar ? 1.21f : .64f);
                    tilt += ((Slot == 1 ? -1 : 1) * (1 - emerge) * 8.3f) + .83f * Mathf.Sin(age * 2.63f);
                    if (flower) incline += 9 * push;
                }
                else
                {
                    shift.y -= (1 - emerge) * .94f;
                    incline += 13 * (1 - emerge) - 4 * heave;
                }
                if (dying && !fall)
                {
                    shift.y -= .46f * Ease(.052f, .41f, exit);
                    tilt += (Slot == 1 ? 24 : -24) * Ease(0, .37f, exit);
                }
                if (!hurt) tilt += (Slot == 1 ? -9 : 9) * stagger;
                shift.z -= .113f * stagger;
                if (Role == BossAlly.Ember) incline -= 5.8f * push;
            }
            body.localPosition = basePosition + shift;
            body.localRotation = baseRotation * Quaternion.Euler(incline, 0, tilt);
            body.localScale = baseScale * Mathf.Max(.0001f, size);
            if (accent)
            {
                float brightness = Role switch
                {
                    BossAlly.Ash or BossAlly.AshEgg => 2.1f, BossAlly.Thorn => 11.4f,
                    BossAlly.Flower => 4.58f, BossAlly.Spines => 5.77f,
                    BossAlly.Bud => 5.69f, BossAlly.Ember => 7.1f, _ => 6.6f
                };
                accent.intensity = size * (brightness + (reduced ? 0 : .57f * Mathf.Sin(age * 3 + Slot)
                    + push * 2.13f + heave * (Role == BossAlly.Ash ? .72f : 4.1f)));
            }
            if (graph.IsValid())
            {
                if (playing)
                {
                    elapsed += dt;
                    bool birth = playing == stage.HatchPose;
                    float v = Mathf.Clamp01(elapsed / duration);
                    float weight = birth ? 1 - Ease(.68f, .98f, v) :
                        Ease(0, .173f, v) * (dying ? 1 : 1 - Ease(.77f, 1, v));
                    float sample = v;
                    if (birth) sample = .146f + .846f * Ease(.09f, 1, v);
                    else if (playing == cast)
                    {
                        // The bud opens, the thorn hand extends and the little dragon breathes
                        // on different frames of their source clips.
                        float release = Role switch
                        {
                            BossAlly.Bud => .482f, BossAlly.Ember => .317f, BossAlly.Thorn => .463f,
                            BossAlly.Ash => .291f, _ => .36f
                        };
                        sample = v < .34f ? Mathf.Lerp(.14f, release, v / .34f)
                            : Mathf.Lerp(release, .827f, Mathf.InverseLerp(.34f, 1, v));
                    }
                    action.SetTime(sample * playing.length);
                    mixer.SetInputWeight(0, 1 - weight);
                    mixer.SetInputWeight(1, weight);
                    if (!dying && elapsed >= duration) playing = null;
                }
                graph.Evaluate(dt);
                // The idle and casting clips share a single stance. Let the feet
                // find it naturally after emerging, never at the peak of a flinch.
                if (pelvis && heelL && heelR && !reduced && !dying && emerge >= 1 && (!playing || playing == cast))
                {
                    if (!rooted)
                    {
                        footing = new BossBeat.Stance(pelvis, heelL, heelR, frontL, frontR);
                        rooted = true;
                    }
                    footing.Brace(1, frontL ? .78f : .26f, .29f);
                }
                else if (frontL && frontR && playing && !dying && hatching)
                {
                    float heels = Mathf.Min(frontL.position.y, frontR.position.y);
                    float offset = Mathf.Clamp(transform.position.y + .071f - heels, 0, .37f);
                    body.position += Vector3.up * (offset * emerge * Ease(0, .124f, elapsed));
                }
            }
            if (petals is { Length: > 0 })
            {
                bool open = Role != BossAlly.Flower || (demo && demo.Battle?.Turn > Arrived);
                bloom = Mathf.MoveTowards(bloom, open ? 1 : 0, reduced ? 1 : dt * 2.4f);
                for (int i = 0; i < petals.Length; i++)
                {
                    float unfurl = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(i % 3 * .071f, 1, bloom));
                    float flutter = reduced ? 0 : 2.6f * Mathf.Sin(i * 2.38f + age * 3.6f) + 13.7f * push * unfurl;
                    petals[i].localRotation = Quaternion.Euler(0, i * 360f / petals.Length, 0) *
                        Quaternion.Euler(12 + 57 * unfurl + (i % 2) * 6 + flutter, 0, 0);
                }
            }
            if (shell is { Length: > 0 } && !reduced)
            {
                float shake = ShellPulse;
                body.localRotation *= Quaternion.Euler(0, 0, Mathf.Sin(age * 28) * 3 * shake);
                for (int i = 0; i < shell.Length; i++)
                    shell[i].localPosition = shell[i].localRotation * Vector3.forward *
                        ((unit.CurrentHp < unit.MaxHp ? .027f : .008f) + shake * .012f + exit * .8f);
            }
        }

        void OnDestroy()
        {
            if (unit) unit.Health.Damaged -= React;
            if (graph.IsValid()) graph.Destroy();
        }
    }
}
