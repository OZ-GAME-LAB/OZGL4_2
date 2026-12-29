using System.Collections.Generic;
using static GameLab.UI.BagFeeling;

namespace GameLab.UI
{
    internal sealed partial class BagStory
    {
        IEnumerable<Beat> Friendship()
        {
            yield return Me("……너 처음부터 나도 먹으려고 했어?");
            yield return Bag("응.",Guilty).Pause(.68f);
            yield return Say("가방","흑룡을 쓰러뜨릴 만큼 강한 영혼이 필요하댔어.","lastOrder").After(.4f);
            yield return Say("가방","너까지 삼키면…… 내 주인이 다시 살아난다고.","lastOrder");

            yield return Note("오른쪽 끈이 내 손목에 닿았다.").With(Gesture.BrushWrist).Feel(Hesitate);
            yield return Me("손대지 마.");
            yield return Note("끈이 뒤로 움츠러들었다.").With(Gesture.DrawBack).Feel(Startle);
            yield return Me("사람들부터 꺼내. 지금.");
            yield return Note("한동안 대답이 없었다.").Feel(Guilty).After(1.08f);
            yield return Bag("……왼쪽 버클 밑에 금실이 있어.",Guilty).Pause(.31f);
            yield return Bag("그걸 풀면 다들 나올 수 있어.",Drained);
            yield return Note("버클이 천천히 들렸다.","goldLift").After(.58f).Touch(Interaction.OpenSide);

            yield return Note("금실을 당겼다. 옆구리가 한 땀, 두 땀 풀렸다.","goldPull").After(.58f);
            yield return Note("툭, 툭.","goldAlarm").With(Gesture.SleeveSound).Feel(Worried).After(.44f);
            yield return Say("나","왜? 무슨 일이야?","goldAlarm");
            yield return Note("주위를 두리번거렸다.","goldAlarm").Feel(Drained);
            yield return Say("가방","아…… 미안. 나도 모르게……","goldFalter").After(.52f);
            yield return Note("목소리가 잦아들었다.","goldFade").Feel(Faint).After(1.14f);
            yield return Say("나","야, 너 왜 그래?","goldQuiet").Feel(EyesShut);
            yield return Say("가방","……","goldQuiet").Feel(EyesShut).After(.45f);
            yield return Say("나","야.","goldQuiet").Feel(EyesShut).After(.13f);
            yield return Say("나","정신 차려.","goldQuiet").Feel(EyesShut);

            yield return Note("금실을 놓았다.","goldLoose").Feel(EyesShut).After(.29f);
            yield return Note("앞주머니에서 내 장갑을 기워 줬던 바늘을 꺼냈다.","goldLoose").Feel(EyesShut);
            yield return Note("풀린 두 땀을 도로 꿰맸다.","goldMend").Feel(EyesShut).After(1.44f);
            yield return Note("한참이 지났다.","goldWake").Feel(Awaken).After(3.04f);
            yield return Say("나",heroLines.wakeFriend,"goldWake").After(.21f);
            yield return Say("나","아까 어떻게 된 거야?","goldWake").Feel(Watch).After(.25f);
            yield return Say("가방","……","goldWake").Feel(Guilty).After(.44f);
            yield return Say("가방","그 금실을 끝까지 풀면…… 난 죽어.","goldWake").Feel(Drained).After(.21f);
            yield return Say("나","……","goldWake").Feel(Flinch).After(.46f);
            yield return Say("나","다른 방법은 없어?","goldWake").Feel(Worried).After(.19f);
            yield return Say("가방","……","goldWake").Feel(Hesitate).After(.49f);
            yield return Bag("네가 흑룡을 잡으면……",Drained).Pause(.22f);
            yield return Bag("내가 널 잡아먹으려고 할 거야.",Guilty);
            yield return Me("……뭐?");
            yield return Bag("그때만 안주머니가 열려.",Guilty);
            yield return Bag("안쪽에 별이 수놓여 있어. 그걸 뜯어 줘.",Listen);
            yield return Bag("그러면 다들 나올 수 있어.",Listen);
            yield return Me("너는 어떻게 되는데?");
            yield return Bag("죽지 않아……",AdmitFear).Pause(.49f);
            yield return Me("내가 널 어떻게 믿어? 그 사람들도 널 믿었잖아.");
            yield return Note("아까 그 금실 끝이 내 손바닥에 닿았다.","rightPalm").After(.57f);
            yield return Say("가방","이걸 네 손에 묶어.","rightPalm").After(.41f);
            yield return Say("나","……내가 당길 수도 있잖아.","rightPalm").After(.32f);
            yield return Say("가방","응.","rightPalm").After(.61f);

            Final="bread";
            var bound=Note("오른손 검지에 금실을 묶었다.").After(.34f);
            bound.change=true;
            yield return bound;
        }

        IEnumerable<Beat> OnMyBack()
        {
            yield return Note("돌문에서부터 손잡이만 쥐고 오느라 손가락이 뻐근했다.");
            yield return Me("어깨끈 좀 줘.");
            yield return Bag("……나 다시 메려고?",Plead).Pause(.66f);
            yield return Me("그럼 내 뒤는 누가 봐?");
            yield return Note("두 팔을 끼우자 끈이 어깨에 꼭 맞게 조여 왔다.","sorryBack").After(.92f);
        }

        IEnumerable<Beat> FriendshipEnding()
        {
            yield return Say("가방","빨리, 별 자수를 뜯어!","feast").After(1.33f);
            yield return Say("가방","더는 못 버텨……!","feast").Touch(Interaction.TearStar);
            yield return Note("별이 뜯겨 나간 자리로 손 하나가 불쑥 나왔다.","holdOpen").After(.36f);
            yield return Note("안주머니가 뒤집혀 바닥까지 펼쳐졌다.","seam").With(Cue.Door).After(.3f);
            yield return Note("안감을 딛고 사람들이 하나둘 걸어 나왔다.","door").After(.38f);
            yield return Note("그제야 금실을 감은 오른손을 폈다.","letGold").After(.81f);
            yield return Note("장부를 펴고 이름을 불렀다. 맨 끝 이름까지 대답이 돌아왔다.","rollCall");

            yield return Bag("저기…… 잠깐만.",Guilty).Pause(.8f);
            yield return Say("가방","집에 데려다준다고 해 놓고…… 내가 가뒀어.","dawn");
            yield return Say("가방","미안해.","dawn").After(.92f);
            yield return Note("맨 뒤에 있던 사람이 잠깐 멈췄다. 돌아보지는 않았다.","dawn").After(.66f);
            if(Read(10)){
                yield return Say("수색대원","대장님! 이쪽이에요!","welcome");
                yield return Note("발목에 붕대를 감은 대원 곁에 흰 천이 나부꼈다.","welcome");
            }
            else yield return Note("마지막 사람이 다리 쪽으로 내려갔다.","roadHome").After(.43f);

            yield return Bag("……툭, 툭.",Plead).Pause(.77f);
            yield return Me("너 방금 그거 입으로 했어?");
            yield return Bag("응. 이제 끈이 안 움직여.",Drained);
            yield return Note("손바닥 위의 별은 더 이상 뛰지 않았다.","stillStar").After(.52f);
            yield return Bag("내 마력은 그 별에서 나왔거든.",Listen);
            yield return Me("……알고 있었어?");
            yield return Bag("응.",Warm).Pause(.51f);
            yield return Note(Gripped?"손잡이를 한 번 길게 쥐어 줬다.":"가방을 세 번 두드렸다.").Touch(Reply);
            yield return Bag("……나도 같이 가도 돼?",Plead).Pause(.72f);
            yield return Note("가방을 다시 둘러멨다.").With(Gesture.Buckle).After(.46f);

            yield return Say("나","빵 두 개 주세요.","bakery").After(.58f);
            yield return Note("가방이 동전 하나를 툭 뱉었다.","bakery").With(Gesture.Coin).After(.38f);
            // 말없이 한 번 떼어 내고 끝낸다. 다음 장면의 대사를 기다리지 않는다.
            yield return Note("","bothEnds").Closing();
        }
    }
}
