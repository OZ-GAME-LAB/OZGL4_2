using System;
using UnityEngine;
#if UNITY_EDITOR
using PlayerPrefs = OZGL4.Save.EditorGamePrefs;
#endif

namespace OZGL4.Growth
{
    // 재봉실과 구매 결과를 한 번에 저장. 구매 가능 여부와 단계 계산은 강화 담당.
    public sealed class ThreadWallet
    {
        const string Key = "GameLab.SewingThread.v1";

        [Serializable]
        sealed class Account
        {
            public int version;
            public long balance, revision;
            public string growth, mapId, arenaId;
            public int floor, win, adventurers;
            public AdventurerMastery[] mastery;
            public Account Copy() => (Account)MemberwiseClone();
        }

        static ThreadWallet shared;
        public static ThreadWallet Shared => shared ??= new ThreadWallet(
            PlayerPrefs.GetString(Key, ""), value => { PlayerPrefs.SetString(Key, value); PlayerPrefs.Save(); });

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache() => shared = null;

        readonly Action<string> save;
        Account current;
        public bool Available => current != null;
        public long Balance => current?.balance ?? 0;
        public long Revision => current?.revision ?? -1;
        public string GrowthSave => current?.growth ?? "";
        public event Action Changed;

        internal ThreadWallet(string data, Action<string> save)
        {
            this.save = save;
            if (string.IsNullOrEmpty(data)) current = new Account { version = 1 };
            else
            {
                try { current = JsonUtility.FromJson<Account>(data); }
                catch (ArgumentException) { current = null; }
                if (current == null || current.version != 1 || current.balance < 0 || current.revision < 0 ||
                    current.floor < 0 || current.win < 0)
                {
                    current = null;
                    Debug.LogError("재봉실을 불러오지 못해 저장을 중단했어요.");
                }
            }
        }

        // 각 계정에서 저장하되 성장 포인트를 재봉실 잔액과 섞지 않는다.
        // 한 직업의 잘못된 기록은 그대로 보관하고 나머지 직업과 재봉실을 정상적으로 읽는다.
        internal AdventurerMastery Mastery(int number)
        {
            var data = ReadEntry(number);
            return data.Valid ? data : default;
        }

        internal bool CanTrain(int number) => Available && OwnsAdventurer(number) && ReadEntry(number).Valid;

        AdventurerMastery ReadEntry(int number)
        {
            var all = current?.mastery;
            if (number < 1 || number > 6 || all == null || all.Length < number) return default;
            return all[number - 1];
        }

        internal bool Allocate(int number, long expected, MasteryRanks ranks)
        {
            var entry = ReadEntry(number);
            if (!Available || !OwnsAdventurer(number) || expected != Revision ||
                !entry.Valid || !ranks.Valid(entry.Points)) return false;
            entry.ranks = ranks;
            return SetMastery(number, entry);
        }

        internal bool Accrue(int number, string run, int loop, int floor, int xp)
            => Accrue(number, run, loop, floor, xp, out _);

        // 중복·만렙은 다시 받을 수 없다. 실제 저장에 실패한 경우만 대기열에 남긴다.
        internal bool Accrue(int number, string run, int loop, int floor, int xp, out bool retry)
        {
            retry = !Available;
            var entry = ReadEntry(number);
            if (!Available || !OwnsAdventurer(number) || !entry.Valid || !entry.Earn(run, loop, floor, xp)) return false;
            retry = !SetMastery(number, entry);
            return !retry;
        }

        bool SetMastery(int number, AdventurerMastery value)
        {
            var next = current.Copy();
            var old = current.mastery;
            next.mastery = new AdventurerMastery[Math.Max(6, old?.Length ?? 0)];
            old?.CopyTo(next.mastery, 0);
            next.mastery[number - 1] = value;
            return Commit(next);
        }

        public const int AdventurerPrice = 60;

        // 기존 계정에는 비트가 없으므로 모험가만 처음부터 사용 가능하다.
        public bool OwnsAdventurer(int number) => number == 1 ||
            (number is >= 2 and <= 6 && Available && (current.adventurers & (1 << number)) != 0);

        internal bool TryUnlockAdventurer(int number, long expectedRevision)
        {
            if (number is < 2 or > 6 || !Available || Revision != expectedRevision ||
                OwnsAdventurer(number) || Balance < AdventurerPrice) return false;
            var next = current.Copy();
            next.balance -= AdventurerPrice;
            next.adventurers |= 1 << number;
            return Commit(next);
        }

        // 편집 시작 때 읽은 버전과 비교. 무료 변경도 구매 결과와 함께 저장.
        public bool TrySpend(long cost, long expectedRevision, string growthSave)
        {
            if (!Available || expectedRevision != Revision || cost < 0 || cost > Balance ||
                string.IsNullOrWhiteSpace(growthSave)) return false;
            var next = current.Copy();
            next.balance -= cost;
            next.growth = growthSave;
            return Commit(next);
        }

        internal bool PrepareItems(bool cleared,bool played)
        {
            if(!Available || !OZGL4.Growth.GrowthSave.TryParse(GrowthSave,out var state))return false;
            if(state.migrated)return true;
            var next=current.Copy();
            int refund=ItemProgress.Migrate(state,cleared,played);
            if(next.balance>long.MaxValue-refund)return false;
            next.balance+=refund;
            next.growth=state.ToJson();
            return Commit(next);
        }

        internal bool Reward(string id, int index, bool arena, int amount)
        {
            if (!Available || string.IsNullOrEmpty(id) || index < 1 || amount < 1 ||
                amount > long.MaxValue - Balance) return false;
            var next = current.Copy();
            if (arena)
            {
                if (next.arenaId == id && next.win >= index) return false;
                next.arenaId = id;
                next.win = index;
            }
            else
            {
                if (next.mapId == id && next.floor >= index) return false;
                next.mapId = id;
                next.floor = index;
            }
            next.balance += amount;
            return Commit(next);
        }

        internal bool HasPayment(string run)
        {
            if (!Available || string.IsNullOrEmpty(run)) return false;
            string prefix = run + ":";
            return current.mapId?.StartsWith(prefix, StringComparison.Ordinal) == true ||
                current.arenaId?.StartsWith(prefix, StringComparison.Ordinal) == true ||
                current.mastery != null && Array.Exists(current.mastery, entry => entry.run == run);
        }

        // 마지막으로 지급한 층과 투기장 승수. 이어하는 판이 같은 보상을 다시 주지 않게 확인할 때 쓴다
        internal void ReadLastReward(out string mapId, out int floor, out string arenaId, out int win)
        {
            mapId = current?.mapId;
            floor = current?.floor ?? 0;
            arenaId = current?.arenaId;
            win = current?.win ?? 0;
        }

        bool Commit(Account next)
        {
            if (Revision == long.MaxValue) return false;
            next.revision++;
            try { save(JsonUtility.ToJson(next)); }
            catch (PlayerPrefsException e)
            {
                Debug.LogError("재봉실 저장 실패 · " + e.Message);
                return false;
            }
            current = next;
            Changed?.Invoke();
            return true;
        }
    }
}
