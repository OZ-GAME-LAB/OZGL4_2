using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace OZGL4.Monsters.Knights
{
    public enum Move { Hit, Cover, Double, Drain, Heal10, Taunt, Steal, Raise, Cleave, Order }
    public enum Kind { Physical, Magic, Buffer }

    public sealed class KnightSpec
    {
        public readonly string Code, Name, Model;
        public readonly int Id, Hp, Attack, ModelSource, StatSource;
        public readonly Kind Kind;
        public readonly bool Elite, Derived;
        public readonly ReadOnlyCollection<Move> Cycle;

        internal KnightSpec(int number, string name, int hp, int attack, int source, string model,
            params Move[] moves)
        {
            Code = "K" + number;
            Name = name;
            Model = "DarkKnight_" + model;
            Hp = hp;
            Attack = attack;
            Elite = source >= 22000;
            Id = (Elite ? 52100 : 52000) + number;
            ModelSource = source;
            // K5 uses the elite mage rig, but its action pool must be physical.
            StatSource = number == 5 ? 22001 : source;
            Kind = (Kind)(StatSource % 100 - 1);
            Derived = number == 5 || number == 7;
            Cycle = Array.AsReadOnly(moves);
        }
    }

    public sealed class KnightRoom
    {
        public readonly string Code;
        public readonly int Key, MinFloor;
        public readonly bool Elite, Map;
        public readonly ReadOnlyCollection<KnightSpec> Members;
        public readonly ReadOnlyCollection<int> Offsets;
        public bool Available(int floor, bool elite) => Map && Elite == elite && floor >= MinFloor && floor <= 13;

        internal KnightRoom(string code, int key, int minFloor, int[] ids, params int[] offsets)
        {
            Key = key;
            Code = code;
            Elite = key >= 62201;
            Map = minFloor > 0;
            MinFloor = minFloor;
            var members = ids.Select(i => KnightRoster.Find(i)).ToArray();
            Validate(members, offsets, Elite, Map);
            Members = Array.AsReadOnly(members);
            Offsets = Array.AsReadOnly(offsets);
        }

        public static void Validate(IReadOnlyList<KnightSpec> team, IReadOnlyList<int> offsets, bool elite, bool map)
        {
            if (team == null || offsets == null || team.Count < 2 || team.Count > (map ? 3 : 5)
                || offsets.Count != team.Count) throw new ArgumentException("기사 편성 정원 또는 시작 인덱스 수 오류");
            for (int i = 0; i < team.Count; i++)
                if (team[i] == null || offsets[i] < 0 || offsets[i] >= team[i].Cycle.Count)
                    throw new ArgumentException($"슬롯 {i} 또는 행동 순환 오류");
            if (team.Any(x => x.Elite) != elite ||
                team.Where(x => x.Elite || x.Cycle.Contains(Move.Heal10)).GroupBy(x => x.Id).Any(g => g.Count() > 1)
                || team.Count(x => x.Cycle.Contains(Move.Taunt)) > 1
                || team.Any(x => x.Code == "K1") && team.Any(x => x.Code == "K4"))
                throw new ArgumentException("방 등급, 중복 역할 또는 동시 보호·도발 오류");
        }
    }

    public static class KnightRoster
    {
        public static readonly ReadOnlyCollection<KnightSpec> All = Array.AsReadOnly(new[] {
            new KnightSpec(1,"방패 기사",42,4,21001,"Physical",Move.Cover,Move.Hit),
            new KnightSpec(7,"쾌검 기사",27,4,21001,"Physical",Move.Double),
            new KnightSpec(2,"마검사",24,5,21002,"Magic",Move.Drain,Move.Hit,Move.Hit),
            new KnightSpec(3,"치유 기사",24,3,21003,"Support",Move.Heal10,Move.Hit),
            new KnightSpec(4,"중장 기사",54,6,22001,"ElitePhysical",Move.Taunt,Move.Steal),
            new KnightSpec(5,"대검 기사",48,8,22002,"EliteMagic",Move.Raise,Move.Cleave,Move.Hit),
            new KnightSpec(6,"기사단장",36,5,22003,"EliteSupport",Move.Order,Move.Hit)
        });

        public static KnightSpec Find(int id) => All.FirstOrDefault(x => x.Id == id)
            ?? throw new ArgumentException("등록되지 않은 기사 " + id);

        public static readonly ReadOnlyCollection<KnightRoom> Rooms = Array.AsReadOnly(new[] {
            new KnightRoom("K01",61201,11,new[]{52001,52007},0,0),
            new KnightRoom("K02",61202,11,new[]{52001,52003,52002},0,0,2),
            new KnightRoom("K03",61203,11,new[]{52002,52007},0,0),
            new KnightRoom("K04",61204,11,new[]{52007,52003},0,0),
            new KnightRoom("KE1",62201,11,new[]{52106,52105},0,0),
            new KnightRoom("KE2",62202,11,new[]{52104,52105},0,2),
            new KnightRoom("KE3",62203,12,new[]{52106,52104,52105},0,1,2),
            new KnightRoom("KE4",62204,12,new[]{52105,52001,52002},0,0,2),
            new KnightRoom("KE5",62205,11,new[]{52104,52007,52002},0,0,0),
            new KnightRoom("KE6",62206,0,new[]{52001,52002,52105,52003,52106},0,0,0,0,0)
        });
        public static KnightRoom Room(int key) => Rooms.FirstOrDefault(x => x.Key == key)
            ?? throw new ArgumentException("등록되지 않은 기사 편성 " + key);
    }
}
