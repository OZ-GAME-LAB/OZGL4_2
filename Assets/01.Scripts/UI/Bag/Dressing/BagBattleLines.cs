namespace GameLab.UI
{
    // 스킨마다 첫 대답만 고유하다. 그 뒤 두 대답과 체력·마나 반응은 같은 말투끼리 쓴다.
    internal sealed class BagBattleLines
    {
        readonly string[] empty,hurt;
        readonly string second,third;

        BagBattleLines(string[] empty,string[] hurt,string second,string third)
        {
            this.empty=empty;
            this.hurt=hurt;
            this.second=second;
            this.third=third;
        }

        internal string Empty(int n)=>empty[n%empty.Length];
        internal string Hurt(int n)=>hurt[n%hurt.Length];
        internal string Reply(int n,string first)=>(n%3) switch{0=>first,1=>second,_=>third};

        static readonly BagBattleLines Common=new(
            new[]{"마나? 바닥까지 뒤져 봤어.","하나 남았… 아, 단추네.","탈탈 털어도 안 나와."},
            new[]{"잠깐. 숨 좀 골라.","내 끈 잡아. 꽉.","야, 나 봐. 괜찮아?"},
            "뭐 찾는데? 내가 뒤져 볼게.","왜? 내 얼굴에 뭐 묻었어?");

        static readonly BagBattleLines Wry=new(
            new[]{"흔들어 봐. 소리도 안 나.","남은 건 부스러기뿐이야.",Common.Empty(1)},
            new[]{"잠깐. 나 좀 꽉 잡아.","야, 내 농담은 이따 들어.",Common.Hurt(2)},
            "나 지금 되게 진지한 얼굴인데.","또 나야? 저쪽도 좀 봐 줘.");

        static readonly BagBattleLines Caring=new(
            new[]{"마나는 다 썼어. 좀 쉬자.","혹시 몰라서 안감까지 봤어.",Common.Empty(0)},
            new[]{"어깨에 힘 빼. 나 안 떨어져.","천천히 숨 쉬어. 나도 같이 쉴게.",Common.Hurt(0)},
            "끈 안 쓸려? 아까부터 신경 쓰여서.","손 시려? 내 안은 따뜻해.");

        static readonly BagBattleLines Brave=new(
            new[]{"마나 끝. 내가 두 번 확인했어.","마지막 한 칸까지 다 썼어.",Common.Empty(2)},
            new[]{Common.Hurt(1),"고개 들어. 내가 옆에 있어.",Common.Hurt(0)},
            "어깨 펴. 난 안 무거워.","내가 볼게. 넌 숨부터 골라.");

        static readonly BagBattleLines Soft=new(
            new[]{"마지막 한 방울도 썼네.","깊은 데까지 뒤져 봤어. 없어.",Common.Empty(0)},
            new[]{"내 목소리 들려? 나 여기 있어.","힘들면 내 쪽으로 기대.",Common.Hurt(0)},
            "네 심장 소리, 여기까지 들려.","이렇게 가까이서 보니까 좋네.");

        static readonly BagBattleLines Cold=new(
            new[]{"마나는 없어. 손은 떨리네.","벌써 다 썼네. 아쉽게.",Common.Empty(2)},
            new[]{"눈 감지 마. 내 눈 봐.","아직은 안 돼. 손 줘 봐.",Common.Hurt(1)},
            "네 손이 먼저 움직이던데?","쉿. 네 숨소리부터 들려.");

        // 꾸미기와 같은 문장은 원문을 참조한다. 한 땀과 왼손의 지문은 소리 내어 읽지 않는다.
        internal static (BagBattleLines voice,string first) For(BagLook look)=>look?.id switch{
            "release" or "survivor"=>(null,null),
            "base"=>(Wry,look.quips[0]),
            "bread"=>(Caring,"이기면 네가 먼저 골라. 바삭한 쪽도 돼."),
            "hunger"=>(Cold,look.quips[2]),
            "void"=>(Cold,look.quips[1]),
            "bin"=>(Wry,"난 찌그러져도 펴면 돼. 넌 조심해."),
            "dragon"=>(Brave,look.quips[1]),
            "wood"=>(Wry,look.quips[1]),
            "stars"=>(Soft,"네 눈에 별이 둘 떴어. 내 눈엔 하나야."),
            "shroom"=>(Caring,look.quips[0]),
            "oven"=>(Caring,"끝나면 손 녹여. 아직 따뜻해."),
            "loom"=>(Caring,look.quips[0]),
            "bell"=>(Brave,"네 발소리는 알아. 안 돌아봐도 돼."),
            "left"=>(Brave,"나 깜빡일 때만 네가 좀 봐 줘."),
            "oak"=>(Caring,"자꾸 손에 잡히지? 도토리야."),
            "moon"=>(Soft,look.quips[1]),
            "scale"=>(Brave,"이 흠집? 네 대신 맞은 자리야."),
            "sun"=>(Wry,"왕관 삐뚤어졌어? 이래야 잘 보여."),
            "letter"=>(Wry,"이겨서 돌아왔다고 쓸까? 아직 일러?"),
            "watch"=>(Wry,look.quips[1]),
            "eclipse"=>(Soft,look.quips[2]),
            "light"=>(Caring,look.quips[2]),
            "dark"=>(Cold,look.quips[0]),
            "myth"=>(Soft,"손 떨리는 거 다 보여. 잔에 물결이 져."),
            "cosmos"=>(Soft,look.quips[0]),
            "witch"=>(Wry,look.quips[0]),
            "hero"=>(Brave,"네가 앞장서니까 방패가 심심하대."),
            "clock"=>(Soft,look.quips[1]),
            "spell"=>(Cold,"맨 끝장은 덮어 둬. 저쪽도 읽잖아."),
            "lucia"=>(Cold,look.quips[1]),
            "fury"=>(Brave,look.quips[2]),
            "shade"=>(Cold,look.quips[0]),
            "hour"=>(Soft,"모래가 새네. 넌 시간 가는 줄 알았어?"),
            "theatre"=>(Wry,"박수는 네가 쳐 줘. 난 손이 없잖아."),
            "bern"=>(Soft,"쉿. 방금 종소리 들었어?"),
            _=>(Common,"다음엔 뭘 꺼낼까?")
        };
    }
}
