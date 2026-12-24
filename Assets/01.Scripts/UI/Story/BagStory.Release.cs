using System.Collections.Generic;
using static GameLab.UI.BagFeeling;

namespace GameLab.UI
{
    internal sealed partial class BagStory
    {
        // 13층에서 고백을 미룬다. 앞주머니의 바늘과 대답하는 방법은 함께 보낸 층에서 온다.
        IEnumerable<Beat> ReleasePlan()
        {
            yield return Note("가방이 내 눈을 피했다.").Feel(Guilty).After(.64f);
            yield return Me("흑룡만 잡으면 되잖아. 다들 데리고 같이 내려오자.");
            yield return Bag("……응.",Guilty).Pause(.58f);
            yield return Bag("있잖아. 부탁 하나만 해도 돼?",Plead).Pause(.46f);
            yield return Me("뭔데?");
            yield return Bag("내 입 좀 꿰매 줘.",Drained).Pause(.63f);
            yield return Me("……뭐?");
            yield return Bag("바늘은 앞주머니에 있어.",Guilty);
            yield return Me("아니, 왜 갑자기?");
            yield return Bag("……",Guilty).Pause(.41f);
            yield return Bag("너 나 믿는다고 했잖아.",Plead).Pause(.61f);
            yield return Note("앞주머니에서 바늘을 꺼냈다.").After(.24f);
            yield return Me("근데 이러면 너 말 못 하잖아.");
            yield return Bag("응.",Listen).Pause(.25f);
            yield return Me("위험하면?");
            yield return Bag("……그땐 어떻게 하는지 알잖아.",Plead).Pause(.48f);
            yield return Note("툭, 툭.","vowPair").With(Gesture.SleeveSound).After(.21f);
            yield return Note("지퍼를 따라 한 땀씩 바늘을 옮겼다.","vowSew").After(.84f).Touch(Interaction.SewMouth);

            Final="release";
            var knot=Note("매듭을 짓고 나서야 가방이 눈을 떴다.","vowKnot").After(1.91f);
            knot.change=true;
            yield return knot;
        }

        // 쓰러진 뒤에는 주인공이 알 수 없는 사정을 독백으로 설명하지 않는다.
        IEnumerable<Beat> BreakSeam()
        {
            yield return Note("실밥 사이로 지퍼가 조금씩 벌어졌다.","vowStrain").After(.76f);
            yield return Note("툭, 툭.","vowWarn").With(Gesture.SleeveSound).After(.21f);
            yield return Note("검을 들고 뒤를 돌아봤다.","vowLook").After(.37f);
            yield return Say("나","……어디야?","vowLook");
            yield return Note("뒤엔 아무도 없었다.","vowLook").After(.29f);
            yield return Note("가방이 두 끈으로 제 입을 붙들고 있었다.","vowHold").After(.44f);
            yield return Note("","vowBurst");
            yield return Note("","vowRush");
            yield return Note("이빨이 닿기 직전, 가방이 몸을 틀었다.","vowTurn").After(.19f);
            yield return Note("가방이 옆구리로 나를 밀쳤다.","vowShove");
            yield return Note("뒷머리가 돌바닥에 부딪혔다.","vowFall").After(.91f);
            yield return Note("","vowDark");

            yield return Note("","vowStill");
            yield return Note("입 안쪽에서 별이 다시 뛰었다.","vowStar").After(.52f);
            yield return Note("가방은 두 끈으로 바닥을 짚고 버텼다.","vowDrag").After(.4f);
            yield return Note("그래도 거리는 자꾸 좁혀졌다.","vowSlip").After(.25f);
            yield return Note("","vowNear");
            yield return Note("왼쪽 끈이 버클 밑의 금실을 감았다.","vowCatch").After(.43f);
            yield return Note("","vowTear");
            yield return Note("금실이 끊어졌다.","vowOpen").After(.58f);
            yield return Note("풀린 옆구리에서 누군가 기어 나왔다.","vowFirst").After(.61f);
            yield return Note("한 사람, 또 한 사람.","vowMany").After(.74f);

            yield return Note("","vowHome");
            yield return Note("","vowNest");
            yield return Say("가방","미안해……","vowSorry").After(1.34f);
            yield return Note("","vowRest");
            yield return Say("수색대장","여기요! 여기 한 사람 더 있어요!","vowFound").After(.87f);
            yield return Note("사람들이 나를 들것에 실어 산길을 내려갔다.","vowCarry").After(.83f);

            yield return Note("눈을 떴을 때, 가방은 머리맡에 놓여 있었다.","bandage").After(.82f);
            yield return Note("","bandage").Touch(Reply);
            yield return Say("나","……가방아.","bandage").With(Gripped?Gesture.Hold:Gesture.None);
            yield return Note("","vowMend");
            yield return Say("나","빵 하나 주세요.","vowBread");
            yield return Note("이듬해 봄, 손가락 두 군데가 해져 장갑을 수선하러 갔다.","vowSpring");
            yield return Say("수선공","엄지 쪽도 손볼까요?","vowThumb");
            yield return Say("수선공","여기 한 땀이 삐뚤어졌는데.","vowCrooked");
            yield return Say("나","아뇨.","vowNo");
            yield return Say("나","거긴 그대로 둬 주세요.","vowKeep").Closing();
        }
    }
}
