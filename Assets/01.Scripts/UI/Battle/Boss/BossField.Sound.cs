using System.Collections.Generic;
using OZGL4.Monsters;
using UnityEngine;
using static OZGL4.Monsters.BossMove;

namespace GameLab.UI
{
    internal sealed partial class BossField
    {
        // The opening, flight and impact are independent. Pauses and ripostes can stretch the contact frame.
        enum Accent
        {
            Rise, Splinter, CastBark, Spiral, Drink, Surge, Tension, Sting, Buckle, Aftershock,
            Hatch, ShellCrack, Glide, Thud, Tail, Kindle, Spit, Flare, Facets, Shatter, Void, DrawIn,
            OakBlow, Loam, OakWard, RindBloom, Downrush, Crag, Felstone, ScaleLock, Fireheart,
            Refraction, Stream, Blaze, Pyre, Cinder1, Cinder2, Cinder3, Cascade, Release
        }

        // 베른은 별도의 연출을 쓴다. 각 보스가 쓰는 예고음만 기술 이름과 연결한다.
        static readonly BossMove[] TreantCalls = { Grove, Sap, Roots, Pitch, Slam, Fog, Bark, Drain, Quake };
        static readonly BossMove[] DragonCalls = { Nest, Altar, Dive, Wing, Mirror, Heat, Rain, Eclipse };
        Dictionary<BossMove, AudioClip> calls;
        Dictionary<Accent, AudioClip> contacts;
        bool winding, rebound;
        void PrepareSounds()
        {
            if (calls != null) return;
            AudioClip Load(string key) => Resources.Load<AudioClip>("GameLab/Boss/Beats/" + key);
            var moves = dragon ? DragonCalls : TreantCalls;
            var tells = new Dictionary<BossMove, AudioClip>(moves.Length);
            foreach (var move in moves)
                tells.Add(move, Load("Tell" + move));

            var accents = (Accent[])System.Enum.GetValues(typeof(Accent));
            var hits = new Dictionary<Accent, AudioClip>(accents.Length);
            foreach (var accent in accents)
                hits.Add(accent, Load(accent.ToString()));
            contacts = hits;
            calls = tells;
        }

        AudioClip Cue(Accent key) => contacts?.GetValueOrDefault(key);
        AudioClip PatternClip(BossMove move) => calls?.GetValueOrDefault(move);
        AudioClip BrokenClip(BossAlly role) => Cue(role switch
        {
            BossAlly.FireEgg or BossAlly.AshEgg => Accent.ShellCrack,
            BossAlly.Flame or BossAlly.Scale or BossAlly.Ash => Accent.Shatter,
            BossAlly.Ember => Accent.Flare,
            BossAlly.Flower or BossAlly.Bud => Accent.Surge, _ => Accent.Splinter
        });

        // Ordinary attacks, the leap and both breaths are sampled by the stock
        // performance player. Use its cue edges even when the next turn is known.
        bool VoiceAction(MonsterCue cue)
        {
            if (disposed || closing || !root || root.HasModal || root.IsBlocked || ShortCast() ||
                !sound || !actors || actors.PatternBeat != null || !actors.PlayingKey.HasValue) return false;
            var key = actors.PlayingKey.Value;
            bool heavy = key == MonsterActionKey.HeavyAttack;
            bool air = key == MonsterActionKey.Attack || heavy && second;
            (Accent? clip, float gain) = cue switch
            {
                MonsterCue.Branch when !dragon && key == MonsterActionKey.Defend => (Accent.OakWard, .66f),
                MonsterCue.Branch when !dragon && heavy => (Accent.Tension, .44f),
                MonsterCue.Roots when !dragon => (Accent.Loam, heavy ? .55f : .48f),
                MonsterCue.Swing when !dragon && heavy => (Accent.Tail, .36f),
                MonsterCue.Gale when dragon && air => (Accent.Glide, .62f),
                MonsterCue.Ember when dragon && air && !heavy => (Accent.Stream, .72f),
                MonsterCue.Ember when dragon => (actors.PlayingCharged ? Accent.Pyre : Accent.Blaze, .78f),
                MonsterCue.Thunder when dragon && heavy => (Accent.Kindle, .26f),
                MonsterCue.HeavyLand when dragon => (Accent.Felstone, heavy ? .61f : .54f),
                MonsterCue.Ward when dragon && key == MonsterActionKey.ReflectBuff => (Accent.Refraction, .61f),
                MonsterCue.Ward when dragon && key == MonsterActionKey.Defend => (Accent.ScaleLock, .63f),
                MonsterCue.Rally when key == MonsterActionKey.SelfBuff =>
                    (dragon ? Accent.Fireheart : Accent.RindBloom, .64f),
                _ => ((Accent?)null, 0f)
            };
            if (!clip.HasValue) return false;
            PrepareSounds();
            var source = Cue(clip.Value);
            if (!source) return false;
            if (cue == MonsterCue.Ember) Ignite();
            Sound(source, gain * (Time.timeScale > 1.75f ? .83f : 1));
            return true;
        }

        void OriginalImpact()
        {
            if (closing || !actors || root.HasModal || root.IsBlocked ||
                actors.PlayingKey is not (MonsterActionKey.HeavyAttack or MonsterActionKey.Attack)) return;
            // The hit callback fires once even if a riposte holds the contact pose.
            PrepareSounds();
            bool hard = actors.PlayingKey == MonsterActionKey.HeavyAttack;
            if (actors.PlayingCharged)
            {
                if (actors.BreathWave == 1)
                    Sound(Cue(Accent.Flare), .55f);
                else if (actors.BreathWave == 2)
                {
                    Sound(Cue(Accent.Stream), .50f);
                    Sound(Cue(Accent.Downrush), .37f);
                }
                else Sound(Cue(Accent.Cascade), .71f);
                return;
            }
            if (dragon)
                Sound(Cue(hard ? Accent.Cascade : Accent.Flare), hard ? .51f : .42f);
            else
                Sound(Cue(hard ? Accent.OakBlow : Accent.Thud), hard ? .83f : .55f);
        }

        void WindUp(BossBeat step)
        {
            if (winding) return;
            winding = true;
            Accent? sound = step.Ally switch
            {
                BossAlly.Ember => Accent.Spit,
                BossAlly.Bud or BossAlly.Flower => Accent.Drink,
                BossAlly.Shell => Accent.Tension,
                BossAlly.Ash => Accent.Glide,
                BossAlly.Thorn or BossAlly.Spines => Accent.Tension,
                _ => step.Move switch
                {
                    Sap or Grove => Accent.Rise,
                    Nest or Altar => Accent.Kindle,
                    Quake or Roots or Bark => Accent.Tension,
                    Pitch when step.Part == 0 => Accent.Tension,
                    Drain => Accent.Drink,
                    Dive when step.Part != 0 => null,
                    Wing or Dive => Accent.Glide,
                    Mirror => Accent.Refraction,
                    Rain when step.Part == 0 && step.Power > 0 => Accent.Kindle,
                    Eclipse when step.Power > 0 => Accent.DrawIn,
                    _ => null
                }
            };
            if (sound.HasValue) Sound(Cue(sound.Value), step.Part > 0 || step.Soft ? .36f : .54f);
        }

        void LandSound(BossBeat step)
        {
            // A shield stops damage, but the body and terrain still meet.
            if (step.Ally == BossAlly.None)
            {
                Accent? impact = step.Move switch
                {
                    Dive => step.Part == 0 ? Accent.Crag : Accent.Felstone,
                    Rain when step.Power > 0 => step.DropsLanded == step.RainShots ? Accent.Cascade : Accent.Flare,
                    Wing when !step.Soft => Accent.Felstone,
                    Quake => Accent.Aftershock,
                    Bark => Accent.OakBlow,
                    Roots => step.Part == 0 ? Accent.Splinter : Accent.Thud,
                    Eclipse when step.Power > 0 => Accent.Void,
                    _ => null
                };
                if (impact.HasValue)
                {
                    float weight = impact.Value switch
                    {
                        Accent.Crag => .84f, Accent.Cascade => .62f, Accent.Flare => .44f,
                        Accent.Felstone => .52f, _ => .65f
                    };
                    Sound(Cue(impact.Value), step.Soft ? weight * .77f : weight);
                if (step.Move == Rain && !step.Blocked && step.DropsLanded == 1)
                    Sound(Cue(Accent.Pyre), .31f);
                    if (step.Blocked) Sound(Cue(dragon ? Accent.Facets : Accent.Buckle), .32f);
                    return;
                }
            }
            if (step.Ally is BossAlly.Bud or BossAlly.Shell)
                Sound(Cue(step.Blocked ? Accent.Buckle : Accent.Splinter), .34f);
            Accent? key = step.Ally switch
            {
                BossAlly.Bud or BossAlly.Flower => Accent.Surge,
                BossAlly.Shell => Accent.Buckle,
                BossAlly.Ash => Accent.Facets,
                BossAlly.Ember => step.Blocked ? Accent.Facets : Accent.Flare,
                BossAlly.Spines or BossAlly.Thorn => step.Blocked ? Accent.Buckle : Accent.Splinter,
                _ => step.Move switch
                {
                    Pitch when step.Part == 0 && step.Blocked => Accent.Spiral,
                    Drain => step.Blocked ? Accent.Spiral : Accent.Sting,
                    Grove or Sap => Accent.Splinter,
                    Nest => Accent.ShellCrack,
                    Altar => Accent.Facets,
                    Eclipse or Rain or Wing => Accent.Release,
                    _ when step.Blocked => dragon ? Accent.Facets : Accent.Buckle,
                    _ => Accent.Splinter
                }
            };
            if (key.HasValue) Sound(Cue(key.Value), step.Ally != BossAlly.None || step.Part > 0 ? .47f : .62f);
        }
    }
}
