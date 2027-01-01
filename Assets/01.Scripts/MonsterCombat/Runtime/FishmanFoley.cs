using GameLab.UI;
using UnityEngine;
using Move = OZGL4.Monsters.EncounterSet.Move;
using Take = OZGL4.Monsters.FishmanArt.Take;

namespace OZGL4.Monsters
{
    // 전투의 공통 적중·가드 소리는 그대로 둔다. 이 개체에 필요한 옷깃, 발, 무기 소리만 미리 읽는다.
    internal sealed class FishmanFoley
    {
        readonly Move role;
        readonly AudioClip step, returnStep, wind, contact, alternateWind, alternateContact;
        readonly AudioClip quills, thorns, swell;
        bool alternate;

        static AudioClip Read(string part) => Resources.Load<AudioClip>("CombatContacts/Shoal" + part);

        readonly AudioClip slip, settle, mail, parry;
        readonly bool elite;
        internal FishmanFoley(Move action, int slot, bool elite = false)
        {
            role = action;
            this.elite = elite;
            if (elite && action == Move.Double)
            {
                mail = Resources.Load<AudioClip>("CombatContacts/KnightMail2");
                parry = Resources.Load<AudioClip>("CombatContacts/Parry");
            }
            if (elite && action == Move.Stone)
            {
                slip = Read("Lunge1");
                settle = Read("Step2");
            }
            alternate = (slot & 1) != 0;
            if (role != Move.Heal6) step = Read("Step1");
            if (role is Move.Double or Move.Spike) returnStep = Read("Step2");
            switch (role)
            {
                case Move.Double:
                    wind = Read("Lunge1");
                    alternateWind = Read("Lunge2");
                    contact = Read("Shaft");
                    break;
                case Move.Stone:
                    wind = Read("Sling1");
                    alternateWind = Read("Sling2");
                    contact = Read("Pebble1");
                    alternateContact = Read("Pebble2");
                    break;
                case Move.Heal6:
                    wind = Read("Flow");
                    contact = Read("Mend");
                    break;
                case Move.Spike:
                    wind = Read("Surge");
                    contact = Read("Ram");
                    swell = Read("Inflate");
                    quills = Read("Thorns");
                    thorns = Read("Prickle");
                    break;
                case Move.Spear:
                    wind = Read("Cast");
                    contact = Read("Strike");
                    break;
            }
        }

        static void Play(UiRoot ui, AudioClip clip, float level)
        {
            if (!ui || ui.HasModal || !clip || Time.timeScale <= 0) return;
            // 빠른 전투에서는 짧은 간격에 겹치는 장식음의 밀도만 낮춘다.
            float mix = Mathf.Lerp(1, .70f, Mathf.InverseLerp(1.2f, 3, Time.timeScale));
            ui.PlayAccent(clip, level * mix);
        }

        internal void Skip(UiRoot ui, bool land)
        {
            if (land) Play(ui, settle, .16f);
            else
            {
                Play(ui, step, .105f);
                Play(ui, slip, .103f);
            }
        }

        internal void Ready(UiRoot ui, bool crest)
        {
            if (role == Move.Double)
            {
                if (crest) Play(ui, mail, .39f);
                else Play(ui, returnStep, .11f);
            }
            else if (crest) Play(ui, settle, .22f);
            else Play(ui, slip, .073f);
        }

        internal void Deflect(UiRoot ui)
        {
            Play(ui, parry, .68f);
            Play(ui, mail, .23f);
        }

        internal void Answer(UiRoot ui, bool impact)
        {
            if (impact) Play(ui, contact, .44f);
            else Play(ui, alternateWind, .21f);
        }

        // 일반 피격음은 기존 전투 사운드가 담당한다.
        internal void Reflect(UiRoot ui)
        {
            if (role == Move.Spike) Play(ui, thorns, .61f);
        }

        // 동작에서 실제로 지난 구간만 읽는다. 일시 정지, 연타 사이 대기, 고배속에서 같은 소리를 두 번 내지 않는다.
        internal void Sample(UiRoot ui, Take take, float before, float now, bool linked, bool blocked, int guardFrame, bool again = false, int stab = 0)
        {
            if (before < 0) alternate = !alternate;
            int hit = take.contact;
            int release = take.release;
            float rate = Mathf.Clamp(Time.timeScale, .5f, 3);
            bool fast = rate >= 2.25f;
            void Cue(float at, AudioClip clip, float gain, float advance = 0)
            {
                float frame = Mathf.Max(0, at - advance * rate);
                if (before < frame && frame <= now) Play(ui, clip, gain);
            }

            switch (role)
            {
                case Move.Double when hit > 0:
                    Cue(hit - 25, step, .13f);
                    if (!fast) Cue(hit - 10, returnStep, .094f);
                    Cue(hit, wind, .32f, 5.8f);
                    Cue(hit, contact, blocked ? .095f : .204f);
                    if (linked && take.second > hit)
                    {
                        // 각 후속타가 연결된 뒤 창의 동작 시점에 맞춰 바람과 적중음을 한 번씩 낸다.
                        Cue(take.second, (stab & 1) == 0 ? alternateWind : wind, again ? .29f : .33f, Mathf.Min(5.1f, 7.5f / rate));
                        Cue(take.second, contact, blocked ? .10f : again ? .196f : .236f);
                    }
                    Cue(take.Last - 21, returnStep, .137f);
                    break;
                case Move.Stone when release > 0:
                    if (!fast) Cue(release - 6, step, .098f);
                    Cue(release, alternate ? alternateWind : wind, .231f, 1.7f);
                    Cue(hit, alternate ? alternateContact : contact, blocked ? .12f : .25f);
                    break;
                case Move.Heal6 when hit > 0:
                    Cue(hit, wind, .213f, 31);
                    Cue(hit, contact, .277f, 1);
                    break;
                case Move.Spike when hit < 0:
                    Cue(guardFrame * .39f, swell, .22f);
                    Cue(guardFrame, quills, .30f, 1.2f);
                    if (elite && !fast) Cue(guardFrame + 9, returnStep, .14f);
                    break;
                case Move.Spike:
                    if (!fast) Cue(hit - 32, step, .175f);
                    Cue(hit, wind, .255f, 14);
                    Cue(hit, contact, blocked ? .16f : .34f);
                    if (elite && !fast) Cue(hit + 2, quills, .123f);
                    Cue(hit + 40, returnStep, .19f);
                    break;
                case Move.Spear when release > 0:
                    if (!fast) Cue(release - 10, step, .126f);
                    Cue(release, wind, .31f, 2.2f);
                    Cue(hit, contact, blocked ? .106f : .283f);
                    break;
            }
        }
    }
}
