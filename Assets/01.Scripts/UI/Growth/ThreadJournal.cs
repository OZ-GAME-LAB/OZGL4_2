using System;
using System.Collections.Generic;

namespace GameLab.UI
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
        readonly Queue<(string id, int index, ThreadGrant grant)> pending = new();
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
            amounts = (long[])amounts.Clone()
        };

        internal long Amount(ThreadSource source) => amounts[(int)source];
        internal bool Pending => pending.Count != 0;
        internal ThreadGrant Last { get; private set; }
        internal int Revision { get; private set; }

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
            if (grant.Total > 0) pending.Enqueue(($"{run}:{loop}", floor, grant));
            return true;
        }

        internal bool Arena(int floor, int wins, Func<int> draw)
        {
            if (floor <= 0 || wins <= 0 || floor < arenaFloor || floor <= lastFloor ||
                (floor == arenaFloor && wins <= lastWin)) return false;
            arenaFloor = floor;
            lastWin = wins;
            pending.Enqueue(($"{run}:{loop}:{floor}", wins, new ThreadGrant(ThreadSource.Arena, 0, draw())));
            return true;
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
                    var (id, index, grant) = pending.Peek();
                    if (!wallet.Reward(id, index, grant.Source == ThreadSource.Arena, grant.Total)) return;
                    pending.Dequeue();
                    Earned += grant.Total;
                    amounts[(int)ThreadSource.Floor] += grant.Floor;
                    amounts[(int)grant.Source] += grant.Bonus;
                    Last = grant;
                    Revision++;
                }
            }
            finally { saving = false; }
        }
    }
}
