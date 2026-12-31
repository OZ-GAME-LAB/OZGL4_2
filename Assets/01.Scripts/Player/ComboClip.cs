using System;
using System.IO;
using System.IO.Compression;
using UnityEngine;

// 초당 60개의 원본 포즈를 보간한다. 각 타점에 멈췄을 때의 별도 복귀 동작이 이어서 들어 있다.
internal sealed class ComboClip
{
    internal readonly struct Strike
    {
        internal readonly int release, hit, hand, join, recovery, rest, ending;
        internal Strike(BinaryReader input, int end)
        {
            release = input.ReadInt16();
            hit = input.ReadInt16();
            hand = input.ReadInt16();
            join = input.ReadInt16();
            recovery = input.ReadInt16();
            rest = input.ReadInt16();
            ending = end;
        }
    }

    internal readonly struct Track
    {
        internal readonly string name;
        internal readonly int parent;
        readonly Vector3[] positions;
        readonly Quaternion[] rotations;

        internal Track(BinaryReader input, int count)
        {
            name = input.ReadString();
            parent = input.ReadInt16();
            int flags = input.ReadByte();
            positions = new Vector3[(flags & 1) != 0 ? 1 : count];
            rotations = new Quaternion[(flags & 2) != 0 ? 1 : count];
            for (int i = 0; i < positions.Length; ++i)
                positions[i] = new Vector3(input.ReadSingle(), input.ReadSingle(), input.ReadSingle());
            for (int i = 0; i < rotations.Length; ++i)
                rotations[i] = new Quaternion(input.ReadInt16(), input.ReadInt16(),
                    input.ReadInt16(), input.ReadInt16()).normalized;
        }

        internal Vector3 Position(float key)
        {
            if (positions.Length == 1) return positions[0];
            int i = (int)key;
            return Vector3.Lerp(positions[i], positions[Math.Min(i+1,positions.Length-1)], key-i);
        }

        internal Quaternion Rotation(float key)
        {
            if (rotations.Length == 1) return rotations[0];
            int i = (int)key;
            return Quaternion.Lerp(rotations[i], rotations[Math.Min(i+1,rotations.Length-1)], key-i);
        }
    }

    internal readonly int hero, hold, cycle;
    internal readonly float scale, distance;
    internal readonly Strike[] strikes;
    internal readonly Track[] tracks;
    readonly float[] phase;
    internal readonly AdventurerBow bow;

    internal float Phase(float key)
    {
        int i = (int)key;
        float from = phase[i], to = phase[Math.Min(i+1,phase.Length-1)];
        return to < from ? from : Mathf.Lerp(from,to,key-i);
    }

    ComboClip(BinaryReader input, int id, AttackStyle style)
    {
        if (input.ReadInt32() != 0x314D4243 || input.ReadByte() != id || input.ReadByte() != (int)style)
            throw new InvalidDataException("공격 모션과 캐릭터 구성이 다릅니다.");
        hero = id;
        hold = input.ReadByte();
        cycle = input.ReadByte();
        scale = input.ReadSingle();
        distance = input.ReadSingle();
        int bones = input.ReadInt16(), count = input.ReadInt16(), n = input.ReadByte();
        if (bones <= 0 || bones > 512 || count <= 0 || count > 4096 || cycle < 1 || n <= cycle || n > 32)
            throw new InvalidDataException("공격 모션 길이가 잘못되었습니다.");
        strikes = new Strike[n];
        int end = input.ReadInt16();
        for (int j=0; j<n; ++j)
        {
            var s = strikes[j] = new Strike(input, end);
            if (s.release < 0 || s.hit < s.release || s.join <= 0 || s.recovery < s.join ||
                (j>0 && s.release <= strikes[j-1].hit + strikes[j-1].join))
                throw new InvalidDataException("타격 순서를 확인하세요.");
            end += s.recovery+1;
        }
        if (end != count) throw new InvalidDataException("복귀 길이가 일치하지 않습니다.");
        if (hero == 3)
        {
            phase = new float[count];
            for (int i=0; i<count; i++) phase[i] = input.ReadSingle();
        }
        tracks = new Track[bones];
        for (int j=0; j<bones; j++)
        {
            tracks[j] = new Track(input,count);
            if (tracks[j].parent >= j || (j>0 && tracks[j].parent<0))
                throw new InvalidDataException("모션 관절 순서를 확인하세요.");
        }
        if (hero == 1 && style == AttackStyle.Ranged)
            bow = new AdventurerBow(input);
    }

    internal static string Resource(int id, AttackStyle style)
    {
        string name = style == AttackStyle.Melee ? "Blade" : style == AttackStyle.Ranged ? "Ranged" : "Magic";
        return $"Combo{id:00}{name}";
    }

    internal static ComboClip Load(int id, AttackStyle style)
    {
        var asset = Resources.Load<TextAsset>(Resource(id,style));
        return asset ? Decode(id,style,asset.bytes) : null;
    }

    internal static ComboClip Decode(int id, AttackStyle style, byte[] bytes)
    {
        try
        {
            using var source = new MemoryStream(bytes);
            using var gzip = new GZipStream(source,CompressionMode.Decompress);
            using var data = new MemoryStream();
            gzip.CopyTo(data);
            data.Position = 0;
            using var input = new BinaryReader(data);
            return new ComboClip(input,id,style);
        }
        catch (Exception error) when (error is IOException || error is InvalidDataException)
        {
            Debug.LogError($"{Resource(id,style)} {error.Message}");
            return null;
        }
    }
}
