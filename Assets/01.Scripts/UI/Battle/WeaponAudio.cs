using System.Collections.Generic;
using UnityEngine;

namespace GameLab.UI
{
    // 캐릭터 휘두름과 몬스터 재질음은 공통 경로에서 낸다. 여기서는 장비 자체의 움직임만 담당한다.
    internal static class WeaponAudio
    {
        const string Path="GameLab/WeaponAudio";
        static Dictionary<string,AudioClip> sounds;
        internal static void Load()
        {
            if(sounds!=null && sounds.TryGetValue("Roll",out var test) && test)return;
            sounds=new Dictionary<string,AudioClip>();
            foreach(var clip in Resources.LoadAll<AudioClip>(Path))sounds[clip.name]=clip;
        }

        internal static AudioClip Clip(string key)
        {
            Load();
            return sounds.TryGetValue(key,out var clip)?clip:null;
        }

        internal static bool HasStrike(int id) => id is 11018 or 11019 or 11020 or 11021 or 11023 or 11024
            or 11025 or 11026 or 11027 or 11029 or 11030 or 11031 or 11034 or 12008 or 12010;

        internal static float ImpactBlend(int id)
        {
            if(!HasStrike(id) || sounds==null || sounds.Count==0)return 1;
            return id switch{11034=>.53f,11019 or 11023 or 11024 or 11029=>.64f,11031=>.82f,_=>.77f};
        }

        internal static AudioClip Contact(int id,int variant) =>
            Clip(id is 11024 or 11034 ? $"{id}_{variant}" : id.ToString());
    }
}
