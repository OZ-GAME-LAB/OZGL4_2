using System;
using GameLab.UI;
using UnityEngine;

namespace OZGL4.Monsters
{
    internal enum BernCue
    {
        Vesper, Vigil, Vanishing, Salute,
        Sword, Lance, Greatsword, Staff, Echo, Muster, Rout, Catch,
        Lunge, March, Heave, Cinder, Draw, Mend, Bind,
        Forehand, Backhand, Breach, Sting, Sunder, Ember,
        Steel, Rampart, Crags, Burn, Deflect, Solace, Pierce, Fissure
    }

    // 소리 길이는 실제 시간 기준이다. 배속은 예비 동작의 재생 시점에만 반영한다.
    [Serializable]
    public sealed class BernFoley
    {
        public AudioClip[] clips;
        public AudioSource[] channels;
        UiRoot root;
        int next;
        bool stopped;

        internal AudioClip Get(BernCue key) =>
            clips != null && (int)key < clips.Length ? clips[(int)key] : null;

        internal void Assign(UiRoot ui)
        {
            if (root == ui && root) return;
            Silence();
            root = ui;
            if (root && channels != null)
                foreach (var voice in channels)
                    if (voice) voice.outputAudioMixerGroup = root.voice ? root.voice.outputAudioMixerGroup : null;
        }

        float Level => root && !root.muted && root.style && root.style.sounds
            ? Mathf.Clamp01(root.volume) * root.style.sounds.volume : 0;

        internal void Update(bool paused)
        {
            if (!root || channels == null) return;
            float level = Level;
            foreach (var voice in channels)
            {
                if (!voice || !voice.clip) continue;
                if (level <= 0)
                {
                    voice.Stop();
                    voice.clip = null;
                    continue;
                }
                if (paused != stopped)
                {
                    if (paused) voice.Pause();
                    else voice.UnPause();
                }
                voice.volume = level;
            }
            stopped = paused;
        }

        internal void Play(BernCue key, float pitch = 1)
        {
            Accent(Get(key), pitch);
        }

        internal void Accent(AudioClip clip, float pitch = 1)
        {
            if (!clip || channels == null || channels.Length == 0 || stopped || Level <= 0) return;
            var voice = channels[next];
            if (!voice || !voice.isActiveAndEnabled) return;
            next = (next + 1) % channels.Length;
            voice.Stop();
            voice.clip = clip;
            voice.pitch = pitch;
            voice.volume = Level;
            voice.Play();
        }

        internal void Silence()
        {
            if (channels != null)
                foreach (var voice in channels)
                    if (voice && voice.clip)
                    {
                        voice.Stop();
                        voice.clip = null;
                    }
            next = 0;
            root = null;
            stopped = false;
        }
    }
}
