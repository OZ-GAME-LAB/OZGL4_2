using System;
using System.Collections.Generic;
using OZGL4.Monsters;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameLab.UI
{
    internal enum ImpactPath { Slash, Thrust, Dive, Shot, Magic }

    // 전투 판정이 끝난 뒤 실제 접촉 시점에만 호출한다. 피해량, 턴, 시간 배율에는 관여하지 않는다.
    internal sealed class BattleImpact : IDisposable
    {
        readonly UiRoot ui;
        readonly Camera camera;
        readonly PlayerBattlePresenter hero;
        readonly PlayerAnimation actor;
        readonly PlayerAttackMotion motion;
        readonly PlayerHitStop stop;
        readonly CombatBurst[] bursts = new CombatBurst[5];
        readonly Dictionary<string, AudioClip> sounds = new();
        readonly MonsterSounds monsterSounds;
        int cursor, cut, crush, shot, hurt;
        Vector3 contact;
        int contactFrame = -1;

        internal BattleImpact(Transform owner, Camera view, UiRoot root, PlayerBattlePresenter player)
        {
            ui = root;
            camera = view;
            hero = player;
            actor = hero.GetComponent<PlayerAnimation>();
            motion = hero.GetComponent<PlayerAttackMotion>();
            if (motion) motion.AttackImpacted += Remember;
            if (actor)
            {
                stop = hero.gameObject.AddComponent<PlayerHitStop>();
                stop.enabled = false;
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
            }
            foreach (var clip in Resources.LoadAll<AudioClip>("CombatContacts"))
                sounds[clip.name] = clip;
            monsterSounds = new MonsterSounds(this);
            HasWeaponAudio = Sound("Cut1") && Sound("Cut2") && Sound("Cut3") &&
                Sound("Crush1") && Sound("Crush2") && Sound("Bow1") && Sound("Bow2") &&
                Sound("Frost") && Sound("Shadow") && Sound("Arcane");
            RenderPipelineManager.beginCameraRendering += Kick;
            RenderPipelineManager.endCameraRendering += Restore;
        }

        LuciaContact lucia;

        internal void PrepareAttack(AttackStyle style)
        {
            if (!actor || !actor.Lucia) return;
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

        public void Dispose()
        {
            lucia?.Restore();
            lucia = null;
            if (hero) hero.Struck -= Receive;
            if (motion) motion.AttackImpacted -= Remember;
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

        internal AudioClip Sound(string name) => sounds.TryGetValue(name, out var value) ? value : null;
        internal bool HasWeaponAudio { get; }

        internal readonly struct Target
        {
            internal readonly MonsterUnit unit;
            internal readonly bool direct, killed, stagger;
            internal Target(MonsterUnit unit, bool direct, bool killed, bool stagger)
            {
                this.unit = unit;
                this.direct = direct;
                this.killed = killed;
                this.stagger = stagger;
            }
        }

        static string Surface(MonsterUnit unit)
        {
            if (unit.TryGetComponent<KnightVeil>(out _)) return "Metal";
            if (unit.Grade == MonsterGrade.MidBoss) return "Bark";
            if (unit.Grade == MonsterGrade.FinalBoss ||
                unit.TryGetComponent<MonsterSpeedProfile>(out var model) && model.dragonVfx) return "Scales";
            return null;
        }

        internal void Strike(BagItem item, Target[] targets)
        {
            if (!hero || !ui || ui.HasModal || ui.IsBlocked) return;
            int id = item.Record.id;
            bool heavy = id is 11007 or 11010 or 11013 or 11015 or 11016 or Gauntlet.Id;
            bool arrow = item.Data.AttackStyle == AttackStyle.Ranged;
            bool magic = item.Data.AttackStyle == AttackStyle.Magic;
            var path = magic ? ImpactPath.Magic : arrow ? ImpactPath.Shot : ImpactPath.Slash;
            if (!magic && !arrow && actor && actor.Lucia && actor.Lucia.TryGetComponent<Animator>(out var rig))
            {
                var state = rig.GetCurrentAnimatorStateInfo(0);
                if (state.IsName("Base Layer.AttackDive")) path = ImpactPath.Dive;
                else if (state.IsName("Base Layer.Attack")) path = ImpactPath.Thrust;
            }
            bool dive = path == ImpactPath.Dive;
            // 12/25 전찬우 · 실제로 맞은 대상과 근접 무기만 정지한다. AI 검토 시 사용자에게 적용 범위 공유
            float hold = arrow ? 1f / 60 : magic ? .025f : dive || heavy ? .05f : 1f / 30;
            bool holdWeapon = false;
            bool finisher = false, stagger = false;
            Target focus = default;
            string material = null;
            foreach (var hit in targets)
            {
                if (!hit.unit) continue;
                var unit = hit.unit;
                string surface = Surface(unit);
                if (hit.direct || !focus.unit || !focus.direct && focus.killed && !hit.killed)
                {
                    focus = hit;
                    material = surface;
                }
                finisher |= hit.killed;
                stagger |= hit.stagger;
                Vector3 from = hero.transform.position;
                Vector3 center = unit.HitPoint(unit.transform.position);
                if (center.y - from.y < .4f) center.y = from.y + .9f;
                Vector3 forward = Vector3.ProjectOnPlane(unit.transform.position - from, Vector3.up).normalized;
                var point = center - forward * .3f;
                bool landed = hit.direct && contactFrame == Time.frameCount;
                if (!ui.reduceMotion)
                {
                    if (!hit.killed && !hit.stagger && unit.TryGetComponent<MonsterAppearance>(out var model))
                        model.HoldReaction(hit.direct ? hold : hold * .65f);
                    holdWeapon |= landed && !arrow && !magic;
                }
                if (landed)
                {
                    point = contact;
                    // 루시아의 내려찍기 전용 광원은 칼날이 지나가는 높이에 있다. 피해 좌표는 바꾸지 않는다.
                    if (dive && actor.Lucia.TryGetComponent<LuciaMagic>(out var fx))
                        point.y -= .21f * Mathf.Clamp(fx.weaponScale, .72f, 1.28f);
                }
                Color tint = actor && actor.Spellblade ? new Color32(91, 179, 255, 255) :
                    actor && actor.Lucia ? new Color32(188, 81, 255, 255) :
                    id == 11003 ? new Color32(200, 114, 255, 255) :
                    magic && id != 11005 ? new Color32(100, 207, 255, 255) :
                    surface == "Metal" ? new Color32(255, 207, 104, 255) : new Color32(255, 135, 43, 255);
                float strength = hit.stagger ? 1.43f : hit.killed ? 1.3f : heavy ? 1.23f : dive ? 1.11f : arrow ? .77f : .96f;
                if (!hit.direct && targets.Length > 1) strength *= .79f;
                Vector3 direction = dive ? (forward * .38f - Vector3.up).normalized : forward;
                // 루시아의 연쇄 공격에도 공통 폭발을 덧붙이지 않는다.
                bool authored = actor && (actor.Lucia || (landed && actor.Spellblade));
                Burst(point, direction, from.y, tint, strength, actor ? actor.Adventurer : 0, path, authored);
            }

            if (holdWeapon && stop && actor) stop.Begin(actor.VisualAnimator, ui, hold, false);

            // 한 단계에서 여러 적을 맞혀도 본체와 잔향은 한 번씩만 낸다.
            if (!HasWeaponAudio) return;
            string key = arrow ? (shot++ % 2 == 0 ? "Bow1" : "Bow2") :
                magic ? id == 11003 ? "Shadow" : id == 11005 ? "Arcane" : "Frost" :
                heavy ? (crush++ % 2 == 0 ? "Crush1" : "Crush2") :
                (cut++ % 3) switch { 0 => "Cut1", 1 => "Cut2", _ => "Cut3" };
            float gain = id == Gauntlet.Id ? .33f : heavy ? 1.17f : magic ? .71f : 1;
            var accentHit = stagger || finisher ? Sound("Stagger") : null;
            // 강타와 경직음에는 같은 충돌 샘플이 들어 있다.
            if (accentHit && heavy)
            {
                key = "Stagger";
                accentHit = null;
            }
            // 무기 본체에 캐릭터별 잔향을 얹되, 다중 타격에도 한 번만 재생한다.
            var set = monsterSounds.For(focus.unit, material);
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
            ui.PlayAccent(Sound(key), gain * body);
            if (set != null)
                monsterSounds.Play(ui, set, focus, magic, arrow, heavy || dive, id == Gauntlet.Id);
            else if (material != null)
            {
                // 비늘이 잘게 갈라지는 뒷소리가 주문의 낮은 울림에 묻히지 않게 한다.
                float surfaceGain = scales ? magic ? .67f : .91f : magic ? .31f : .76f;
                ui.PlayAccent(Sound(material), surfaceGain);
            }
            if (accentHit) ui.PlayAccent(accentHit, (stagger ? .83f : .48f) * (set != null ? .82f : 1f));
        }

        void Receive(MonsterUnit enemy, int blocked, int damage)
        {
            if (!hero || !ui || damage + blocked <= 0) return;
            Vector3 from = hero.transform.position;
            Vector3 forward = enemy ? Vector3.ProjectOnPlane(enemy.transform.position - from, Vector3.up).normalized : hero.transform.forward;
            bool guard = blocked > 0, full = damage == 0;
            bool heavy = enemy && (enemy.Grade is MonsterGrade.MidBoss or MonsterGrade.FinalBoss ||
                                   enemy.ResolvedAction == MonsterActionKey.HeavyAttack);
            if (stop && actor)
                stop.Begin(actor.VisualAnimator, ui, full ? 1f / 60 : heavy ? 1f / 30 : .025f, true);
            Vector3 point = from + Vector3.up * .99f + forward * (guard ? .57f : .18f);
            var tint = !full ? new Color32(255, 119, 50, 255) :
                actor && actor.Lucia ? new Color32(222, 131, 255, 255) : new Color32(118, 215, 255, 255);
            Burst(point, guard ? forward : -forward, from.y, tint, heavy ? 1.32f : guard ? 1.04f : .87f);

            string key = guard ? full ? "Parry" : "Break" : hurt++ % 2 == 0 ? "Hurt1" : "Hurt2";
            var clip = Sound(key);
            // 마검사는 방어 동작에서 이미 steel 또는 buckler를 한 번 재생한다.
            bool shield = guard && actor && actor.Spellblade;
            if (!clip && !shield && ui.style && ui.style.sounds && ui.style.sounds.items is { } normal)
                clip = full ? normal.steel : guard ? normal.buckler : normal.heavyHit;
            if (clip) ui.PlayAccent(clip, shield ? .64f : .98f);
            if (heavy && enemy.Grade == MonsterGrade.MidBoss) ui.PlayAccent(Sound("Quake"), .74f);
        }

        int shakeFrame = -1;
        float started, strength;
        Vector3 impulse, rest;
        bool shifted;

        void Burst(Vector3 point, Vector3 direction, float floor, Color tint, float amount,
            int adventurer = 0, ImpactPath path = ImpactPath.Slash, bool authored = false)
        {
            if (ui.reduceMotion || ui.HasModal || ui.IsBlocked) return;
            var burst = bursts[cursor++ % bursts.Length];
            if (burst) burst.Strike(point, direction, floor, tint, amount, camera, adventurer, path, authored, cursor);
            if (!camera || shakeFrame == Time.frameCount && amount <= strength) return;
            shakeFrame = Time.frameCount;
            started = Time.time;
            strength = amount;
            impulse = Vector3.ProjectOnPlane(direction + Vector3.up * .18f, camera.transform.forward).normalized;
        }

        // 3D 장면을 그릴 때만 카메라를 밀고 즉시 복원한다. 조준과 명패 기준점은 움직이지 않는다.
        void Kick(ScriptableRenderContext context, Camera view)
        {
            if (!camera || view != camera || shifted || shakeFrame < 0 || !ui || ui.reduceMotion || ui.IsBlocked || ui.HasModal) return;
            float age = (Time.time - started) / (.093f + .031f * strength);
            if (age >= 1) return;
            var tr = view.transform;
            rest = tr.position;
            float decay = (1 - age) * (1 - age) * strength * strength;
            tr.position += (impulse * (.046f * Mathf.Cos(age * 10)) + tr.up * (.019f * Mathf.Sin(age * 15))) * decay;
            shifted = true;
        }

        void Restore(ScriptableRenderContext context, Camera view)
        {
            if (!shifted || view != camera) return;
            if (view) view.transform.position = rest;
            shifted = false;
        }
    }
}
