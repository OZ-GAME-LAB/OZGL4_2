using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

internal sealed partial class PlayerCombo
{
    // 무기 소리만 타수에 맞춰 바꾼다. 몬스터 재질음, 피격음, 그로기는 전투 쪽에서 그대로 재생한다.
    readonly Dictionary<int, Dictionary<(int, string), AudioClip>> voices = new();
    Dictionary<(int, string), AudioClip> activeVoices;

    internal AudioClip Voice(string key, AudioClip original)
    {
        if (!original || activeVoices == null) return original;
        return activeVoices.TryGetValue((index, key), out var variant) && variant ? variant : original;
    }

    void PickVoices()
    {
        int id = clip.hero * 10 + (int)Style;
        if (voices.TryGetValue(id, out activeVoices)) return;
        CacheSounds(id, clip, Resources.Load<AudioClip>("ComboVoice" + id));
        voices.TryGetValue(id, out activeVoices);
    }

    void CacheSounds(int id, ComboClip motionClip, AudioClip bank)
    {
        if (voices.ContainsKey(id)) return;
        var data = Resources.Load<TextAsset>("ComboVoices");
        if (!bank || !data ||
            bank.loadType != AudioClipLoadType.DecompressOnLoad || bank.frequency != 48000 || bank.channels != 2)
            return;

        // 원본을 미리 읽지 않는 설정에서도 첫 타 전에 소리 데이터를 준비한다.
        if (bank.loadState == AudioDataLoadState.Unloaded && !bank.LoadAudioData()) return;
        if (bank.loadState != AudioDataLoadState.Loaded) return;
        var clips = new Dictionary<(int, string), AudioClip>();
        // 앞뒤 여백을 빼고 잘라 두면 다음 공격을 시작해도 PlayOneShot의 꼬리가 남는다.
        try
        {
            using var stream = new MemoryStream(data.bytes);
            using var reader = new BinaryReader(stream);
            if (reader.ReadUInt32() != 0x31415743) return;
            while (stream.Position < stream.Length)
            {
                int group = reader.ReadByte(), count = reader.ReadByte();
                for (int i = 0; i < count; i++)
                {
                    int step = reader.ReadByte();
                    string key = reader.ReadString();
                    int start = reader.ReadInt32(), length = reader.ReadInt32();
                    if (id != group) continue;
                    if (step >= motionClip.strikes.Length || start < 0 || length <= 0 || length > 220000 ||
                        start > bank.samples - length) throw new InvalidDataException("ComboVoices");
                    var samples = new float[length * 2];
                    if (!bank.GetData(samples, start)) continue;
                    var part = AudioClip.Create($"Combo/{motionClip.hero}/{id%10}/{step}/{key}", length, 2, 48000, false);
                    if (part.SetData(samples, 0)) clips.Add((step, key), part);
                    else Destroy(part);
                }
                if (id == group) break;
            }
        }
        catch (IOException e) { Debug.LogWarning(e.Message, this); }
        if (clips.Count > 0) voices.Add(id,clips);
    }

    void OnDestroy()
    {
        foreach (var bank in voices.Values)
            foreach (var part in bank.Values)
                if (part) Destroy(part, part.length + .1f);
    }
}
