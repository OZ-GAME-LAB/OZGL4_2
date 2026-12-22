using UnityEngine;

namespace GameLab.UI
{
    // One mono reel per costume. The five articulated costumes have longer latch and release cues.
    // Isolated sources let an interrupted phrase come to rest without cancelling a clasp or a charm.
    internal sealed class BagAcoustics : MonoBehaviour
    {
        internal enum Cue { Open, Close, Enter, Leave, Reply, Second, Third }
        const int Rate=24000, Short=21600, Long=34560, Window=240;
        readonly float[] action=new float[Short], utterance=new float[Long], amplitude=new float[Long/Window];
        AudioSource physical, throat, tail;
        AudioClip spare;
        const int Brush=6720;
        readonly float[] preview=new float[Brush];
        AudioClip rustle;
        float decay,gain,from;
        AudioClip bank, movement, syllables,open,close;
        const int OpenSamples=84000,CloseSamples=57600;
        float[] outward,inward;
        bool articulated;
        UiRoot root;
        string skin;
        float clock, nextReply, opening;
        bool vocal, responding;
        internal float Aperture=>opening;

        AudioSource Channel(){
            var s=gameObject.AddComponent<AudioSource>();
            s.playOnAwake=false;
            s.spatialBlend=0;
            s.loop=false;
            s.dopplerLevel=0;
            if(root.voice)s.outputAudioMixerGroup=root.voice.outputAudioMixerGroup;
            return s;
        }
        internal void Wear(UiRoot owner,string next){
            if(!physical){
                root=owner;
                physical=Channel();throat=Channel();tail=Channel();
                spare=AudioClip.Create("Release",Short,1,Rate,false);
                rustle=AudioClip.Create("Pick up",Brush,1,Rate,false);
                movement=AudioClip.Create("Clasp",Short,1,Rate,false);
                syllables=AudioClip.Create("Reply",Long,1,Rate,false);
            }
            if(skin==next)return;
            Rest();
            skin=next;
            vocal=skin!="release" && skin!="survivor";
            articulated=BagLook.ById(skin).Articulated;
            if(articulated && !open){
                open=AudioClip.Create("Unfurl",OpenSamples,1,Rate,false);
                close=AudioClip.Create("Retract",CloseSamples,1,Rate,false);
                outward=new float[OpenSamples];inward=new float[CloseSamples];
            }
            bank=Resources.Load<AudioClip>((articulated?BagRelief.Folder:BagLook.Path)+"voice_"+skin);
            if(bank&&(bank.frequency!=Rate||bank.channels!=1||bank.samples<ReplyStart+3*Long)){
                Debug.LogWarning($"Incompatible fitting room audio {skin}",this);bank=null;
            }
        }
        float Level=>root&&!root.muted&&root.style&&root.style.sounds&&root.voice?
            Mathf.Clamp01(root.volume)*Mathf.Clamp01(root.style.sounds.volume)*root.voice.volume:0;
        int ReplyStart=>articulated?OpenSamples+CloseSamples+2*Short:4*Short;
        internal bool Play(Cue kind,float offsetSeconds=0,bool browsing=false){
            if(!bank||!isActiveAndEnabled)return false;
            int n=(int)kind;
            bool reply=n>=4;
            if(reply&&Time.unscaledTime<nextReply)return false;
            int offset=reply?ReplyStart+(n-4)*Long:n*Short;
            var samples=reply?utterance:action;
            if(articulated&&!reply){
                offset=n switch {0=>0,1=>OpenSamples,_=>OpenSamples+CloseSamples+(n-2)*Short};
                if(n<2)samples=n==0?outward:inward;
            }
            // A card tap gets the short pick-up at the end of a classic reel.
            // Older reels still work, and the articulated mechanisms keep their own sound.
            bool pickup=browsing&&!reply&&!articulated&&bank.samples>=ReplyStart+3*Long+Brush;
            if(pickup){offset=ReplyStart+3*Long;samples=preview;}
            if(!bank.GetData(samples,offset))return false;
            if(!articulated&&!reply){
                if(physical.isPlaying){
                    (physical,tail)=(tail,physical);
                    (movement,spare)=(spare,movement);
                    from=gain;
                    decay=1;
                }
                gain=pickup?.48f:.64f;
            }else if(!reply)gain=.64f;
            var channel=reply?throat:physical;
            var clip=reply?syllables:pickup?rustle:articulated&&n<2?(n==0?open:close):movement;
            if(reply){
                // Track syllable energy, not character count. Leave a short silence at every breath.
                for(int i=0;i<amplitude.Length;i++){
                    float sum=0;
                    for(int j=i*Window;j<(i+1)*Window;j++)sum+=samples[j]*samples[j];
                    amplitude[i]=Mathf.SmoothStep(0,.95f,Mathf.InverseLerp(.017f,.228f,Mathf.Sqrt(sum/Window)));
                }
                clock=0;responding=vocal;
                nextReply=Time.unscaledTime+.35f;
            }
            channel.Stop();
            if(Level>0){
                clip.SetData(samples,0);channel.clip=clip;
                if(!reply&&articulated&&n<2)channel.timeSamples=Mathf.Clamp(Mathf.RoundToInt(offsetSeconds*Rate),0,samples.Length-1);
                channel.volume=Level*(reply?.58f:gain);
                channel.Play();
            }
            return true;
        }
        internal void StopReply(){
            if(throat)throat.Stop();
            responding=false;
            opening=0;
            nextReply=0;
        }
        void Rest(){
            if(physical)physical.Stop();
            if(tail)tail.Stop();
            decay=0;
            StopReply();
        }
        void OnDisable()=>Rest();
        internal void Step(float dt){
            if(!physical)return;
            if(decay>0){
                decay=Mathf.Max(0,decay-dt/.065f);
                tail.volume=Level*from*decay*decay;
                if(decay<=0)tail.Stop();
            }
            physical.volume=Level*gain;
            throat.volume=Level*.58f;
            if(!responding)return;
            clock+=dt;
            float t=throat.isPlaying?throat.timeSamples/(float)Rate:clock;
            float p=t*Rate/Window;
            int i=(int)p;
            float value=i<amplitude.Length-1?Mathf.Lerp(amplitude[i],amplitude[i+1],p-i):0;
            if(root.reduceMotion)value=0;
            opening=Mathf.Lerp(opening,value,1-Mathf.Exp(-dt*(opening<value?36:24)));
            if(t>=1.435f){opening=0;responding=false;}
        }
        void OnDestroy(){
            if(open)Destroy(open);if(close)Destroy(close);
            if(spare)Destroy(spare);if(rustle)Destroy(rustle);
            if(movement)Destroy(movement);
            if(syllables)Destroy(syllables);
        }
    }
}
