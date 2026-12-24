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

        readonly Set fish, knight, dragon, treant, blackDragon;
        float nextVoice;

        internal MonsterSounds(BattleImpact owner)
        {
            fish = new Set(owner, "Fin");
            knight = new Set(owner, "Plate");
            dragon = new Set(owner, "Azure");
            treant = new Set(owner, "Rind");
            blackDragon = new Set(owner, "Obsidian");
        }

        // 기본 재질은 기존 패키지만 설치된 환경과 함께 쓴다.
        internal Set For(MonsterUnit unit, string surface)
        {
            if (!unit) return null;
            var set = surface switch
            {
                "Metal" => knight,
                "Bark" => treant,
                "Scales" => unit.Grade == MonsterGrade.FinalBoss ? blackDragon : dragon,
                _ => fish
            };
            return set.Ready ? set : null;
        }

        internal void Play(UiRoot ui, Set set, BattleImpact.Target hit, bool magic, bool arrow, bool strong, bool rapid)
        {
            float now = Time.unscaledTime;
            float gain = magic ? .47f : arrow ? .55f : .63f;
            if (strong || hit.stagger) gain *= 1.1f;
            set.Contact(ui, rapid ? gain * .48f : gain);

            // 피격음 앞에 짧은 여백을 두어 타격음과 분리했다. 별도 지연 호출은 쓰지 않는다.
            if (hit.killed || now < nextVoice) return;
            float level = hit.stagger || strong ? .76f : magic ? .72f : .63f;
            if (hit.unit.IsElite) level *= 1.06f;
            if (set.React(ui, now, rapid ? .48f : level))
                nextVoice = now + .24f;
        }
    }
}
