using System;

// 12/19 전찬우 · 처치 수 기준으로 피해, 이름, 외형 동기화 · AI 확인 시 사용자에게 변경 안내
public static class Gauntlet
{
    public const int Id=11017, IronKills=2, MaxKills=6, FinalPower=20, FadedShard=13014;
    public const string FinalName="무한의 건틀렛";
    // 붉은색, 파란색, 초록색, 무색 순으로 흡수
    public static int Socket(int id)=>id switch{13002=>0,13003=>1,13004=>2,FadedShard=>3,_=>-1};
    static readonly int[] damage={3,4,6,7,8,9,18};

    public static int Power(int kills)=>damage[Math.Clamp(kills,0,MaxKills)];
    public static string Name(int kills)=>kills>=MaxKills ? "기사의 맹세" : kills>=IronKills ? "철제 권갑" : "누더기 장갑";
    public const int SnapMana=3;
    public static int ChargedPower(int mana)=>mana<=0 ? 0 : mana<SnapMana ? 10*mana : FinalPower+8*(mana-2);
    public static bool Evolves(int kills)=>kills is IronKills or MaxKills;
    public static string Progress(int power)
    {
        if(power==FinalPower)return "성장 완료";
        int count=Array.IndexOf(damage,power);
        return count==MaxKills ? "성장 완료" : count<0 ? "직접 처치로 성장" : $"직접 처치 {count}/{MaxKills}";
    }
}
