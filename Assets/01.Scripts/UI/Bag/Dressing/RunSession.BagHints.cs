using System;
using System.Linq;
using OZGL4.Collection;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        bool FreePreview => PracticeRun || collection == null && !waitingForProfile;
        internal bool CanUseBag(string id) => FreePreview || collection?.HasSkin(id) == true;
        internal bool CanUseCharm(int id) => id == -1 || FreePreview || collection?.Owns(id) == true;
        internal bool CanReplay(string id) => CanUseBag(id) &&
            (FreePreview || !BagCatalog.Ending(id) || collection?.Seen(id) == true);
        internal bool SecretBag(string id) => !CanUseBag(id) && (BagCatalog.Ending(id) || BagCatalog.Grade(id) == 2);
        internal bool SecretCharm(int id) => !CanUseCharm(id) && PublicSource(id) == null;
        internal bool OptionalHint(string id) => BagCatalog.Ending(id) && collection?.SawEnding == true;

        static string EndingHint(string id) => id switch
        {
            "bread" => "이번엔 가방에게도 한몫을 남겨 줘.",
            "release" => "끝까지 곁에 남는 것만이 답일까?",
            "hunger" => "가방이 원하는 대로 끝까지 맡겨 봐.",
            _ => "마지막 순간에도 네가 고를 수 있어."
        };

        internal string BagRequirement(string id, bool reveal = false)
        {
            if (CanUseBag(id)) return null;
            if (waitingForProfile) return "기록을 확인하고 있어요.";
            if (BagCatalog.Ending(id))
                return !OptionalHint(id) ? "스토리에서 첫 결말을 만나 보세요." :
                    reveal ? EndingHint(id) : "힌트 보기  ›";
            if (id == "bern") return "미지의 길에서 영혼기사 베른을 쓰러뜨리세요.";
            if (id is "hour" or "theatre") return "획득 조건 미공개";
            if (BagCatalog.Grade(id) == 2 && collection.BestLoop < 3)
            {
                if (collection.BestLoop < 2) return "무한 모드 2회차에 단서가 열려요.";
                return id switch
                {
                    "light" => "방패 뒤에서 해 뜰 때를 기다려.",
                    "dark" => "마지막 한 방울까지 딱 맞춰 써.",
                    "myth" => "잔이 바닥을 보일 때까지 버텨.",
                    "cosmos" => "다섯 번째 하늘 끝에 뭐가 있는지 알아?",
                    _ => "한 턴에 네 가지를 엮어 봐. 마지막은 주문이야."
                };
            }
            return id switch
            {
                "hero" => "모험가로 무한 모드 5층을 클리어하세요.",
                "clock" => "기계기사로 무한 모드 5층을 클리어하세요.",
                "spell" => "마검사로 무한 모드 5층을 클리어하세요.",
                "lucia" => "서큐버스로 무한 모드 5층을 클리어하세요.",
                "fury" => "광전사로 무한 모드 5층을 클리어하세요.",
                "shade" => "암살자로 무한 모드 5층을 클리어하세요.",
                "moon" => "첫 회차 15층까지 올라가세요.",
                "stars" => "두 번째 회차 15층까지 올라가세요.",
                "scale" => "흑룡을 쓰러뜨리세요.",
                "dragon" => "흑룡을 총 다섯 번 쓰러뜨리세요.",
                "oak" => "트렌트를 총 세 번 쓰러뜨리세요.",
                "wood" => "첫 턴에 트렌트가 행동하기 전에 쓰러뜨리세요.",
                "eclipse" => "초승달과 별을 달고 출발해 흑룡을 쓰러뜨리세요.",
                "bell" => "체력이 1 남은 채로 보스전에서 이기세요.",
                "left" => "체력을 한 번도 잃지 않고 보스를 쓰러뜨리세요.",
                "watch" => "정확히 13번째 턴에 보스를 쓰러뜨리세요.",
                "shroom" => "한 모험에서 미지의 길 세 곳을 지나세요.",
                "oven" => "한 모험에서 휴식처 세 곳에서 체력을 회복하세요.",
                "bin" => "가방을 정리할 때 소지품을 한 번에 10개 이상 버리세요.",
                "loom" => "한 모험에서 가방을 세 번 확장하세요.",
                "letter" => "이번 회차에 새로 산 소모품을 15층까지 가져가세요.",
                "sun" => "건틀렛에 쓰는 네 종류의 보석을 동시에 지니세요.",
                "void" => "건틀렛을 각성시키세요.",
                "light" => "3회차부터 체력 손실 없이 흑룡의 공격을 막고 다음 턴에 처치하세요.",
                "dark" => "2회차부터 보스전 4연속으로 마지막 일격에 남은 마나를 다 쓰세요.",
                "myth" => "3회차부터 흑룡전 중 체력이 25% 이하로 떨어진 뒤 50% 이상 회복하고 90% 이상으로 승리",
                "cosmos" => "5회차 15층에서 흑룡을 쓰러뜨리세요.",
                "witch" => "3회차부터 한 턴에 마나 회복과 아이템 4종 사용 후 마법 무기로 흑룡 처치",
                _ => "가방 기록을 확인해 주세요."
            };
        }

        // 미획득 장식은 공개된 경로 하나만, 보유한 장식은 실제 첫 출처만 안내한다.
        BagLook PublicSource(int item) => Array.Find(BagLook.All,
            b => !BagCatalog.Ending(b.id) && !SecretBag(b.id) && Array.IndexOf(b.initial, item) >= 0);
        internal string CharmSource(int item)
        {
            string id = collection?.Source(item);
            return !string.IsNullOrEmpty(id) && CanReplay(id) ? id : "";
        }
        internal string CharmHint(int item)
        {
            var source = PublicSource(item);
            return source == null ? "숨겨진 가방을 얻으면 함께 열려요." : source.title + " 가방을 얻으면 함께 열려요.";
        }

        internal string OutfitRequirement(BagCloset look)
        {
            if (waitingForProfile) return "기록 확인 중";
            if (!CanUseBag(look.selected)) return "잠긴 가방";
            return look.Slots.All(CanUseCharm) ? null : "잠긴 장식";
        }

        string practiceLook;
        internal BagCloset StartingOutfit()
        {
            var outfit = BagCloset.Read(PracticeRun && practiceLook != null ? practiceLook : readOutfit());
            if (!CanUseBag(outfit.selected)) outfit.selected = "base";
            foreach (var entry in outfit.sets)
            {
                if (!CanUseBag(entry.id)) continue;
                for (int i = 0; i < entry.charms.Length; i++)
                    if (!CanUseCharm(entry.charms[i])) entry.charms[i] = -1;
            }
            return outfit;
        }

        internal void SaveLook(string text)
        {
            if (PracticeRun) practiceLook = text;
            else if (!waitingForProfile) writeOutfit(text);
        }
    }
}
