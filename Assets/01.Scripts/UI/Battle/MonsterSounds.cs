using OZGL4.Monsters;
using UnityEngine;

namespace GameLab.UI
{
    // 12/25 전찬우 · 한 번의 명중에 대표 대상 한 마리의 재질과 목소리만 더한다.
    internal sealed class MonsterSounds
    {
        // 12/25 전찬우 · 전투 판정에 쓰이는 Unity 난수와 분리한다.
        static readonly System.Random random = new System.Random();

        sealed class Variation
        {
            readonly AudioClip[] clips;
            int index;
            internal bool Ready { get; }

            internal Variation(BattleImpact owner, string key, int count)
            {
                clips = new AudioClip[count];
                for (int i = 0; i < count; i++)
                {
                    clips[i] = owner.Sound(key + (i + 1));
                    if (!clips[i]) return;
                }
                Shuffle();
                Ready = true;
            }

            // 한 묶음을 모두 들려준 뒤 다시 섞는다. 묶음 경계에서도 같은 소리가 이어지지 않는다.
            void Shuffle()
            {
                var last = Ready ? clips[clips.Length - 1] : null;
                for (int i = clips.Length - 1; i > 0; i--)
                {
                    int j = random.Next(i + 1);
                    (clips[i], clips[j]) = (clips[j], clips[i]);
                }
                if (last && clips[0] == last)
                {
                    int j = random.Next(1, clips.Length);
                    (clips[0], clips[j]) = (clips[j], clips[0]);
                }
                index = 0;
            }

            internal bool Play(UiRoot ui, float gain)
            {
                if (!ui.PlayAccent(clips[index], gain)) return false;
                if (++index == clips.Length) Shuffle();
                return true;
            }
        }

        internal sealed class Set
        {
            readonly Variation contacts, voices;
            float nextVoice;

            internal Set(BattleImpact owner, string name)
            {
                contacts = new Variation(owner, name, 3);
                voices = new Variation(owner, name + "Pain", 4);
            }

            internal bool Ready => contacts.Ready && voices.Ready;

            internal void Contact(UiRoot ui, float gain) => contacts.Play(ui, gain);

            internal bool React(UiRoot ui, float now, float gain)
            {
                if (now < nextVoice || !voices.Play(ui, gain)) return false;
                nextVoice = now + .41f;
                return true;
            }
        }

        readonly AudioClip step, snap, thud, wood, earth, drawBreath, throat;
        readonly Variation obsidianRise, azureWing, drakeLand, obsidianWind, obsidianFlare;
        readonly AudioClip shortWind, longWind, scabbard;
        readonly Variation mail, bernPlate, crush, branches;

        internal void Accent(UiRoot ui, MonsterCue cue, MonsterUnit attacker)
        {
            if (!ui.style || !ui.style.sounds || ui.style.sounds.items is not { } kit) return;
            float scale = Time.timeScale > 1.75f ? .79f : 1;
            // 같은 동작의 끝과 다음 묶음의 시작이 겹치지 않게 기존 순환 방식을 쓴다.
            (Variation bank, float level) = cue switch
            {
                MonsterCue.Branch => (branches, 1.03f),
                MonsterCue.Ascend => (obsidianRise, .69f),
                MonsterCue.RiseWing => (azureWing, .53f),
                MonsterCue.Wing => (azureWing, .53f),
                MonsterCue.Land => (drakeLand, .47f),
                MonsterCue.Roar => (obsidianWind, .58f),
                MonsterCue.Ember => (obsidianFlare, .69f),
                MonsterCue.HeavyLand => (drakeLand, .67f),
                _ => (null, 0f)
            };
            if (bank is { Ready: true })
            {
                bank.Play(ui, level * scale);
                return;
            }
            (AudioClip clip, float gain) = cue switch
            {
                MonsterCue.Swing or MonsterCue.Thrust => (kit.axe, .54f),
                MonsterCue.Tide => (kit.wave, Time.timeScale > 1.75f ? .33f : .55f),
                MonsterCue.Spray => (kit.liquid, .21f),
                MonsterCue.Ripple => (kit.gust, .61f),
                // 내려찍기와 정예 지원형의 찌르기는 검을 세우는 순간부터 각기 다르게 들린다.
                MonsterCue.Veil when attacker && attacker.Type == OZGL4.Monsters.MonsterType.Physical => (kit.air, .38f),
                MonsterCue.Armor when attacker && attacker.Type == OZGL4.Monsters.MonsterType.Magic => (kit.brass, .19f),
                MonsterCue.Armor when attacker && attacker.Type == OZGL4.Monsters.MonsterType.Support && scabbard =>
                    (scabbard, .70f),
                MonsterCue.Cleave when attacker && longWind && (attacker.Type == OZGL4.Monsters.MonsterType.Physical ||
                    attacker.ResolvedAction == MonsterActionKey.HeavyAttack) => (longWind, .37f),
                MonsterCue.Cleave when attacker && shortWind && attacker.Type == OZGL4.Monsters.MonsterType.Support =>
                    (shortWind, .54f),
                MonsterCue.Armor => (kit.chain, .46f),
                MonsterCue.Veil => (kit.shroud, .41f),
                MonsterCue.Cleave => (kit.sweep, .55f),
                MonsterCue.Stride => (step, .64f),
                MonsterCue.Branch => (snap, .68f),
                MonsterCue.Roots => (thud, .67f),
                MonsterCue.Wing or MonsterCue.RiseWing => (kit.gust, .60f),
                MonsterCue.Gale => (kit.air, .63f),
                MonsterCue.Frost => (kit.shroud, .60f),
                MonsterCue.Bolt => (kit.arc, .47f),
                MonsterCue.Thunder => (kit.air, .50f),
                MonsterCue.Roar => (kit.shadow, .63f),
                MonsterCue.Ember => (kit.fire, .75f),
                MonsterCue.Land or MonsterCue.HeavyLand => (kit.gust, .42f),
                MonsterCue.Heal => (kit.prayer, .33f),
                MonsterCue.Charge => (kit.shadow, .46f),
                MonsterCue.Ward => (kit.lockBolt, .27f),
                MonsterCue.Weaken => (kit.shroud, .38f),
                MonsterCue.Rally => (kit.chain, .48f),
                MonsterCue.Pilfer => (kit.charm, .26f),
                MonsterCue.Growth => (wood, .72f),
                MonsterCue.Fault => (earth, .72f),
                MonsterCue.Inhale => (drawBreath, .61f),
                MonsterCue.Ascend => (throat, .76f),
                _ => (null, 0f)
            };
            if (clip) ui.PlayAccent(clip, gain * scale);
        }

        readonly Set fish, knight, dragon, treant, blackDragon;
        float nextVoice;

        readonly AudioClip groundHit, splash, scale;
        float lastFall = -10;

        internal bool Land(UiRoot ui, string surface)
        {
            // 광역 공격에서는 가장 먼저 떨어진 몸을 기준으로 소리를 한 번만 낸다.
            if (Time.unscaledTime - lastFall < .29f) return false;
            lastFall = Time.unscaledTime;
            float gain = Time.timeScale > 1.75f ? .73f : 1;
            if (groundHit) ui.PlayAccent(groundHit, (surface == "Metal" ? .58f : .43f) * gain);
            AudioClip contact = surface switch
            {
                "Metal" => ui.style && ui.style.sounds ? ui.style.sounds.items?.chain : null,
                "Scales" => scale,
                _ => splash
            };
            bool armor = surface == "Metal";
            bool played = contact && ui.PlayAccent(contact, (armor ? .40f : .34f) * gain);
            return armor && played && Time.timeScale < 1.75f;
        }

        internal void SettleShield(UiRoot ui)
        {
            if (Time.unscaledTime - lastFall < .14f) return;
            if (ui.style && ui.style.sounds && ui.style.sounds.items is { } metal && metal.brass)
                ui.PlayAccent(metal.brass, .16f);
        }

        internal MonsterSounds(BattleImpact owner)
        {
            mail = new Variation(owner, "KnightMail", 3);
            bernPlate = new Variation(owner, "BernPlate", 3);
            crush = new Variation(owner, "DragonCrush", 3);
            branches = new Variation(owner, "TreantBranch", 3);
            obsidianRise = new Variation(owner, "ObsidianRise", 2);
            azureWing = new Variation(owner, "AzureWing", 3);
            drakeLand = new Variation(owner, "DrakeLand", 2);
            obsidianWind = new Variation(owner, "ObsidianWind", 2);
            obsidianFlare = new Variation(owner, "ObsidianFlare", 2);
            shortWind = owner.Sound("PlainSwing");
            longWind = owner.Sound("PlainSwingHeavy");
            scabbard = owner.Sound("PlainDraw");
            step = owner.Sound("PlainStep");
            wood = owner.Sound("RindPain4");
            earth = owner.Sound("Quake");
            drawBreath = owner.Sound("ObsidianPain3");
            throat = owner.Sound("ObsidianPain2");
            snap = Resources.Load<AudioClip>("GameLab/Story/HushSplit");
            thud = Resources.Load<AudioClip>("GameLab/Story/HushPith");
            fish = new Set(owner, "Fin");
            groundHit = Resources.Load<AudioClip>("GameLab/Story/HushRest");
            splash = Resources.Load<AudioClip>("GameLab/Story/HushCut");
            scale = Resources.Load<AudioClip>("GameLab/Story/HushHollow");

            knight = new Set(owner, "Plate");
            dragon = new Set(owner, "Azure");
            treant = new Set(owner, "Rind");
            blackDragon = new Set(owner, "Obsidian");
        }

        // 기본 재질은 기존 패키지만 설치된 환경과 함께 쓴다.
        // Keep the blade contact distinct on repeated blocks without playing a pain voice.
        internal void ShieldHit(UiRoot ui, AudioClip ring, bool magic, bool rapid)
        {
            float level = (magic ? .76f : 1f) * (rapid ? .57f : 1f);
            if (mail.Ready) mail.Play(ui, (ring ? 1.22f : 1.47f) * level);
            if (ring) ui.PlayAccent(ring, (mail.Ready ? .49f : .87f) * level);
        }

        internal Set For(MonsterUnit unit, string surface)
        {
            // 소환 무기를 반격했을 때도 생물의 신음 없이 쇳소리만 남긴다.
            if (!unit || unit.TryGetComponent<BernRelic>(out _)) return null;
            var set = surface switch
            {
                "Metal" => knight,
                "Bark" => treant,
                "Scales" => unit.Grade == MonsterGrade.FinalBoss ? blackDragon : dragon,
                null when unit.TryGetComponent<TreantGrowth>(out var tree) && tree.HasPresenter => treant,
                _ => fish
            };
            return set.Ready ? set : null;
        }

        internal void Play(UiRoot ui, Set set, BattleImpact.Target hit, bool magic, bool arrow, bool strong, bool rapid)
        {
            // 트랜트는 장비가 닿을 때 각자 껍질 소리를 낸다. 방어를 뚫었을 때만 신음을 더한다.
            bool localHit = false;
            if (set == treant && !hit.killed && hit.unit.TryGetComponent<TreantGrowth>(out var tree) &&
                tree.HasPresenter && !tree.IsMoving)
            {
                localHit = tree.ItemWound;
                if (hit.resisted && !localHit) return;
            }
            float now = Time.unscaledTime;
            float gain = magic ? .47f : arrow ? .55f : .63f;
            if (strong || hit.stagger) gain *= 1.1f;
            // 베른 본체에는 사람의 신음 대신 빈 흉갑이 울린다. 그로기 파열음과 연타에는 여백을 둔다.
            bool hollow = set == knight && hit.unit.TryGetComponent<BernKnight>(out _);
            if (hollow && bernPlate.Ready)
            {
                bernPlate.Play(ui, gain * (hit.stagger ? 1.14f : 1.58f) * (rapid ? .48f : 1f));
                return;
            }
            if (hollow && hit.stagger) return;
            // 강타와 그로기에는 갑옷 잔향을 더하지 않는다.
            if (set == knight && mail.Ready && !(hollow && strong))
            {
                if (!hit.stagger && !strong) mail.Play(ui, gain * (rapid ? .71f : 1.56f));
            }
            else if (set == blackDragon && strong && !rapid && crush.Ready)
                crush.Play(ui, gain * 2.12f);
            else if (!localHit) set.Contact(ui, rapid ? gain * .48f : gain);

            // 피격음 앞에 짧은 여백을 두어 타격음과 분리했다. 별도 지연 호출은 쓰지 않는다.
            if (hollow || hit.killed || now < nextVoice) return;
            if (set == knight && hit.unit.TryGetComponent<OZGL4.Monsters.Knights.KnightRole>(out var follower))
            {
                // 엄호와 기절에는 이미 별도의 금속음이 있다.
                if (!hit.stagger && !rapid && follower.PlayArmour(ui, magic, strong))
                    nextVoice = now + .20f;
                return;
            }
            float level = hit.stagger || strong ? .76f : magic ? .72f : .63f;
            if (hit.unit.IsElite) level *= 1.06f;
            if (set.React(ui, now, rapid ? .48f : level))
                nextVoice = now + .24f;
        }
    }
}
