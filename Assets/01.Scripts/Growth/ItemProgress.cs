using System;
using System.Collections.Generic;
using System.Linq;
using Dungeon;

namespace OZGL4.Growth
{
    // Ordinary supply, account ownership and one-time exchanges are separate.
    internal static class ItemProgress
    {
        internal static readonly int[] Trove = {11009,11010,12005,15007};
        internal static readonly int[] Guard = {11027,12008}, Grip = {11012,13021};
        internal static readonly int[] Ending = {11007,13020,11008,13019};
        internal static readonly int[] Tree = {11018,11014,15006,13010,15009};
        internal static readonly int[] Dragon = {11005,11030,11023,13012,12004};
        internal static readonly int[] Arena = {11004,11006,13013,11021};
        internal static readonly int[][] Goals = {
            new[]{11019,13024},new[]{12010,13017},new[]{11034,13015},new[]{15012},
            new[]{13011},new[]{12006},new[]{15010},new[]{11016},new[]{11024},new[]{11029},new[]{11031}
        };
        internal static readonly string[] Conditions = {
            "소모품을 쓴 턴에 직격 처치","향로로 화상을 당기고 방패로 막기","양면 단검의 낮은 눈을 뒤집어 적중",
            "변환문을 통과한 화살 적중","같은 보석에 닿은 두 무기로 연속 직격","적 둘의 공격력을 낮추고 승리",
            "무기 세 종류로 직격 후 승리","그로기 상태인 적을 직격 처치","보석 세 종류 발동 후 승리",
            "한 번에 여운 두 겹 이상 소모","공격을 전부 막고 다음 턴에 직격"
        };
        internal static readonly int[] Story = Trove.Concat(Guard).Concat(Grip).Concat(Ending).ToArray();
        internal static readonly int[] Extras = Tree.Concat(Dragon).Concat(Arena).ToArray();
        internal static readonly int[] Specials = Goals.SelectMany(g=>g).ToArray();
        internal static readonly int[] Families = {11001,11004,11005,11006,11007,11008,11009,11010,11011,11012,11013};
        static readonly int[] Ranks = {1,1,1,2,3,3,3,2,1,2,1};
        internal static readonly int[] Managed = Story.Concat(Extras).Concat(Specials).ToArray();
        internal static bool Separate(int id) => Extras.Contains(id) || Specials.Contains(id);
        internal static int Root(int id) => id is >=11101 and <=11313 ? 11000+id%100 : id;
        internal static int First(int id) => Ranks[Array.IndexOf(Families,id)];
        internal static bool RequiresWin(int g) => g is 5 or 6 or 8;
        // 이 네 특수품은 이전 버전에서도 재봉실로 구매했다.
        static bool PaidSpecial(int id) => id is 11016 or 13011 or 12006 or 15010;
        // 1티어는 원형과 같은 해금이다. 그 외 티어는 앞 단계만 확인한다.
        internal static int PurchaseId(int id) => id-Root(id)==100 ? Root(id) : id;
        internal static bool IsUnlock(int id)
        {
            int root=Root(id);
            if(id==root)return id==15001 || Managed.Contains(id);
            int rank=(id-root)/100;
            return Families.Contains(root) && rank>=2 && rank<=3 && rank>=First(root);
        }
        internal static int Required(int id)
        {
            int root=Root(id);
            if(id==root)return 0;
            return id-root==300 && First(root)<3 ? root+200 : root;
        }
        internal static bool CanBuy(GrowthSave s,int id)
        {
            if(!IsUnlock(id) || Open(s,id))return false;
            int earlier=Required(id);
            return earlier==0 || Open(s,earlier);
        }
        internal static bool Open(GrowthSave s,int id)
        {
            int root=Root(id);
            if ((Managed.Contains(root) || root==15001) && !s.Owns(root)) return false;
            return ((id-root)/100) switch {2=>s.tree || s.Owns(id),3=>s.Owns(id),_=>true};
        }

        internal static string Hint(GrowthSave s,int id,GrowthCatalog catalog)
        {
            int root=Root(id);
            id=PurchaseId(id);
            if(id!=root)
            {
                int before=Required(id);
                if(!Open(s,before))
                    return $"{(before==root?"기본형":"2티어")} 먼저 해금 · 이 단계는 재봉실 {catalog.FindUnlock(id)?.price}개";
                return id-root==200 ? "무한 모드에서 트렌트 처치" : "이 계열로 무한 보스전에 기여하고 승리";
            }
            if (Trove.Contains(root)) return "스토리 7층 트렌트 처치";
            if (Ending.Contains(root)) return "스토리 15층 흑룡 처치";
            if (Guard.Contains(root) || Grip.Contains(root))
            {
                if(s.promised)return "스토리 12층에서 장부 읽기";
                return Guard.Contains(root)?"6층에서 뒤를 맡기거나 12층 장부 읽기":"6층에서 손을 맡기거나 12층 장부 읽기";
            }
            if (Tree.Contains(root)) return "무한 트렌트 처치 시 추첨";
            if (Dragon.Contains(root)) return "무한 흑룡 처치 시 추첨";
            if (Arena.Contains(root)) return "무한 투기장 3연승 시 추첨";
            int g=Array.FindIndex(Goals,group=>group.Contains(root));
            if(g<0)return "";
            return Conditions[g]+(RequiresWin(g)?"":$"  {s.counts[g]}/2");
        }

        internal static bool Grant(GrowthSave s,int id,bool reveal=true)
        {
            if(s.Owns(id))return false;
            s.Own(id);
            if(reveal)s.unread.Add(id);
            if(Separate(id))s.trials.Add(id);
            return true;
        }
        internal static bool Chapter(GrowthSave s,int floor,bool grip=false)
        {
            if(floor==6 && s.promised)return false;
            int[] grant=floor switch {6=>grip?Grip:Guard,7=>Trove,12=>Guard.Concat(Grip).ToArray(),15=>Story,_=>Array.Empty<int>()};
            // 도감에서 한 종을 먼저 산 기록은 6층에서 선택한 약속과 별개다.
            bool changed=!s.promised && floor is 6 or 12 or 15;
            if(changed)s.promised=true;
            if(floor==15 && !s.cleared){changed=true;s.cleared=true;}
            foreach(int i in grant)changed|=Grant(s,i,floor==7 || Ending.Contains(i));
            return changed;
        }
        internal static bool Draw(GrowthSave s,int[] group,string key,int seed)
        {
            var left=group.Where(i=>!s.Owns(i)).ToArray();
            if(left.Length==0 || s.receipts.Contains(key))return false;
            s.receipts.Add(key);
            return Grant(s,left[new Random(seed).Next(left.Length)]);
        }
        internal static bool Count(GrowthSave s,int goal,string encounter,bool win)
        {
            var items=Goals[goal];
            if(items.All(s.Owns) || (!win && RequiresWin(goal)))return false;
            string key=encounter+"."+goal;
            if(s.receipts.Contains(key))return false;
            s.receipts.Add(key);
            if(++s.counts[goal]>=(RequiresWin(goal)?1:2))
                foreach(int id in items)Grant(s,id);
            return true;
        }
        internal static bool Boss(GrowthSave s,bool last,string visit,int seed,IEnumerable<int> contributions)
        {
            if(s.receipts.Contains(visit))return false;
            bool changed=false;
            foreach(int id in contributions)
                if(Families.Contains(id) && Open(s,id) && (First(id)==3 || Open(s,id+200)) && !s.Owns(id+300))
                {s.Own(id+300);changed=true;}
            if(!last && !s.tree){s.tree=true;changed=true;}
            if(last && !s.dragon){s.dragon=true;changed=true;}
            if(Draw(s,last?Dragon:Tree,visit,seed))return true;
            // Even a full reward table must not let a replay spend a freshly earned tier.
            if(changed)s.receipts.Add(visit);
            return changed;
        }
        internal static int Migrate(GrowthSave s,bool cleared,bool played)
        {
            // 구버전에서 지불한 금액을 환급한다. 현재 판매가를 적용하지 않는다.
            int refund=0;
            foreach(int id in new[]{11012,11013,11007,11008,11010})
                if(s.Owns(id))refund+=id is 11012 or 11013?12:20;
            if(cleared || played){s.cleared=s.promised=true;foreach(int id in Story)s.Own(id);}
            if(played)
            {
                foreach(int id in Extras.Concat(Specials))if(!PaidSpecial(id))s.Own(id);
                foreach(int id in Families){if(First(id)<=2)s.Own(id+200);s.Own(id+300);}
            }
            s.migrated=true;
            return refund;
        }
        internal static bool Update(ThreadWallet wallet,Func<GrowthSave,bool> edit)
        {
            if(wallet==null || !wallet.Available || !GrowthSave.TryParse(wallet.GrowthSave,out var s))return false;
            if(!s.migrated)
            {
                if(!wallet.PrepareItems(RunMode.StoryCleared,RunMode.BestLoop>0) ||
                    !GrowthSave.TryParse(wallet.GrowthSave,out s))return false;
            }
            long revision=wallet.Revision;
            if(!edit(s))return true;
            return wallet.TrySpend(0,revision,s.ToJson());
        }
    }
}
