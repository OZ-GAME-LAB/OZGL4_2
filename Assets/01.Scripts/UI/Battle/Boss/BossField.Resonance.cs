using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class BossField
    {
        // One event can have an intake and an independently triggered impact.
        // These clips contain only the added layers. Original combat audio stays live.
        enum Foley
        {
            Amber,
            Bark,
            BarkLead,
            BarkSoft,
            Blast,
            Bloom,
            Brace,
            Breath,
            Briar,
            Burrow,
            Burst,
            BurstThree,
            BurstTwo,
            ChainLeft,
            ChainMiddle,
            ChainRight,
            Cinder,
            Clasp,
            Cover,
            Dispel,
            Dive,
            DiveLead,
            DiveSoft,
            Drain,
            Firestorm,
            Fracture,
            Gust,
            GustSoft,
            Hatch,
            Hidden,
            HiddenLead,
            Ignition,
            Knot,
            Lay,
            Mail,
            Mend,
            Mirror,
            OrbLeft,
            OrbMiddle,
            OrbRight,
            Parry,
            Pierce,
            Quake,
            QuakeLead,
            Refract,
            Remedy,
            Reveal,
            Reversal,
            Roots,
            RootsSoft,
            Scales,
            Singe,
            Slam,
            SlamLead,
            SplashLeft,
            SplashMiddle,
            SplashRight,
            Splinter,
            Squall,
            SquallSoft,
            Tail,
            Takeoff,
            Tendril,
            Thorn,
            Unbind,
            Unfold,
            Volley,
            VolleyThree,
            VolleyTwo,
            Ward,
            Whelp,
            Windup
        }

        readonly AudioClip[] resonance = new AudioClip[72];
        readonly HashSet<Foley> beatSounds = new();
        AudioSource foley;
        float dipTime, dipDuration, dipLevel;
        void Resonate(Foley cue, float volume = 1)
        {
            if (!foley || !root || root.muted || still || closing || disposed || root.HasModal)
                return;
            int id = (int)cue;
            if (!resonance[id])
                resonance[id] = Resources.Load<AudioClip>("GameLab/Boss/Resonance/" + cue);
            if (resonance[id])
                foley.PlayOneShot(resonance[id], volume);
        }

        void PlayOnce(Foley cue)
        {
            if (!beatSounds.Add(cue))
                return;
            Resonate(cue);
            if (cue == Foley.Drain)
                Soften(.725f, .586f);
            if (cue == Foley.Tendril)
                Soften(.804f, .235f);
        }

        void Soften(float level, float duration)
        {
            dipTime = 0;
            dipDuration = duration;
            dipLevel = level;
        }

        float OriginalGain()
        {
            if (dipTime >= dipDuration)
                return 1;
            dipTime += Time.deltaTime;
            return Lerp(dipLevel, 1, Ease(dipDuration - .077f, dipDuration, dipTime));
        }
    }
}
