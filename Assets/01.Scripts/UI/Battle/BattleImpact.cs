using System;
using System.Collections.Generic;
using OZGL4.Monsters;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameLab.UI
{
    internal enum ImpactResult { Normal, Stagger, Kill, BossKill }
    internal enum ImpactContact { Default, Block, Breach, Resist, Hit, Heavy }
    internal enum ImpactPath { Slash, Thrust, Dive, Shot, Magic, Riposte }

    // 전투 판정이 끝난 뒤 실제 접촉 시점에만 호출한다. 피해량, 턴, 시간 배율에는 관여하지 않는다.
    internal sealed class BattleImpact : IDisposable
    {
        readonly UiRoot ui;
        readonly Camera camera;
        readonly PlayerBattlePresenter hero;
        readonly PlayerAnimation actor;
        readonly PlayerAttackMotion motion;
        readonly PlayerHitStop stop;
        readonly List<Transform> fallJoints = new(80);

        readonly BattleAura aura = new();
        bool Hidden() => !ui || ui.reduceMotion || ui.HasModal || ui.IsBlocked;

        readonly ContactDebris debris;
        readonly BattleFootsteps footsteps;
        readonly BattleAfterimage afterimages;
        struct Fall
        {
            public MonsterUnit target;
            public MonsterAppearance body;
            public string surface;
            public float touch;
            public bool heard, shield, grounded;
        }

        readonly List<Fall> falls = new(3);

        readonly PlayerStatus status;
        readonly CombatBurst[] bursts = new CombatBurst[5];
        readonly Dictionary<string, AudioClip> sounds = new();
        readonly ChaTierView stage;

        readonly MonsterSounds monsterSounds;
        int cursor, cut, crush, shot, hurt, blocks;
        Vector3 contact;
        int contactFrame = -1;

        internal BattleImpact(Transform owner, Camera view, UiRoot root, PlayerBattlePresenter player, ChaTierView stage)
        {
            ui = root;
            camera = view;
            hero = player;
            this.stage = stage;

            actor = hero.GetComponent<PlayerAnimation>();
            status = hero.GetComponent<PlayerStatus>();
            motion = hero.GetComponent<PlayerAttackMotion>();
            if (motion) motion.AttackImpacted += Remember;
            if (actor)
            {
                actor.BattleUi = ui;
                stop = hero.gameObject.AddComponent<PlayerHitStop>();
                stop.enabled = false;
            }
            if (stage)
            {
                stage.MotionUi = ui;
                stage.HideSignals = Hidden;
            }

            hero.Struck += Receive;

            // 보유 패키지는 선택 설치다. 공급사 참조는 로컬 변형 프리팹 안에만 둔다.
            var prefab = Resources.Load<CombatBurst>("CombatBurstFeel");
            if (!prefab) prefab = Resources.Load<CombatBurst>("CombatBurst");
            if (prefab)
            {
                var state = UnityEngine.Random.state;
                try
                {
                    for (int i = 0; i < bursts.Length; i++)
                        bursts[i] = UnityEngine.Object.Instantiate(prefab, owner);
                }
                finally { UnityEngine.Random.state = state; }
                debris = ContactDebris.Create(owner, camera, stage, prefab);
            }
            foreach (var clip in Resources.LoadAll<AudioClip>("CombatContacts"))
                sounds[clip.name] = clip;
            if (actor && camera)
            {
                if (!actor.Clockwork) footsteps = new BattleFootsteps(owner, camera, ui);
                afterimages = new BattleAfterimage();
            }
            monsterSounds = new MonsterSounds(this);
            if (stage) stage.Cued += PlayMonsterCue;
            HasWeaponAudio = Sound("Cut1") && Sound("Cut2") && Sound("Cut3") &&
                Sound("Crush1") && Sound("Crush2") && Sound("Bow1") && Sound("Bow2") &&
                Sound("Frost") && Sound("Shadow") && Sound("Arcane");
            RenderPipelineManager.beginCameraRendering += Kick;
            RenderPipelineManager.endCameraRendering += Restore;
        }

        LuciaContact lucia;

        static Color32 AdventurerTint(AttackStyle style, int id) => style switch
        {
            AttackStyle.Ranged => new Color32(255, 178, 68, 255),
            AttackStyle.Magic when id == 11003 => new Color32(191, 123, 255, 255),
            AttackStyle.Magic when id == 11005 => new Color32(255, 119, 48, 255),
            AttackStyle.Magic => new Color32(59, 221, 211, 255),
            _ => new Color32(255, 201, 106, 255)
        };

        internal void PrepareAttack(BagItem item)
        {
            if (!actor) return;
            var style = item.Data.AttackStyle;
            if (actor.Berserker && actor.Berserker.Effects) actor.Berserker.Effects.BindView(camera, ui);
            if (actor.Clockwork) actor.Clockwork.BindView(camera, ui);
            if (actor.Adventurer == 1 && motion && motion.CanTraceWeapon && camera && ui && !ui.reduceMotion)
            {
                var next = bursts[cursor % bursts.Length];
                if (next) next.Trace(actor, motion, ui, camera, style, AdventurerTint(style, item.Record.FamilyId));
            }
            if (!actor.Lucia) return;
            if (lucia == null && actor.Lucia.TryGetComponent<LuciaMagic>(out var magic))
                lucia = new LuciaContact(magic, bursts);
            if (style == AttackStyle.Magic) lucia?.PrepareOrb(ui.reduceMotion);
        }

        internal bool HasBurst => bursts[0];

        void Remember(Vector3 point)
        {
            contact = point;
            contactFrame = Time.frameCount;
        }

        void PlayMonsterCue(MonsterCue cue)
        {
            if (ui && !ui.HasModal && !ui.IsBlocked) monsterSounds.Accent(ui, cue, stage ? stage.IncomingAttacker : null);
        }

        public void Dispose()
        {
            if (stage)
            {
                if (stage.MotionUi == ui) stage.MotionUi = null;
                stage.HideSignals = null;
            }

            debris?.Dispose();
            footsteps?.Dispose();
            afterimages?.Release();
            falls.Clear();

            aura.Release();
            lucia?.Restore();
            lucia = null;
            if (stage) stage.Cued -= PlayMonsterCue;
            if (hero) hero.Struck -= Receive;
            if (motion) motion.AttackImpacted -= Remember;
            if (actor && actor.BattleUi == ui) actor.BattleUi = null;
            if (stop)
            {
                stop.enabled = false;
                UnityEngine.Object.Destroy(stop);
            }
            RenderPipelineManager.beginCameraRendering -= Kick;
            RenderPipelineManager.endCameraRendering -= Restore;
            Restore(default, camera);
            foreach (var burst in bursts)
                if (burst) UnityEngine.Object.Destroy(burst.gameObject);
        }

        internal PlayerCombo Combo => actor ? actor.Combo : null;
        internal AudioClip Sound(string name)
        {
            if (!sounds.TryGetValue(name, out var original) || !Combo) return original;
            var key = name switch
            {
                "Cut1" or "Cut2" or "Cut3" => "Cut",
                "Bow1" or "Bow2" => "Bow",
                "PlainCut1" or "PlainCut2" or "PlainCut3" => "PlainCut",
                "PlainBow1" or "PlainBow2" => "PlainBow",
                _ => name
            };
            return Combo.Voice(key, original);
        }
        internal bool HasWeaponAudio { get; }
        internal BerserkerActor Greatsword => actor ? actor.Berserker : null;
        internal BerserkerSounds Steel => Greatsword && Greatsword.Effects ? Greatsword.Effects.Sounds : null;
        internal bool Adventurer => actor && actor.Adventurer == 1;
        internal bool Succubus => actor && actor.Lucia;
        internal bool Clockwork => actor && actor.Clockwork && actor.Clockwork.HasSound;
        internal bool AssassinSound => actor && actor.Assassin && actor.Assassin.HasSound;

        // 전용 음원이 빠진 설치에서도 기존 무기와 접촉음을 쓴다.
        internal AudioClip Plain(string key, AudioClip fallback)
        {
            var clip = Sound(key);
            return clip ? clip : fallback;
        }

        internal readonly struct Target
        {
            internal readonly MonsterUnit unit;
            internal readonly bool direct, killed, stagger, resisted, absorbed;
            internal Target(MonsterUnit unit, bool direct, bool killed, bool stagger, bool resisted = false, bool absorbed = false)
            {
                this.unit = unit;
                this.direct = direct;
                this.killed = killed;
                this.stagger = stagger;
                this.resisted = resisted || absorbed;
                this.absorbed = absorbed;
            }
        }

        static string Surface(MonsterUnit unit)
        {
            // 베른은 중간 보스 등급을 쓰지만 본체와 네 무기 모두 철제다.
            if (unit.TryGetComponent<KnightVeil>(out _) || unit.TryGetComponent<BernKnight>(out _) ||
                unit.TryGetComponent<BernRelic>(out _)) return "Metal";
            if (unit.Grade == MonsterGrade.MidBoss) return "Bark";
            if (unit.Grade == MonsterGrade.FinalBoss ||
                unit.TryGetComponent<MonsterSpeedProfile>(out var model) && model.dragonVfx) return "Scales";
            return null;
        }

        internal static bool IsHeavyWeapon(int id) => id is 11007 or 11010 or 11013 or 11015 or 11016 or Gauntlet.Id;

        internal void Strike(BagItem item, Target[] targets)
        {
            if (!hero || !ui || ui.HasModal || ui.IsBlocked) return;
            int id = item.Record.FamilyId;
            bool arrow = item.Data.AttackStyle == AttackStyle.Ranged;
            bool magic = item.Data.AttackStyle == AttackStyle.Magic;
            var path = magic ? ImpactPath.Magic : arrow ? ImpactPath.Shot : ImpactPath.Slash;
            if (!magic && !arrow && actor && actor.Lucia && actor.Lucia.TryGetComponent<Animator>(out var rig))
            {
                var state = rig.GetCurrentAnimatorStateInfo(0);
                if (state.IsName("Base Layer.AttackDive")) path = ImpactPath.Dive;
                else if (state.IsName("Base Layer.Attack")) path = ImpactPath.Thrust;
            }
            // 광전사의 근접 동작과 정지 시간, 반동, 타격음은 무기와 관계없이 F3를 따른다.
            bool slam = Greatsword && !arrow && !magic;
            bool heavy = slam || IsHeavyWeapon(id);
            if (slam) path = ImpactPath.Dive;
            bool dive = path == ImpactPath.Dive;
            // 12/25 전찬우 · 실제로 맞은 대상과 근접 무기만 정지한다. AI 검토 시 사용자에게 적용 범위 공유
            float hold = arrow ? 1f / 60 : magic ? .025f : slam ? 4f / 60f : dive || heavy ? .05f : 1f / 30;
            bool holdWeapon = false;
            float weaponHold = hold;
            ImpactResult outcome = ImpactResult.Normal;
            // 광역기는 타격음을 대표하는 대상 한 곳에서만 착지 불꽃이나 혈흔을 남긴다.
            Target focus = default;
            foreach (var hit in targets)
                if (hit.unit && (hit.direct || !focus.unit || !focus.direct && focus.killed && !hit.killed))
                    focus = hit;

            string material = null;
            bool materialOnly = false;
            foreach (var hit in targets)
            {
                if (!hit.unit) continue;
                var unit = hit.unit;
                var role = unit.TryGetComponent<BossCompanion>(out var companion) ? companion.Role : BossAlly.None;
                // A shield or a prop has a contact sound, but no creature pain voice.
                bool prop = role is BossAlly.Flower or BossAlly.Spines or BossAlly.Flame or BossAlly.Scale
                    or BossAlly.FireEgg or BossAlly.AshEgg or BossAlly.Fireball || role.IsArm();
                string surface = hit.absorbed ? "Metal" : role switch
                {
                    BossAlly.Flower or BossAlly.Spines or BossAlly.Thorn or BossAlly.Shell or BossAlly.Bud => "Bark",
                    BossAlly.Flame or BossAlly.Scale => "Metal",
                    BossAlly.FireEgg or BossAlly.AshEgg or BossAlly.Ember or BossAlly.Ash => "Scales",
                    BossAlly.Fireball => null,
                    _ => Surface(unit)
                };
                if (unit == focus.unit)
                {
                    material = surface;
                    materialOnly = hit.absorbed || prop;
                }
                bool boss = unit.Grade is MonsterGrade.MidBoss or MonsterGrade.FinalBoss;
                var result = hit.killed ? boss ? ImpactResult.BossKill : ImpactResult.Kill :
                    hit.stagger && !unit.IsDead ? ImpactResult.Stagger : ImpactResult.Normal;
                if (result == ImpactResult.Kill && unit.TryGetComponent<MonsterAppearance>(out var victim))
                {
                    var dying = victim.isActiveAndEnabled ? victim : victim.DefeatVisual;
                    if (dying && dying.Dying)
                        falls.Add(new Fall
                        {
                            target = unit, body = dying, surface = surface,
                            // 어인은 등이, 기사는 갑옷이, 청룡은 몸통이 먼저 닿는다.
                            touch = surface == "Metal" ? 1.033f : surface == "Scales" ? 1.30f : 1.333f
                        });
                }

                if ((int)result > (int)outcome) outcome = result;
                Vector3 from = hero.transform.position;
                Vector3 center = unit.HitPoint(unit.transform.position);
                if (center.y - from.y < .4f) center.y = from.y + .9f;
                Vector3 forward = Vector3.ProjectOnPlane(unit.transform.position - from, Vector3.up).normalized;
                var point = center - forward * .3f;
                bool landed = hit.direct && contactFrame == Time.frameCount;
                if (!ui.reduceMotion)
                {
                    if (unit.TryGetComponent<MonsterAppearance>(out var model))
                    {
                        if (result != ImpactResult.Normal)
                            model.AccentContact(result == ImpactResult.Stagger, boss);
                        else if (!unit.IsDead)
                            model.HoldReaction(hit.direct ? hold : hold * .65f);
                    }
                    if (landed && !arrow && !magic)
                    {
                        holdWeapon = true;
                        weaponHold = result switch
                        {
                            ImpactResult.Stagger => hold + .017f,
                            ImpactResult.Kill => hold + .033f,
                            ImpactResult.BossKill => .088f,
                            _ => hold
                        };
                    }
                }
                if (landed)
                {
                    point = contact;
                    // 루시아의 내려찍기 전용 광원은 칼날이 지나가는 높이에 있다. 피해 좌표는 바꾸지 않는다.
                    if (dive && actor.Lucia && actor.Lucia.TryGetComponent<LuciaMagic>(out var fx))
                        point.y -= .21f * Mathf.Clamp(fx.weaponScale, .72f, 1.28f);
                }
                bool adventurer = actor && actor.Adventurer == 1;
                Color tint = adventurer ? AdventurerTint(item.Data.AttackStyle, id) :
                    actor && actor.Clockwork ? (arrow ? new Color32(144, 219, 255, 255) : new Color32(255, 200, 114, 255)) :
                    actor && actor.Spellblade ? new Color32(91, 179, 255, 255) :
                    actor && actor.Berserker ? new Color32(255, 131, 49, 255) :
                    actor && actor.Lucia ? new Color32(188, 81, 255, 255) :
                    actor && actor.Assassin ? (magic ? new Color32(255, 100, 58, 255) : new Color32(81, 235, 184, 255)) :
                    id == 11003 ? new Color32(200, 114, 255, 255) :
                    magic && id != 11005 ? new Color32(100, 207, 255, 255) :
                    surface == "Metal" ? new Color32(255, 207, 104, 255) : new Color32(255, 135, 43, 255);
                float strength = result == ImpactResult.Stagger ? 1.43f : hit.killed ? 1.3f : heavy ? 1.23f : dive ? 1.11f : arrow ? .77f : .96f;
                if (!hit.direct && targets.Length > 1) strength *= .79f;
                Vector3 direction = dive ? (forward * .38f - Vector3.up).normalized :
                    Greatsword && !arrow && !magic ? (forward - Vector3.up * .82f).normalized : forward;
                // 루시아의 연쇄 공격에도 공통 폭발을 덧붙이지 않는다.
                bool authored = adventurer || actor && (actor.Lucia || (landed && (actor.Spellblade || actor.Berserker || actor.Clockwork || actor.Assassin)));
                var feel = result != ImpactResult.Normal || !hit.direct ? ImpactContact.Default :
                    hit.resisted ? ImpactContact.Resist : heavy ? ImpactContact.Heavy : ImpactContact.Hit;
                Burst(point, direction, from.y, tint, strength, actor ? actor.Adventurer : 0, path, authored, result, feel);
                if (!ui.reduceMotion && !hit.absorbed && role != BossAlly.Fireball)
                    debris?.Emit(unit, surface, point, unit == focus.unit, heavy || dive, result,
                        actor ? actor.Adventurer : 0, tint);
            }

            if (holdWeapon && actor && actor.Clockwork) actor.Clockwork.Hold(weaponHold);
            if (holdWeapon && actor && actor.Assassin) actor.Assassin.Hold(weaponHold);
            else if (holdWeapon && stop && actor) stop.Begin(actor.VisualAnimator, ui, weaponHold, false);

            // 한 단계에서 여러 적을 맞혀도 본체와 잔향은 한 번씩만 낸다.
            var steel = Steel;
            bool berserker = steel?.Ready == true && id != Gauntlet.Id;
            if (focus.absorbed)
                monsterSounds.ShieldHit(ui, Sound("Metal"), magic, id == Gauntlet.Id);
            if (!HasWeaponAudio && !Clockwork && !berserker && !AssassinSound) return;
            string key = arrow && !Greatsword ? (shot++ % 2 == 0 ? "Bow1" : "Bow2") :
                magic ? id == 11003 ? "Shadow" : id == 11005 ? "Arcane" : "Frost" :
                heavy ? (crush++ % 2 == 0 ? "Crush1" : "Crush2") :
                (cut++ % 3) switch { 0 => "Cut1", 1 => "Cut2", _ => "Cut3" };
            float gain = id == Gauntlet.Id ? .33f : heavy ? 1.17f : magic ? .71f : 1;
            // 그로기는 짧게 깨지는 소리, 처치는 같은 무기 뒤에 낮게 남는 울림으로 구분한다.
            bool stagger = outcome == ImpactResult.Stagger;
            var accentHit = stagger ? Sound("Stagger") : outcome != ImpactResult.Normal ? Sound("Quake") : null;
            // 강타와 경직음에는 같은 충돌 샘플이 들어 있다.
            if (accentHit && heavy && stagger)
            {
                key = "Stagger";
                accentHit = null;
            }
            // 무기 본체에 캐릭터별 잔향을 얹되, 다중 타격에도 한 번만 재생한다.
            var set = materialOnly ? null : monsterSounds.For(focus.unit, material);
            bool scales = material == "Scales";
            if (actor && id != Gauntlet.Id && (actor.Spellblade || actor.Lucia))
            {
                bool ice = actor.Spellblade;
                var tail = Sound(ice ? magic ? "IceBloom" : "SilverEdge" : magic || dive ? "Eclipse" : "Nightfall");
                // IceBloom과 Frost가 공유하는 음원을 한 번만 쓴다. 마검사의 전기음은 전용 연출에서 맡는다.
                if (tail && ice && key == "Frost")
                {
                    key = "IceBloom";
                    gain = 1f;
                }
                else if (tail)
                {
                    gain *= magic ? ice ? .84f : .76f : .87f;
                    float accent = magic ? ice ? .66f : .79f : ice ? .54f : dive ? .59f : .68f;
                    float blend = set != null ? (magic ? .59f : .72f) :
                        material == null ? 1f : scales && !magic ? .65f : .76f;
                    ui.PlayAccent(tail, accent * blend);
                }
            }
            float body = set != null ? (magic ? .72f : .84f) :
                material == null ? 1 : scales ? magic ? .56f : .59f : .72f;
            var impact = Sound(key);
            if (Clockwork && id != Gauntlet.Id && actor.Clockwork.Contact(arrow, magic) is { } own)
            {
                impact = own;
                gain = magic ? .91f : arrow ? .99f : 1.04f;
                if (stagger && heavy) accentHit = Sound("Stagger");
            }
            else if (AssassinSound && id != Gauntlet.Id)
            {
                impact = actor.Assassin.Contact(arrow, magic);
                gain = magic ? .90f : arrow ? .95f : 1.02f;
                if (stagger && heavy) accentHit = Sound("Stagger");
            }
            else if (berserker)
            {
                impact = steel.Contact(arrow, magic, heavy);
                if (Combo) impact = Combo.Voice(magic ? "Fault" : arrow ? "Sever" : "Anvil", impact);
                gain = magic ? 1.08f : arrow ? .985f : heavy ? 1.17f : 1.08f;
                if (stagger && heavy) accentHit = Sound("Stagger");
            }
            else if (Adventurer && id != Gauntlet.Id)
            {
                // 모험가는 몬스터 재질음 위에 짧은 접촉음만 남긴다.
                var original = impact;
                impact = Plain(arrow ? key == "Bow1" ? "PlainBow1" : "PlainBow2" :
                    magic ? "PlainWand" : heavy ? key == "Crush2" ? "PlainCrush2" : "PlainCrush1" :
                    key == "Cut1" ? "PlainCut1" : key == "Cut2" ? "PlainCut2" : "PlainCut3", original);
                if (impact != original)
                {
                    gain = arrow ? 1.13f : magic ? .91f : heavy ? 1.02f : 1f;
                    if (stagger && heavy) accentHit = Sound("Stagger");
                }
            }
            bool mailBreak = !materialOnly && stagger && focus.stagger && material == "Metal" && Sound("KnightStagger");
            if (mailBreak)
            {
                if (accentHit) accentHit = Sound("KnightStagger");
                else { impact = Sound("KnightStagger"); gain *= 1.45f; }
            }
            ui.PlayAccent(impact, gain * body * WeaponAudio.ImpactBlend(id));
            if (set != null)
                monsterSounds.Play(ui, set, focus, magic, arrow, heavy || dive, id == Gauntlet.Id);
            else if (!focus.absorbed && material != null)
            {
                // 비늘이 잘게 갈라지는 뒷소리가 주문의 낮은 울림에 묻히지 않게 한다.
                float surfaceGain = scales ? magic ? .67f : .91f : magic ? .31f : .76f;
                ui.PlayAccent(Sound(material), surfaceGain);
            }
            if (accentHit)
            {
                float level = stagger ? .93f : outcome == ImpactResult.BossKill ? .61f : magic ? .32f : .39f;
                if (mailBreak) level *= 1.68f;
                else if (Adventurer) level *= stagger ? .53f : .44f;
                ui.PlayAccent(accentHit, level * (set != null ? .82f : 1f));
            }
        }

        // 막는 소리와 휘두르는 소리는 앞에서 끝낸다. 반격 판정 한 번에 한 명의 타격음만 재생한다.
        internal void Riposte(MonsterUnit enemy, int damage)
        {
            if (!hero || !ui || !enemy || !actor || !actor.Assassin || ui.HasModal || ui.IsBlocked) return;
            var surface = Surface(enemy);
            var set = monsterSounds.For(enemy, surface);
            var knife = AssassinSound ? actor.Assassin.Contact(false, false) : Sound("Cut1");
            ui.PlayAccent(knife, damage > 0 ? .84f : .57f);
            if (set != null)
            {
                if (damage > 0)
                    monsterSounds.Play(ui, set, new Target(enemy, true, false, false), false, false, false, true);
                else set.Contact(ui, .32f);
            }
            else if (surface != null) ui.PlayAccent(Sound(surface), .51f);

            if (ui.reduceMotion) return;
            actor.Assassin.Hold(.027f);
            var point = enemy.TryGetComponent<MonsterAppearance>(out var model) && model.HoldingRiposte
                ? model.RipostePoint : enemy.HitPoint(enemy.transform.position + Vector3.up);
            var forward = Vector3.ProjectOnPlane(point - hero.transform.position, Vector3.up).normalized;
            Burst(point, forward, enemy.transform.position.y, new Color32(58, 235, 178, 255), damage > 0 ? .79f : .6f,
                actor.Adventurer, ImpactPath.Riposte, authored: true);
        }

        void Receive(MonsterUnit enemy, int blocked, int damage)
        {
            if (!hero || !ui || damage + blocked <= 0) return;
            // 광선은 첫 타와 마지막 타격, 중간 몇 박자에만 강한 피격음을 낸다.
            if (stage && stage.PatternBeat is { EclipseHits: > 0 } ray &&
                ray.DropsLanded != ray.EclipseHits && ray.Part % 6 != 0) return;
            Vector3 from = hero.transform.position;
            Vector3 forward = enemy ? Vector3.ProjectOnPlane(enemy.transform.position - from, Vector3.up).normalized : hero.transform.forward;
            bool guard = blocked > 0, full = damage == 0;
            bool heavy = enemy && (enemy.Grade is MonsterGrade.MidBoss or MonsterGrade.FinalBoss ||
                                   enemy.ResolvedAction == MonsterActionKey.HeavyAttack);
            var stance = Adventurer ? actor.Guard : null;
            float pause = full ? 1f / 60 : heavy ? 1f / 30 : .025f;
            if (stage && stage.BernContact is { } stroke)
            {
                heavy = stroke.blow is BernBlow.Charge or BernBlow.Bash or BernBlow.Cleave or BernBlow.Plunge;
                if (!full)
                {
                    pause = stroke.blow switch
                    {
                        BernBlow.Cleave or BernBlow.Plunge => .063f,
                        BernBlow.Charge or BernBlow.Bash => .046f,
                        BernBlow.Cut => .023f,
                        BernBlow.Thrust or BernBlow.Spear => .026f,
                        _ => .033f
                    };
                }
            }
            if (actor && actor.Clockwork) actor.Clockwork.Hold(ui.reduceMotion ? 0 : pause);
            if (actor && actor.Assassin) actor.Assassin.Hold(ui.reduceMotion ? 0 : pause);
            else if (stance && stance.enabled) stance.Accent(forward, heavy, ui.reduceMotion ? 0 : pause);
            else if (stop && actor) stop.Begin(actor.VisualAnimator, ui, pause, true);
            Vector3 point = from + Vector3.up * .99f + forward * (guard ? .57f : .18f);
            var tint = !full ? new Color32(255, 119, 50, 255) :
                Greatsword ? new Color32(255, 191, 107, 255) :
                actor && actor.Lucia ? new Color32(222, 131, 255, 255) : new Color32(118, 215, 255, 255);
            if (Adventurer)
            {
                if (stance && stance.HasGuard) point = stance.Surface;
                tint = full ? new Color32(255, 219, 164, 255) : new Color32(255, 151, 75, 255);
            }
            if (guard && actor && actor.Clockwork) point = actor.Clockwork.ShieldPoint;
            bool deflect = actor && actor.Assassin && guard && full;
            if (deflect) tint = new Color32(90, 244, 198, 255);
            else if (full && Clockwork) tint = new Color32(108, 235, 255, 255);
            Burst(point, guard ? forward : -forward, from.y, tint, heavy ? 1.32f : guard ? 1.04f : .87f,
                authored: deflect || Adventurer || Clockwork || guard && Greatsword,
                contact: guard ? full ? ImpactContact.Block : ImpactContact.Breach : ImpactContact.Default);
            if (Clockwork) return;

            string key = guard ? full ? "Parry" : "Break" : hurt++ % 2 == 0 ? "Hurt1" : "Hurt2";
            var clip = AssassinSound ? actor.Assassin.Received(key) : Sound(key);
            if (!guard && actor && !AssassinSound)
            {
                string prefix = actor.Spellblade ? "Silver" : actor.Berserker ? "Great" : null;
                if (prefix != null && Sound(prefix + key) is { } dressed) clip = dressed;
            }
            float hitLevel = .98f;
            if (!guard && (Greatsword || Succubus))
            {
                var contact = Sound((Succubus ? "RoseStrike" : "GreatLeather") + (key == "Hurt1" ? "1" : "2"));
                if (contact) { clip = contact; hitLevel = 2.04f; }
            }
            if (Adventurer)
            {
                var local = guard ? full ? ((blocks++ & 1) == 0 ? "PlainBlock1" : "PlainBlock2") :
                    "PlainBreak" : key == "Hurt1" ? "PlainHurt1" : "PlainHurt2";
                clip = Plain(local, clip);
            }
            // 마검사는 방어 동작에서 이미 steel 또는 buckler를 한 번 재생한다.
            bool shield = guard && actor && actor.Spellblade;
            if (!clip && !shield && ui.style && ui.style.sounds && ui.style.sounds.items is { } normal)
                clip = full ? normal.steel : guard ? normal.buckler : normal.heavyHit;
            if (deflect && Sound("Metal") is { } ring &&
                Sound((blocks++ & 1) == 0 ? "PlainBlock1" : "PlainBlock2") is { } stopSound)
            {
                ui.PlayAccent(stopSound, .30f);
                ui.PlayAccent(ring, .49f);
            }
            else if (clip) ui.PlayAccent(clip, deflect ? .61f :
                shield ? .64f : Adventurer ? guard ? .97f : .85f : hitLevel);
            // 베른의 강타에는 이미 무기마다 다른 충격음이 들어 있다.
            if (!Adventurer && heavy && enemy.Grade == MonsterGrade.MidBoss && (!stage || !stage.BernContact.HasValue))
                ui.PlayAccent(Sound("Quake"), .74f);
        }

        // 첫 충격을 두 프레임가량 유지하고 한 번만 되받는다. 시간은 초 단위다.
        static AnimationCurve Pulse(float start, float peak, float shoulder, float rebound, float back, float end) => new(
            new Keyframe(0, start), new Keyframe(peak, 1f),
            new Keyframe(shoulder, .88f, -14f, -14f),
            new Keyframe(rebound, -back), new Keyframe(end, 0));

        static readonly AnimationCurve slash = Pulse(.88f, .014f, .034f, .090f, .20f, .174f);
        static readonly AnimationCurve thrust = Pulse(.94f, .011f, .030f, .077f, .18f, .148f);
        static readonly AnimationCurve shotKick = Pulse(.97f, .006f, .017f, .053f, .13f, .105f);
        static readonly AnimationCurve spell = Pulse(.66f, .023f, .045f, .114f, .14f, .203f);
        static readonly AnimationCurve weight = Pulse(.85f, .017f, .041f, .106f, .21f, .211f);

        int shakeFrame = -1;
        float started, strength;
        AnimationCurve pulse;
        Vector3 impulse, rest;
        bool shifted;

        void Burst(Vector3 point, Vector3 direction, float floor, Color tint, float amount,
            int adventurer = 0, ImpactPath path = ImpactPath.Slash, bool authored = false,
            ImpactResult result = ImpactResult.Normal, ImpactContact contact = ImpactContact.Default)
        {
            if (ui.reduceMotion || ui.HasModal || ui.IsBlocked) return;
            var burst = bursts[cursor++ % bursts.Length];
            // 받는 충격의 불티만 줄인다. 카메라 반동에는 원래 세기를 전달한다.
            float sparkSize = adventurer == 0 && authored ? amount * .62f : amount;
            if (burst) burst.Strike(point, direction, floor, tint, sparkSize, camera, adventurer, path, authored, cursor, result, contact);

            // 광역 공격이나 바로 이어지는 잔타는 가장 강한 한 번만 남긴다.
            if (!ui.ScreenShake || !camera || pulse != null && Time.time - started < .05f && amount <= strength) return;

            var tr = camera.transform;
            float depth = camera.orthographic ? 1f : Vector3.Dot(point - tr.position, tr.forward);
            if (depth <= 0f) return;

            bool receiving = adventurer == 0;
            bool heavy = amount >= 1.2f || path == ImpactPath.Dive;
            Vector3 axis = Vector3.ProjectOnPlane(direction, tr.forward).normalized;
            if (!receiving && path == ImpactPath.Slash && actor && actor.Spellblade)
            {
                // 회전 베기는 칼끝이 적의 앞면을 가로지른다.
                axis = Vector3.ProjectOnPlane(Vector3.Cross(Vector3.up, direction) + direction * .64f, tr.forward).normalized;
            }
            else if (path == ImpactPath.Magic)
                axis = (axis * .4f + tr.up).normalized;

            // FHD에서 보이는 이동량을 기준으로 거리와 시야각을 보정한다.
            float size;
            (pulse, size) = (receiving, heavy, path) switch
            {
                (true, _, _) when contact == ImpactContact.Block => (shotKick, 4.1f),
                (true, true, _) => (weight, 5.6f),
                (true, _, _) => (thrust, 4.8f),
                (_, _, _) when contact == ImpactContact.Resist => (thrust, 7.7f),
                (_, _, ImpactPath.Riposte) => (thrust, 7.5f),
                (_, _, ImpactPath.Shot) => (shotKick, 7f),
                (_, _, ImpactPath.Magic) => (spell, 8.65f),
                (_, true, _) => (weight, 11.2f),
                (_, _, ImpactPath.Thrust) => (thrust, 10.1f),
                _ => (slash, 11.6f)
            };
            if (contact == ImpactContact.Breach)
            {
                axis = -axis;
                pulse = weight;
                size = 5.6f;
            }
            if (receiving && stage && contact != ImpactContact.Block && stage.BernContact is { } stroke)
            {
                // 방패로 완전히 막으면 공용 방어 반동을 쓴다. 갑옷을 맞혔을 때만 공격 방향을 따른다.
                var travel = Vector3.ProjectOnPlane(stroke.direction, tr.forward);
                if (travel.sqrMagnitude > .0001f) axis = travel.normalized;
                (pulse, size, axis) = stroke.blow switch
                {
                    BernBlow.Cut or BernBlow.ReturnCut or BernBlow.ThinBlade =>
                        (slash, stroke.blow == BernBlow.Cut ? 4.4f : 5.2f, axis),
                    BernBlow.Thrust or BernBlow.Spear => (thrust, 5.85f, axis),
                    BernBlow.Charge or BernBlow.Bash => (weight, 6.4f, (axis - tr.up * .16f).normalized),
                    BernBlow.Cleave or BernBlow.Plunge => (weight, 7.8f, (axis * .22f - tr.up).normalized),
                    BernBlow.Rumble => (thrust, 5.8f, (axis + tr.up * .32f).normalized),
                    BernBlow.Ignition or BernBlow.Flare => (spell, 6.2f, (axis * .55f + tr.up).normalized),
                    _ => (pulse, size, axis)
                };
                if (stroke.summoned && stroke.blow != BernBlow.Plunge) size *= .85f;
            }
            float pixels = Mathf.Min(size * amount, 14f);
            impulse = axis * (pixels * depth / (540f * camera.projectionMatrix.m11));
            shakeFrame = Time.frameCount;
            started = Time.time;
            strength = amount;
        }

        // 한 적이 쓰러지는 동안 다음 공격이 시작될 수 있다. 실제 사망 자세를 한 번만 확인한다.
        void PresentFalls()
        {
            bool visible = ui && !ui.HasModal && !ui.IsBlocked;
            for (int i = falls.Count - 1; i >= 0; --i)
            {
                var fall = falls[i];
                var body = fall.body;
                if (!body || !body.isActiveAndEnabled || !body.Dying)
                {
                    falls.RemoveAt(i);
                    continue;
                }
                float time = body.FallTime;
                if (fall.grounded)
                {
                    // 방패가 몸보다 뒤에 뒤집혀 닿는다. 빠른 재생에서는 한 번으로 끝낸다.
                    if (time < fall.touch + .26f) continue;
                    if (visible && Time.timeScale < 1.75f) monsterSounds.SettleShield(ui);
                    falls.RemoveAt(i);
                    continue;
                }
                if (!fall.heard && time >= fall.touch - .034f * Mathf.Min(3, Time.timeScale))
                {
                    fall.shield = visible && monsterSounds.Land(ui, fall.surface);
                    fall.heard = true;
                    falls[i] = fall;
                }
                if (time < fall.touch) continue;
                if (visible && !ui.reduceMotion && debris != null && body.Model && fall.target)
                {
                    string name = fall.surface switch
                    {
                        "Metal" => "spine",
                        "Scales" => "YoungDragonSpine3",
                        _ => "Spine1"
                    };
                    body.Model.GetComponentsInChildren(true, fallJoints);
                    foreach (var joint in fallJoints)
                        if (joint.name == name)
                        {
                            debris.Emit(fall.target, fall.surface, joint.position, false, false,
                                ImpactResult.Normal, 0, Color.white, true);
                            break;
                        }
                    fallJoints.Clear();
                }
                if (fall.shield)
                {
                    fall.grounded = true;
                    falls[i] = fall;
                    continue;
                }
                falls.RemoveAt(i);
            }
        }

        // 3D 장면을 그릴 때만 카메라를 밀고 즉시 복원한다. 조준과 명패 기준점은 움직이지 않는다.
        void Kick(ScriptableRenderContext context, Camera view)
        {
            if (!camera || view != camera || shifted) return;
            if (falls.Count > 0) PresentFalls();
            footsteps?.Draw(actor);
            afterimages?.Draw(view, actor, actor && actor.isActiveAndEnabled && status && !status.IsDead && !Hidden());

            debris?.Draw(ui && !ui.reduceMotion && !ui.IsBlocked && !ui.HasModal);
            if (actor && actor.isActiveAndEnabled && status && !status.IsDead && ui)
                aura.Draw(view, actor.VisualAnimator, actor.Adventurer, motion && motion.IsAttacking, ui.reduceMotion);
            if (pulse == null) return;
            float age = Time.time - started;
            if (!ui || !ui.ScreenShake || ui.reduceMotion || ui.IsBlocked || ui.HasModal || age >= pulse[pulse.length - 1].time)
            {
                pulse = null;
                return;
            }
            var tr = view.transform;
            rest = tr.position;
            tr.position -= impulse * pulse.Evaluate(age);
            shifted = true;
        }

        void Restore(ScriptableRenderContext context, Camera view)
        {
            if (view == camera) afterimages?.Capture();
            if (!shifted || view != camera) return;
            if (view) view.transform.position = rest;
            shifted = false;
        }
    }
}
