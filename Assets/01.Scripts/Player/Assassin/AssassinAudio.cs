using System.Collections.Generic;
using UnityEngine;

internal sealed partial class AssassinActor
{
    readonly Dictionary<string, AudioClip> sounds = new();
    int cutIndex, starIndex;
    internal bool HasSound { get; private set; }

    void BindSound()
    {
        if (sounds.Count > 0) return;
        foreach (var clip in Resources.LoadAll<AudioClip>("AssassinSfx"))
            sounds[clip.name] = clip;
        foreach (string key in new[] {
            "Unseal", "Step", "Veil", "Edge", "Retreat", "Land", "Whirl", "Kindle", "Flare",
            "Focus", "Cross", "Riposte", "Salute", "Down", "Cut1", "Cut2", "Cut3", "Star1",
            "Star2", "Ignite", "Deflect", "Break", "Hurt1", "Hurt2" })
            if (!sounds.ContainsKey(key)) return;
        HasSound = true;
    }

    // 명중음은 실제 피해 판정에서 한 번만 낸다. 동작 쪽에서는 준비와 발사만 담당한다.
    internal AudioClip Contact(bool star, bool magic)
    {
        AudioClip original = magic ? sounds["Ignite"] : star ?
            sounds[(starIndex++ & 1) == 0 ? "Star1" : "Star2"] :
            sounds[(cutIndex++ % 3) switch { 0 => "Cut1", 1 => "Cut2", _ => "Cut3" }];
        return host && host.Combo ? host.Combo.Voice(magic ? "Ignite" : star ? "Star" : "Cut", original) : original;
    }

    internal AudioClip Received(string key) => sounds[key == "Parry" ? "Deflect" : key];

    void SoundFrame(float last)
    {
        if (!ui || !HasSound) return;
        void AtFrame(int frame, string key, float gain)
        {
            if (last >= frame || age < frame) return;
            var combo = host ? host.Combo : null;
            if (combo && (key == "Land" || key == "Step" || (key == "Retreat" && !combo.Returning))) return;
            ui.PlayAccent(combo ? combo.Voice(key, sounds[key]) : sounds[key], gain);
        }
        switch (action)
        {
            case Move.Enter:
                AtFrame(5, "Unseal", .54f);
                AtFrame(46, "Step", .36f);
                break;
            case Move.Cut:
                AtFrame(3, "Veil", .71f);
                AtFrame(36, "Edge", .73f);
                AtFrame(66, "Retreat", .48f);
                AtFrame(89, "Land", .44f);
                break;
            case Move.Throw:
                AtFrame(28, "Whirl", .76f);
                break;
            case Move.Fire:
                AtFrame(17, "Kindle", .65f);
                AtFrame(36, "Flare", .68f);
                AtFrame(69, "Step", .32f);
                break;
            case Move.Focus:
                AtFrame(16, "Focus", .65f);
                break;
            case Move.Guard:
                AtFrame(12, "Cross", .63f);
                break;
            case Move.Hurt:
                AtFrame(59, "Step", .32f);
                break;
            case Move.Parry:
                // 12/26 전찬우 · 날이 지나가는 소리는 먼저, 충돌음은 실제 반격 시점에 한 번. AI 검토 시 사용자에게 공유.
                // AtFrame(RiposteFrame, "Riposte", .56f);
                if (point != default && age < RiposteFrame)
                    AtFrame(RiposteFrame - 5, "Edge", .46f);
                break;
            case Move.Victory:
                AtFrame(14, "Salute", .56f);
                break;
            case Move.Fall:
                AtFrame(69, "Step", .36f);
                AtFrame(90, "Down", .67f);
                break;
        }
    }
}
