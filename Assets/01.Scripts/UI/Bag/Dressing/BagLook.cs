using System;
using OZGL4.Collection;
using System.Linq;
using UnityEngine;
#if UNITY_EDITOR
using PlayerPrefs = OZGL4.Save.EditorGamePrefs;
#endif

namespace GameLab.UI
{
    // 외형과 연출 전용. 소유와 지급은 수집 기록에서 판정한다.
    internal sealed class BagLook
    {
        internal readonly string id, title, group;
        internal readonly string[] quips;
        internal readonly int[] initial;
        internal readonly Vector2[] pins;
        internal readonly float strip, button;
        internal bool Articulated => Grade == 2;
        internal int Grade => BagCatalog.Grade(id);
        internal string GradeName => Grade switch { 0 => "일반", 1 => "희귀", _ => "전설" };
        internal string Art => (Articulated?BagRelief.Folder:Path)+id;
        internal bool Custom => strip > 0;
        internal const string Path = "GameLab/Dressing/";
        internal static readonly string[] Trinkets = {
            "체크 리본 밀 이삭","청록 실타래","붉은 끈의 종","갈라진 심장","황제의 자수정","생선 가시",
            "흑룡의 송곳니","호박 도토리","작은 천구의","광대버섯","야영 등불","수색대 나침반",
            "술 달린 열쇠","버터 크루아상","자수 가위","유리창 조각","사자 방패","참나무 잎",
            "초승달과 별","용암 결정","사색 태양","물총새 깃털","닻","파란 물약",
            "상아 깃","해돋이 메달","흑요석 까마귀","발톱 속 자수정","포도 무늬 항아리",
            "올리브와 진주","푸른 고리 행성","혜성 파편","장미 마도서","달 장식 모자",
            "여우 가면","달방울","두루마리 지도","북쪽 방패","태양 추","관측 렌즈","첫 주문","푸른 검집","장미 향수","박쥐 송곳니","늑대 송곳니","용광로 쐐기","비취 살무사","그림자 비수","한 줌의 시간","태엽 열쇠","불씨를 품은 손","금이 간 종"
        };
        BagLook(string id,string title,string group,Vector2 a,Vector2 b,string words,float strip=0,float button=0)
        {
            this.id=id; this.title=title; this.group=group; initial=BagCatalog.Initial(id);
            this.strip=strip;this.button=button;quips=words.Split('|');
            pins=new[]{a,b,new Vector2(62,591),new Vector2(418,591)}.Take(initial.Length).ToArray();
        }
        internal static readonly BagLook[] All = {
            new("base","낡은 가죽 가방","기본",new(39,112),new(439,111),"내 앞주머니는 비워 둬. 간식 넣게.|고개 돌릴 때마다 달랑거리네.|이쪽이 내 잘 나온 쪽이야."),
            new("bread","빵 두 개","우정",new(43,107),new(433,111),"내 건 끝에 바삭한 데로 줘.|빵 냄새가 좀 나지? 아직 남았거든.|반은 네 몫이야. 안 까먹었어."),
            new("release","한 땀","해방",new(42,108),new(436,108),"가방이 실타래를 살며시 밀어 준다.|실밥 사이로 작은 숨이 새어 나온다.|가방이 조용히 눈을 맞춘다."),
            new("hunger","첫 종이 울릴 때","포식",new(48,109),new(439,113),"가까이 와. 딱 한 걸음만.|방금 들었지? 종은 한 번 더 울려.|네 손, 아직 거기 있네."),
            new("survivor","왼손","생환",new(41,93),new(443,96),"끊어진 사슬이 한 번 흔들렸다.|눈꺼풀은 그대로였다.|금이 간 장식에 빛이 잠깐 걸린다.",482,1331),
            new("void","무한의 군주","무한",new(31,139),new(450,139),"손을 펴 봐. 별 하나 얹어 줄게.|한 손이면 충분해.|저쪽 별도 따 올까?",477,1326),
            new("bin","주워 온 깡통","무한",new(39,147),new(448,144),"버릴 거면 나 줘. 아직 쓸 만하네.|내 뚜껑 본 적 있어? 아, 여기 있구나.|생선은 어제 다 먹었어.",499,1354),
            new("dragon","흑룡의 불씨","무한",new(38,128),new(439,128),"불은 껐어. 만져 봐.|내 이빨은 더 컸는데.|코가 간지러워. 좀 떨어져 있어.",494,1372),
            new("wood","한 턴짜리 나이테","무한",new(39,141),new(439,141),"머리에 박힌 도끼부터 빼 줄래?|한 턴에 백 년이 날아갔어.|어라. 거기서 싹이 나네.",499,1377),
            new("stars","서른 번째 밤","무한",new(36,160),new(443,160),"어제 없던 별이 하나 생겼어.|잠깐, 망원경 좀 닦고.|오늘 밤엔 북쪽을 봐.",509,1392),
            new("shroom","버섯의 숲","무한",new(39,132),new(445,122),"내 갓 밑에 비 피할 자리 있어.|어디서 포자가 날리네. 나인가?|그 버섯은 내 동생인데.",500,1376),
            new("oven","떠돌이 화덕","무한",new(35,154),new(446,153),"이제 막 부풀기 시작했어.|윗칸은 뜨거우니까 조심해.|한 판 더 구울까?",496,1379),
            new("loom","초록 재봉틀","무한",new(39,143),new(442,142),"소매 이리 줘. 한 땀이면 돼.|실이 엉켰잖아. 살살 당겨.|안감은 네가 골라.",477,1313),
            new("bell","종탑의 파수꾼","무한",new(48,132),new(432,132),"종소리가 멎을 때까지 기다려.|누가 줄을 당겼지?|발소리가 하나 더 들려.",537,1385),
            new("left","은빛 보초","무한",new(47,128),new(434,128),"네 왼쪽은 내가 볼게.|칼집이 좀 헐거워졌는데.|불침번은 나한테 맡겨.",510,1389),
            new("oak","참나무 주머니","무한",new(37,151),new(444,151),"이 나뭇잎은 작년 가을부터 여기 있었어.|도토리는 좀 남겨 둬. 봄에 심게.|오늘은 볕이 잘 드네.",500,1375),
            new("moon","달을 읽는 밤","무한",new(39,148),new(442,148),"길 잃으면 내 어깨를 봐. 저게 북쪽이야.|초승달은 꼭 웃는 입 같지 않아?|지금쯤 달이 떴겠다.",508,1386),
            new("scale","흑룡의 허물","무한",new(37,144),new(442,144),"뿔은 슬슬 다시 자라겠지.|비늘 한 장쯤은 줄 수 있어.|가죽 벗는 데만 사흘이 걸렸어.",502,1377),
            new("sun","네 빛의 왕관","무한",new(37,152),new(442,152),"한 번만 더 닦으면 눈부실걸.|무겁냐고? 왕관인데 참아야지.|이쪽으로 돌려 봐. 빛이 들어오게.",500,1376),
            new("letter","마지막 배달","무한",new(53,214),new(426,214),"편지 왔어. 네 이름인데?|냄새만 맡았어. 봉인 그대로잖아.|답장 쓰면 내가 갖다줄게.",500,1373),
            new("watch","열세 시","무한",new(18,212),new(462,212),"지금 몇 시냐고? 한 번 세어 봐.|열세 번 쳤어? 하나는 내 딸꾹질이야.|태엽은 조금만 감아. 간지러워.",502,1357),
            new("eclipse","검은 해","무한",new(54.6f,164),new(425.4f,164),"어두워졌다고? 잠깐 눈 좀 감았어.|어깨에 별 하나 묻었다. 떼 줄까?|해는 금방 돌아와. 내 옆에 있어.",508,1360),
            new("light","새벽의 문","무한",new(37,103),new(443,103),"해 뜨는 거, 여기서도 볼 수 있어.|눈 감아 봐. 셋 세면 열게.|깃 하나 줄까? 새벽에 따뜻해져.",531.5f,1314.23f),
            new("dark","밤의 간수","무한",new(30,116),new(450,116),"내가 꽉 잡고 있어. 너는 앞만 봐.|사슬 좀 잡아 줘. 저 녀석이 또 깼어.|뭐가 들리든 뒤돌아보지 마.",551.5f,1332f),
            new("myth","신들의 성배","무한",new(40,103),new(440,103),"한 모금만 마셔. 그래야 돌아올 힘이 남지.|잔은 기울이지 마. 한 방울이면 돼.|밑에서 물소리 나지? 벌써 다 내려갔네.",558f,1282f),
            new("cosmos","별의 바다","무한",new(-16,201),new(496,201),"저 작은 달, 아까부터 우리 따라온다?|잠깐만, 곧 달이 해를 가릴 거야.|저기 파란 별 보여? 저게 우리 집이야.",584.5f,1314.25f),
            new("witch","마녀와 마도서","무한",new(35,108),new(445,108),"잠깐, 그 주문은 뒤부터 읽는 거야!|방금 책장 넘긴 거 너야? 난 아닌데.|이 주문은 알아. 모자를 꼭 잡아!",667f,1332.5f),
            new("hero","바람길의 방패","무한",new(27f,165.40138f),new(453f,166.45423f),"지도는 거꾸로 들었어. 이쪽이야.|방패 뒤로 와.|길을 잃었냐고? 내가?",592.5f,1355f),
            new("clock","별의 심장","무한",new(27f,174.59835f),new(453f,174.59835f),"한 칸만 더 감아 줘.|내 심장 소리 들려?|째깍, 째깍… 또 한 박자 늦네.",500f,1350f),
            new("spell","푸른 검서","무한",new(27f,192.05087f),new(453f,192.05087f),"쉿, 이 주문은 눈으로만 읽어.|검끝에 불 좀 빌려줄래?|거긴 읽지 마. 타 버려.",522f,1352.5f),
            new("lucia","자정의 장미","무한",new(27f,205.11273f),new(453f,205.11273f),"눈 감아 봐. 향이 먼저 올걸?|장미만 보고 있었어?|내 가시는 안쪽에 있어.",527f,1344f),
            new("fury","늑대의 맹세","무한",new(27f,164.98808f),new(453f,164.98808f),"아직 물 수 있어.|불씨는 내가 품고 있을게.|오늘은 이빨 좀 써도 돼?",528f,1329.5f),
            new("shade","비취 독니","무한",new(27f,186.46786f),new(453f,186.46786f),"발소리? 네 거야.|쉿. 아직 한 놈 남았어.|비수는 세어 봤어?",540f,1349f),
            new("hour","마지막 모래성","무한",new(-1.26702f,168.81702f),new(481.26702f,169.3508f),"종이 들려? 저긴 이제 아침이야.|저기, 불 켜진 집 보여?|너 잘 때 저길 다녀왔지.",529f,1281f),
            new("theatre","달도둑의 극장","무한",new(-6.756f,152.673f),new(485.645f,152.673f),"달이 어디 갔는지 봤어?|쉿. 한 번 더 보여 줄게.|여우가 커튼 뒤에 숨었어.",558f,1277f),
            new("bern","다섯 번째 혼불","무한",new(6.093f,147.54f),new(473.907f,147.54f),"넷까진 기억나. 그다음엔 네가 보였어.|이 종, 내가 안 건드렸어.|손 좀 펴 봐. 불씨 하나 줄게.",547f,1369f),
        };
        internal static BagLook ById(string id)=>Array.Find(All,x=>x.id==id)??All[0];
    }

    [Serializable]
    internal sealed class BagCloset
    {
        [Serializable] internal sealed class Entry { public string id; public int[] charms; }
        public string selected="base";
        public Entry[] sets=Array.Empty<Entry>();
        internal const string Key="GameLab.Dressing.v1";
        internal static string Load()=>PlayerPrefs.GetString(Key,"");
        internal static void Save(string text)
        {
            PlayerPrefs.SetString(Key,text);
            PlayerPrefs.Save();
        }
        internal static BagCloset Read(string text)
        {
            if(!string.IsNullOrEmpty(text))try{return Parse(text);}catch(ArgumentException){}
            return Parse("{}");
        }
        internal static BagCloset Parse(string text)
        {
            var data=JsonUtility.FromJson<BagCloset>(text)??new BagCloset();
            var previous=data.sets??Array.Empty<Entry>();
            data.selected=BagLook.ById(data.selected).id;
            data.sets=BagLook.All.Select(look=>{
                var old=Array.Find(previous,e=>e!=null&&e.id==look.id)?.charms;
                var slots=(int[])look.initial.Clone();
                if(old!=null)for(int i=0;i<slots.Length;i++){
                    int id=i<old.Length?old[i]:slots[i];
                    slots[i]=id>=0&&id<BagLook.Trinkets.Length&&Array.IndexOf(slots,id,0,i)<0?id:-1;
                }
                return new Entry{id=look.id,charms=slots};
            }).ToArray();
            return data;
        }
        internal int[] Slots=>Array.Find(sets,e=>e.id==selected).charms;
        internal void Attach(int pin,int charm)
        {
            var slots=Slots;
            if(pin<0||pin>=slots.Length||charm< -1||charm>=BagLook.Trinkets.Length)return;
            int from=Array.IndexOf(slots,charm);
            if(charm>=0&&from>=0)slots[from]=slots[pin];
            slots[pin]=charm;
        }
    }
}
