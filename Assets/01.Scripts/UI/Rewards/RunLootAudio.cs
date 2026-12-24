using System;
using UnityEngine;

namespace GameLab.UI
{
    [Serializable]
    public sealed class RunLootAudio
    {
        public enum Cue { Land,Lock,Open,Spill,Lift,Purse }
        public AudioClip[] clips;
        AudioClip[] palette;
        readonly float[] gains={.90f,.65f,.88f,.76f,.49f,.76f};
        readonly float[] next=new float[6];

        internal void Prepare()
        {
            if(palette!=null)return;
            palette=new AudioClip[gains.Length];
            for(int i=0;i<palette.Length;i++){
                palette[i]=Resources.Load<AudioClip>("GameLab/Reward/"+(Cue)i);
                if(!palette[i] && clips!=null && i<clips.Length)palette[i]=clips[i];
            }
        }

        internal void Play(UiRoot root,Cue cue,float gain=1)
        {
            if(!root || !root.voice || root.muted || root.volume<=0)return;
            Prepare();
            int k=(int)cue;
            if(!palette[k] || Time.unscaledTime<next[k])return;
            next[k]=Time.unscaledTime+.064f;
            root.voice.PlayOneShot(palette[k],root.style.sounds.volume*Mathf.Clamp01(root.volume)*gain*gains[k]);
        }
    }
}
