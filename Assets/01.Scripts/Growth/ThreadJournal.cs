using System;
using System.Collections.Generic;
using OZGL4.Save;

namespace OZGL4.Growth
{
    internal enum ThreadSource { Floor, Event, Elite, Boss, Arena }

    internal readonly struct ThreadGrant
    {
        internal readonly ThreadSource Source;
        internal readonly int Floor, Bonus;
        internal int Total => Floor + Bonus;
        internal ThreadGrant(ThreadSource source, int floor, int bonus)
        {
            Source = source;
            Floor = floor;
            Bonus = bonus;
        }

        internal string Reason => Source switch
        {
            ThreadSource.Event => "이벤트",
            ThreadSource.Elite => "엘리트",
            ThreadSource.Boss => "보스",
            ThreadSource.Arena => "투기장",
            _ => "층 완료"
        };
    }

    // 표시 대기와 저장 재시도를 분리. 다음 판에는 기록만 초기화
    internal sealed class ThreadJournal
    {
        readonly Queue<PendingGrant> pending = new();
        readonly long[] amounts = new long[5];
        readonly string run = Guid.NewGuid().ToString("N");
        int loop, lastFloor, arenaFloor, lastWin;
        bool saving;
        internal int Completed { get; private set; }
        internal long Earned { get; private set; }
        internal int Loop => loop;
        internal string RunId => run;

        internal ThreadJournal() { }

        // 저장된 판의 기록을 잇는다. 저장 뒤에 재봉실을 받은 층은 재봉실 쪽 기록에 맞춰 다시 주지 않는다
        internal ThreadJournal(OZGL4.Save.ThreadSave save, ThreadWallet wallet)
        {
            run = save.run;
            loop = save.loop;
            lastFloor = save.lastFloor;
            arenaFloor = save.arenaFloor;
            lastWin = save.lastWin;
            Completed = save.completed;
            Earned = save.earned;
            for (int i = 0; i < amounts.Length && i < save.amounts.Length; i++) amounts[i] = save.amounts[i];

            if (save.pending != null)
                foreach (var item in save.pending) pending.Enqueue(item);

            wallet.ReadLastReward(out string mapId, out int floor, out string arenaId, out int win);
            if (Matches(mapId, 2, out var map))
            {
                Advance(map[0]);
                if (map[0] == loop) lastFloor = Math.Max(lastFloor, floor);
            }
            if (Matches(arenaId, 3, out var match))
            {
                Advance(match[0]);
                if (match[0] == loop && match[1] >= arenaFloor)
                {
                    lastWin = match[1] > arenaFloor ? win : Math.Max(lastWin, win);
                    arenaFloor = match[1];
                }
            }

            void Advance(int to)
            {
                if (to <= loop) return;
                loop = to;
                lastFloor = arenaFloor = lastWin = 0;
            }
        }

        // 오래된 지도에 더 최신의 보상 기록만 저장됐을 수 있다. 종류마다 시간 순서와 지급 상한을 확인한다.
        internal static bool ValidPending(RunSaveData save, int floors)
        {
            var state = save.threads;
            if (state.pending == null || state.pending.Length == 0) return true;
            return save.endless && ValidPayments(state, floors, Math.Max(save.loop, state.loop),
                save.practice ? 0 : save.adventurer);
        }

        internal static bool ValidPayments(ThreadSave state, int floors, int rounds, int adventurer)
        {
            if (state?.pending == null || state.amounts == null || state.loop < 0 ||
                string.IsNullOrEmpty(state.run) || state.run.Contains(":")) return false;
            // 금실은 처음 10개에서 세 번 연속 성공하면 15 → 23 → 35개가 된다.
            const int maxRoadThreads = 35;
            var last = new (int round, int floor, int win)[3];
            foreach (var grant in state.pending)
            {
                if (grant.loop < 1 || grant.loop > rounds ||
                    grant.floor < 1 || grant.floor > floors || grant.win is < 0 or > 3) return false;
                bool experience = grant.xp != 0;
                bool arena = grant.win != 0;
                if (experience)
                {
                    if (grant.adventurer is < 1 or > 6 || grant.adventurer != adventurer ||
                        grant.xp is < 1 or > OZGL4.Growth.AdventurerMastery.MaxXp ||
                        arena || grant.basic != 0 || grant.bonus != 0 || grant.source != 0) return false;
                }
                else if (grant.adventurer != 0 || grant.bonus is < 0 or > 1000000 ||
                    grant.source < 0 || grant.source > (int)ThreadSource.Arena ||
                    arena != (grant.source == (int)ThreadSource.Arena) ||
                    (arena ? grant.basic != 0 || grant.bonus == 0 :
                        grant.basic != 1 && !(grant.basic == 0 && grant.source == (int)ThreadSource.Event &&
                            grant.bonus is >= 1 and <= maxRoadThreads))) return false;
                int kind = experience ? 2 : arena ? 1 : 0;
                var key = (grant.loop, grant.floor, grant.win);
                if (key.CompareTo(last[kind]) <= 0) return false;
                last[kind] = key;
            }
            return true;
        }

        // 지급 번호가 이 판의 것이면 뒤에 붙은 회차와 층을 숫자로 돌려준다
        bool Matches(string id, int parts, out int[] numbers)
        {
            numbers = new int[parts - 1];
            var split = (id ?? "").Split(':');
            if (split.Length != parts || split[0] != run) return false;
            for (int i = 0; i < numbers.Length; i++)
                if (!int.TryParse(split[i + 1], out numbers[i])) return false;
            return true;
        }

        internal OZGL4.Save.ThreadSave Capture() => new OZGL4.Save.ThreadSave
        {
            run = run,
            loop = loop,
            lastFloor = lastFloor,
            arenaFloor = arenaFloor,
            lastWin = lastWin,
            completed = Completed,
            earned = Earned,
            amounts = (long[])amounts.Clone(),
            pending = pending.ToArray()
        };

        internal long Amount(ThreadSource source) => amounts[(int)source];
        internal bool Pending => pending.Count != 0;
        internal ThreadGrant Last { get; private set; }
        internal int Revision { get; private set; }
        internal int SaveRevision { get; private set; }

        void Enqueue(PendingGrant item)
        {
            pending.Enqueue(item);
            SaveRevision++;
        }

        internal void Experience(int number, int round, int floor, int xp)
        {
            if (number is < 1 or > 6 || round < 1 || floor < 1 || xp <= 0) return;
            foreach (var item in pending)
                if (item.xp > 0 && item.loop == round && item.floor == floor) return;
            Enqueue(new PendingGrant { loop = round, floor = floor, adventurer = number,
                xp = Math.Min(xp, OZGL4.Growth.AdventurerMastery.MaxXp) });
        }

        internal void NextMap()
        {
            loop++;
            lastFloor = arenaFloor = lastWin = 0;
        }

        internal bool Floor(int floor, Func<ThreadGrant> draw)
        {
            if (floor <= lastFloor) return false;
            var grant = draw();
            lastFloor = floor;
            Completed++;
            // 금실 실패도 완료한 층이다. 0개는 지갑의 지급 대기열에 넣지 않는다.
            if (grant.Total > 0) Enqueue(new PendingGrant { loop = loop, floor = floor,
                source = (int)grant.Source, basic = grant.Floor, bonus = grant.Bonus });
            return true;
        }

        internal bool CanCountWin(int floor, int wins) => floor > lastFloor && wins > 0 &&
            (floor > arenaFloor || floor == arenaFloor && wins > lastWin);

        internal bool Arena(int floor, int wins, Func<int> draw)
        {
            if (!CanCountWin(floor, wins)) return false;
            arenaFloor = floor;
            lastWin = wins;
            int amount = draw();
            if (amount > 0) Enqueue(new PendingGrant { loop = loop, floor = floor,
                win = wins, source = (int)ThreadSource.Arena, bonus = amount });
            else SaveRevision++;
            return true;
        }

        // 지갑 저장 직후 판 저장이 중단되면, 앞서 지급된 항목은 집계만 복구한다.
        bool AlreadyPaid(ThreadWallet wallet, PendingGrant item)
        {
            wallet.ReadLastReward(out var mapId, out int floor, out var arenaId, out int win);
            if (item.win == 0)
                return Matches(mapId, 2, out var map) &&
                    (map[0] > item.loop || map[0] == item.loop && floor >= item.floor);
            return Matches(arenaId, 3, out var match) && (match[0] > item.loop ||
                match[0] == item.loop && (match[1] > item.floor || match[1] == item.floor && win >= item.win));
        }

        // 실패한 저장은 같은 금액으로 순서대로 재시도
        internal void Flush(ThreadWallet wallet)
        {
            if (saving || wallet == null || !wallet.Available) return;
            saving = true;
            try
            {
                while (pending.Count > 0)
                {
                    var item = pending.Peek();
                    if (item.xp > 0)
                    {
                        if (!wallet.Accrue(item.adventurer, run, item.loop, item.floor, item.xp, out bool retry)
                            && retry) return;
                    }
                    else
                    {
                        var grant = new ThreadGrant((ThreadSource)item.source, item.basic, item.bonus);
                        bool arena = grant.Source == ThreadSource.Arena;
                        string id = arena ? $"{run}:{item.loop}:{item.floor}" : $"{run}:{item.loop}";
                        if (!AlreadyPaid(wallet, item) &&
                            !wallet.Reward(id, arena ? item.win : item.floor, arena, grant.Total)) return;
                        Earned += grant.Total;
                        amounts[(int)ThreadSource.Floor] += grant.Floor;
                        amounts[(int)grant.Source] += grant.Bonus;
                        Last = grant;
                        Revision++;
                    }
                    pending.Dequeue();
                    SaveRevision++;
                }
            }
            finally { saving = false; }
        }
    }
}
