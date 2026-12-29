using OZGL4.Monsters;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class BossField
    {
        // The leading edge is timed from the animation. Recovery and hit stops do not
        // trigger a new sound. The landings can use the weakened or guarded variation.
        void ScoreStep(BossBeat step)
        {
            if (step.Ally != BossAlly.None)
            {
                if (step.Ally is BossAlly.Thorn or BossAlly.Spines)
                    PlayOnce(Foley.Thorn);
                if (step.Ally == BossAlly.Ember)
                    PlayOnce(Foley.Whelp);
                return;
            }

            float remaining = (step.ContactAt - step.Phase) * step.Duration;
            switch (step.Move)
            {
                case BossMove.Sap:
                    PlayOnce(Foley.Bloom);
                    break;
                case BossMove.Nest:
                    PlayOnce(Foley.Lay);
                    break;
                case BossMove.Dive when step.Part == 0:
                    if (remaining <= .456f)
                        PlayOnce(Foley.DiveLead);
                    if (remaining <= .081f)
                        PlayOnce(step.Blocked ? Foley.DiveSoft : Foley.Dive);
                    break;
                case BossMove.Dive:
                    if (remaining <= .202f)
                        PlayOnce(Foley.Tail);
                    break;
                case BossMove.Quake:
                    if (remaining <= .306f)
                        PlayOnce(Foley.QuakeLead);
                    if (remaining <= .081f)
                        PlayOnce(Foley.Quake);
                    break;
                case BossMove.Bark:
                    if (remaining <= .179f)
                        PlayOnce(Foley.BarkLead);
                    if (remaining <= .009f)
                        PlayOnce(step.Soft || step.Blocked ? Foley.BarkSoft : Foley.Bark);
                    break;
                case BossMove.Roots:
                    if (step.Part > 0)
                        PlayOnce(Foley.Knot);
                    else if (remaining <= .009f)
                        PlayOnce(step.Blocked ? Foley.RootsSoft : Foley.Roots);
                    break;
                case BossMove.Rain when !step.Dissipates:
                    for (int i = 0; i < step.RainShots; ++i)
                    {
                        float time = BossBeat.RainRelease + BossBeat.RainGap * i + BossBeat.RainFlight;
                        if (step.RainTime >= time - .194f)
                            PlayOnce(i == 0 ? Foley.Volley : i == 1 ? Foley.VolleyTwo : Foley.VolleyThree);
                    }

                    break;
            }
        }

        readonly HashSet<Foley> performanceNotes = new();
        float scoredFrame = -1;
        MonsterActionKey? scoredAction;
        BossMove scoredMove;
        void Note(Foley cue)
        {
            if (performanceNotes.Add(cue))
                Resonate(cue);
        }

        void ScorePerformance()
        {
            var key = actors.PlayingKey;
            var move = actors.PlayingMove;
            var flight = actors.Airborne;
            float frame = dragon ? flight?.Frame ?? 0 : actors.SpellFrame;
            if (key != scoredAction || move != scoredMove || frame < scoredFrame - .1f)
            {
                performanceNotes.Clear();
                scoredAction = key;
                scoredMove = move;
            }

            scoredFrame = frame;
            if (actors.PatternBeat != null || key is not (MonsterActionKey.Attack or MonsterActionKey.HeavyAttack))
                return;
            if (!dragon)
            {
                if (actors.SpellImpact <= 0 || frame <= 0)
                    return;
                float left = (actors.SpellImpact - frame) / 60f;
                if (move == BossMove.Slam)
                {
                    if (left <= .403f)
                        Note(Foley.SlamLead);
                    if (left <= .081f)
                        Note(Foley.Slam);
                }
                else if (move == BossMove.Fog)
                {
                    if (left <= .207f)
                        Note(Foley.HiddenLead);
                    if (left <= .008f)
                        Note(Foley.Hidden);
                }

                return;
            }

            if (flight == null || !flight.LongFlight)
                return;
            if (frame >= 15)
                Note(Foley.Takeoff);
            var until = flight.ToWave;
            bool quick = key == MonsterActionKey.Attack;
            if (flight.Wave == 1 && until <= (quick ? .28f : .498f))
                Note(flight.Empowered ? Foley.Firestorm : quick ? Foley.Breath : Foley.Blast);
            if (flight.Empowered && until <= .036f)
                Note(flight.Wave == 1 ? Foley.Burst : flight.Wave == 2 ? Foley.BurstTwo : Foley.BurstThree);
            else if (!flight.Empowered && until <= .061f)
                Note(Foley.Singe);
        }

        bool weaknessHeard;
        void ScoreChange(BossTurn state)
        {
            switch (state.Move)
            {
                case BossMove.Fog when state.Revealed:
                    Resonate(Foley.Dispel);
                    break;
                case BossMove.Heat:
                    Resonate(state.HeatedHit ? Foley.Pierce : Foley.Brace);
                    break;
            }
        }
    }
}
