using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class BattleItemCue
    {
        [System.Serializable]
        public sealed class ItemSounds
        {
            public AudioClip blade, dagger, axe, sweep, chain, maul, silver, slice, axeHit, heavyHit, chainHit;
            public AudioClip buckler, steel, lockBolt, arrowHit, ember, gust, shadow, liquid, arc, bolt;
            public AudioClip voidCast, kindle, air, die, charm, tonic, draw, bow, crossbow, page;
            public AudioClip latch, wheel, fire, aura, prayer, glint, shroud, ice, wave, curse;
            public AudioClip bass, bell, ring, gleam, brass;
        }
        internal BattleImpact Impacts { get; set; }
        ItemSounds clips => root && root.style && root.style.sounds && root.style.sounds.items?.blade
            ? root.style.sounds.items : null;
        struct Note
        {
            public AudioClip clip;
            public float time,gain;
            public bool followBow;
        }
        readonly Note[] notes=new Note[28];
        int notesLeft;
        void PlayDue(float now)
        {
            SoundAtContact(now);
            for(int i=0;i<notesLeft;){
                var note=notes[i];
                // 루시아는 가방 아이콘이 먼저 튀어도 실제 화살이 떠나는 순간에 시위 소리를 낸다.
                bool waiting = note.followBow && swinging
                    ? swinging.SwingProgress < LuciaMagic.BowReleaseProgress
                    : note.time > now;
                if(waiting){i++;continue;}
                root.PlayAccent(note.clip,note.gain);
                notes[i]=notes[--notesLeft];
            }
        }
        void At(float t,AudioClip clip,float gain, bool followBow = false)
        {
            var combo = Impacts?.Combo;
            if (clip && combo && clips is { } source && !InfiniteStrike)
            {
                string key = clip == source.blade ? "blade" : clip == source.draw ? "draw" :
                    clip == source.bow ? "bow" : clip == source.arc ? "arc" :
                    clip == source.ring ? "ring" : clip == source.aura ? "aura" : null;
                if (key != null) clip = combo.Voice(key, clip);
                if (key == "blade" && Impacts.Succubus && combo.Index > 0)
                {
                    float lead = (combo.Index % 3) switch { 1 => .134f, 2 => .114f, _ => .119f };
                    t = ContactAt * Max(.03f, 1 - lead / Max(.01f, -combo.SinceHit / 60));
                }
            }
            if(clip && notesLeft<notes.Length)
                notes[notesLeft++]=new Note{time=reduced?Min(t,.145f):t,clip=clip,gain=gain,followBow=followBow};
        }
        // 준비와 발사만 가방의 동작에 맞춘다. 명중은 BattleImpact에서 실제 피해 발생 시점에 한 번 낸다.
        bool ScoreAdventurer(ItemSounds s, float hit)
        {
            if (Impacts?.Adventurer != true || InfiniteStrike) return false;
            switch (gesture)
            {
                case Gesture.Blade:
                    // 연속 공격은 발이 땅에 닿는 순간에만 BattleFootsteps에서 발소리를 낸다.
                    if (!Impacts.Combo || root.reduceMotion)
                        At(hit * .09f, Impacts.Plain("PlainStep", null), .34f);
                    At(hit * (Heavy ? .766f : .80f),
                        Impacts.Plain(Heavy ? "PlainSwingHeavy" : "PlainSwing", Heavy ? s.maul : s.blade), Id==11034?.136f : Id==11019?.22f : Heavy ? .44f : WeaponAudio.HasStrike(Id)?.34f:.52f);
                    if (!Impacts.HasWeaponAudio) At(hit, Heavy ? s.heavyHit : s.slice, .79f);
                    return true;
                case Gesture.Shot:
                    At(Launch * .32f, Impacts.Plain("PlainDraw", s.draw), .57f);
                    At(Launch, Impacts.Plain("PlainLoose", bow ? s.bow : s.crossbow), .79f);
                    if (!Impacts.HasWeaponAudio) At(hit, s.arrowHit, .84f);
                    return true;
                case Gesture.Guard:
                    At(.002f, Impacts.Plain("PlainLift", s.gust), .62f);
                    At(hit, Impacts.Plain("PlainBrace", s.buckler), .70f);
                    return true;
                case Gesture.Cast when AttackCast:
                    At(hit * .72f, Impacts.Plain("PlainCast", s.gust), .40f);
                    if (!Impacts.HasWeaponAudio) At(hit, s.arrowHit, .5f);
                    return true;
                default:
                    return false;
            }
        }

        void Score(AudioClip fallback)
        {
            notesLeft=0;
            strikeQueued=accepted;
            if(clips!=null && !reduced && accepted)SignatureSound(clips,ContactAt);
            if (Impacts?.AssassinSound == true && !InfiniteStrike &&
                (gesture is Gesture.Blade or Gesture.Shot || gesture == Gesture.Cast && AttackCast ||
                 entry.source.Record.Effect is EffectKey.Block or EffectKey.Crescent or EffectKey.Boost)) return;
            if (Impacts?.Clockwork == true && !InfiniteStrike &&
                (gesture is Gesture.Blade or Gesture.Shot or Gesture.Guard ||
                 gesture == Gesture.Cast && AttackCast || entry.source.Record.Effect == EffectKey.Boost)) return;
            var s=clips;
            if(s==null){if(fallback)root.Play(fallback);return;}
            float hit=ContactAt;
            bool contact = Impacts?.HasWeaponAudio == true;
            var key=entry.source.Record.Effect;
            if(ScoreAdventurer(s,hit))
            {
                PlayDue(0);
                return;
            }
            if(gems.Count>0 && linkAccent==0)At(.052f,diceLink?s.die:s.bell,diceLink?.39f:.26f);
            bool sword = Impacts != null && Impacts.Greatsword;
            bool rose = Impacts?.Succubus == true;
            bool authored = sword && Impacts.Steel?.Ready == true;
            switch(gesture)
            {
                case Gesture.Blade when InfiniteStrike:
                    if(ChargedSnap)
                    {
                        At(.06f,s.kindle,.14f);
                        At(hit-.192f,s.gust,.195f);
                        At(hit-.019f,Resources.Load<AudioClip>(GauntletEffect.Folder+"Surge"),.55f);
                        At(hit,Resources.Load<AudioClip>(GauntletEffect.Folder+"Click"),1.13f);
                        At(hit+.036f,Resources.Load<AudioClip>(GauntletEffect.Folder+"Impact"),.68f);
                        At(hit+.105f,s.ice,.075f);
                    }
                    else
                    {
                        At(.07f,s.kindle,.087f);
                        At(hit-.174f,s.gust,.6f);
                        At(hit-.081f,s.heavyHit,.755f);
                        At(hit,s.bass,.26f);
                        At(hit+.064f,s.ring,.15f);
                    }
                    break;
                case Gesture.Blade when authored:
                case Gesture.Cast when authored && GreatswordCast:
                    // 대검은 애니메이션에서 예비음을 내고, 공통 타격 경로에서 접촉음을 한 번 낸다.
                    return;
                case Gesture.Blade:
                    var swing=Id switch{11004=>s.silver,11006=>s.dagger,11007=>s.axe,11009=>s.sweep,
                        11010 or 11015=>s.maul,11016=>s.axe,Gauntlet.Id=>s.gust,11013=>s.chain,_=>s.blade};
                    var impact=Id switch{11006=>s.arrowHit,11007=>s.axeHit,11010 or 11015 or Gauntlet.Id=>s.heavyHit,11016=>s.steel,
                        11013=>s.chainHit,11004=>s.steel,_=>s.slice};
                    float sweep = spellbladeSwing ? .816f : Id is 11010 or 11015 or 11007 or 11016 ? .59f :
                        Id is 11006 or 11013 ? .77f : .716f;
                    At(hit*sweep,swing,contact?.55f:Heavy?.67f:.78f);
                    if(Id==11015)At(hit+.038f,s.ring,.27f);
                    if(key==EffectKey.SiegeHammer)At(.006f,s.bass,.33f);
                    if (!contact) At(hit,impact,Heavy?.94f:.57f);
                    break;
                case Gesture.Shot:
                    if (!sword)
                    {
                        At(exchangeShot?Launch*.21f:0,bow?s.draw:s.lockBolt,bow?.34f:.53f);
                        At(Launch-(exchangeShot?.003f:.03f),bow?s.bow:s.crossbow,.94f,
                            followBow: rose && !InfiniteStrike && !reduced);
                    }
                    else if (!authored) At(Launch*.81f,s.sweep,.73f);
                    if(passageTime>0)
                        At(passageTime-.034f,passage switch{
                            ItemLinks.Passage.Burn=>s.ember,ItemLinks.Passage.Stagger=>s.arc,_=>s.gust},.49f);
                    if (!contact && !authored) At(hit,sword?s.slice:s.arrowHit,.86f);
                    if (authored && notesLeft==0) return;
                    break;
                case Gesture.Guard:
                    if (Id == 12001 && (rose || authored) &&
                        Impacts.Sound(rose ? "RoseGuard" : "GreatGuard") is { } raise)
                    {
                        At(Max(0, hit - .15f), raise, .76f);
                        break;
                    }
                    At(.01f,Id switch{12007=>s.brass,13010=>s.air,_=>s.gust},.44f);
                    if (Id==12001 && Impacts?.Sound("Brace") is { } brace) At(hit,brace,.84f);
                    else At(hit-.034f,Id switch{12001=>s.buckler,12007 or 13010=>s.ring,_=>s.steel},.76f);
                    break;
                case Gesture.Pulse:At(0,s.bolt,.6f);break;
                case Gesture.Spin:At(0,s.wheel,.52f);At(.017f,s.die,.52f);At(.416f,s.latch,.44f);break;
                case Gesture.Cast:
                    if(key==EffectKey.RemedyPouch)goto case Gesture.Drink;
                    if(ItemLinks.LeavesEcho(entry.source)){
                        At(0,Id==11008?s.glint:s.aura,.48f);
                        At(hit-.025f,s.ring,.25f);
                        if(Id==11008)At(hit+.126f,s.bell,.21f);
                    }else if(family==Family.Weaken){
                        At(0,key==EffectKey.SealBuff?s.ice:s.curse,.56f);
                        At(hit-.029f,s.charm,.29f);
                    }else if(key==EffectKey.Censer){
                        At(.012f,s.brass,.36f);
                        At(.035f,s.bass,.51f);
                        At(hit-.03f,s.buckler,.44f);
                    }else if(family==Family.Magic){
                        if (rose && AttackCast && Impacts.Sound("RoseCast") is { } cast)
                        {
                            At(0, cast, .60f);
                            break;
                        }
                        At(0,Id==11005?s.page:s.kindle,.4f);
                        At(hit-.06f,s.fire,contact?.47f:.72f);
                    }else if(family==Family.Heal || key==EffectKey.Moonwell){
                        At(.014f,key==EffectKey.Moonwell?s.wave:s.tonic,.41f);
                        At(hit-.082f,key==EffectKey.Moonwell?s.gleam:s.prayer,.4f);
                    }else{
                        At(0,s.voidCast,.41f);
                        At(.034f,s.shadow,.57f);
                    }
                    break;
                case Gesture.Drink:
                    if (key == EffectKey.Boost && (rose || authored || Impacts?.Adventurer == true))
                    {
                        var boost = Impacts.Sound(rose ? "RoseBoost" : authored ? "GreatBoost" : "PlainBoost");
                        if (boost)
                        {
                            At(.035f, boost, .62f);
                            break;
                        }
                    }
                    At(.035f,family==Family.Heal?s.tonic:s.liquid,.45f);
                    At(hit-.084f,family switch{
                        Family.Heal=>s.prayer,Family.Mana=>s.gleam,Family.Weaken=>s.shroud,
                        Family.Chaos=>s.ember,_=>s.aura},.44f);
                    break;
            }
            if(notesLeft==0 && fallback)root.Play(fallback);
            PlayDue(0);
        }
        bool diceLink;
        void ScoreBranch()
        {
            if(clips==null || reduced || route.Count==0 || gesture==Gesture.Spin)return;
            for(int i=0;i<route.Count-1;i++)
                if(i==0 || Leg>=.106f || i%2==0)At(BranchStart+(i+1)*Leg-.03f,i%2==0?clips.latch:clips.charm,.25f);
            At(BranchStart+route.Count*Leg-.045f,clips.arc,.34f);
        }
    }
}
