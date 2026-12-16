using System;
using OZGL4.Monsters;

/// <summary>
/// 이번 판(런)의 골드 지갑. 몬스터의 골드 훔치기·돌려주기(IPartyGold)를 받는다.
/// 정식 런 상태(층·골드·경험치)가 생기면 그쪽으로 옮긴다.
/// </summary>
public sealed class RunGold : IPartyGold
{
    public int Gold { get; private set; }

    /// <summary>골드가 바뀜 (현재 골드)</summary>
    public event Action<int> Changed;

    public RunGold(int startGold = 0) => Gold = Math.Max(0, startGold);

    // 최대 amount 만큼 꺼내고 실제로 꺼낸 양을 돌려준다
    public int WithdrawUpTo(int amount)
    {
        int taken = Math.Min(Gold, Math.Max(0, amount));
        if (taken > 0)
        {
            Gold -= taken;
            Changed?.Invoke(Gold);
        }
        return taken;
    }

    // amount 만큼 넣는다
    public void Deposit(int amount)
    {
        if (amount <= 0) return;
        Gold += amount;
        Changed?.Invoke(Gold);
    }
}
