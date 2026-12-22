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
            pending.Enqueue(($"{run}:{loop}", floor, grant));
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
