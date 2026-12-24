using System.Linq;
using OZGL4.Save;

namespace GameLab.UI
{
    // 가방과 나눈 대화의 진행 상태를 판 저장에 담고 되돌린다
    internal sealed partial class BagStory
    {
        internal StorySave Capture() => new StorySave
        {
            active = true,
            read = read.ToArray(),
            answer = Answer,
            nextManaFight = NextManaFight,
            manaRemarks = ManaRemarks,
            nextPactFight = NextPactFight,
            pactSpoken = PactSpoken,
            trust = Trust,
            name = Name,
            middle = Middle ?? "",
            final = Final ?? "",
            gripped = Gripped,
            toldAtBridge = ToldAtBridge,
            waitAtGate = waitAtGate,
            resistedSword = ResistedSword,
            resistedPen = ResistedPen,
            survived = Survived
        };

        internal void Restore(StorySave save)
        {
            read.Clear();
            read.UnionWith(save.read);
            Answer = save.answer;
            NextManaFight = save.nextManaFight;
            ManaRemarks = save.manaRemarks;
            NextPactFight = save.nextPactFight;
            PactSpoken = save.pactSpoken;
            Trust = save.trust;
            Sign(save.name);
            // 아직 정해지지 않은 갈림길은 빈 글이 아니라 null 이어야 한다
            Middle = string.IsNullOrEmpty(save.middle) ? null : save.middle;
            Final = string.IsNullOrEmpty(save.final) ? null : save.final;
            Gripped = save.gripped;
            ToldAtBridge = save.toldAtBridge;
            waitAtGate = save.waitAtGate;
            ResistedSword = save.resistedSword;
            ResistedPen = save.resistedPen;
            Survived = save.survived;
        }
    }
}