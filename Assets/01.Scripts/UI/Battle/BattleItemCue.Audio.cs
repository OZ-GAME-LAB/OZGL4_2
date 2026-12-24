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
        }
        readonly Note[] notes=new Note[28];
        int notesLeft;
        void PlayDue(float now)
        {
            for(int i=0;i<notesLeft;){
                var note=notes[i];
                if(note.time>now){i++;continue;}
                root.PlayAccent(note.clip,note.gain);
                notes[i]=notes[--notesLeft];
            }
        }
        void At(float t,AudioClip clip,float gain)
        {
            if(clip && notesLeft<notes.Length)notes[notesLeft++]=new Note{time=reduced?Min(t,.145f):t,clip=clip,gain=gain};
        }
        void Score(AudioClip fallback)
        {
            notesLeft=0;
            var s=clips;
            if(s==null){if(fallback)root.Play(fallback);return;}
            float hit=ContactAt;
            bool contact = Impacts?.HasWeaponAudio == true;
            var key=entry.source.Record.Effect;
            if(gems.Count>0)At(.052f,diceLink?s.die:s.bell,diceLink?.39f:.26f);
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
                    At(exchangeShot?Launch*.21f:0,bow?s.draw:s.lockBolt,bow?.34f:.53f);
                    At(Launch-(exchangeShot?.003f:.03f),bow?s.bow:s.crossbow,.94f);
                    if(passageTime>0)
                        At(passageTime-.034f,passage switch{
                            ItemLinks.Passage.Burn=>s.ember,ItemLinks.Passage.Stagger=>s.arc,_=>s.gust},.49f);
                    if (!contact) At(hit,s.arrowHit,.86f);
                    break;
                case Gesture.Guard:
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
