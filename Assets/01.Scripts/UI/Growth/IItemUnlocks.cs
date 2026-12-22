namespace GameLab.UI
{
    // 김지웅 담당. 해금 대상이 아닌 기본 아이템은 항상 true.
    public interface IItemUnlocks
    {
        bool IsUnlocked(int itemId);
        bool TryGetPrice(int itemId, out long price);
        bool TryUnlock(int itemId, long expectedRevision, out string reason);
    }
}
