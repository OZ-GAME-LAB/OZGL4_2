#if UNITY_EDITOR
using System;

namespace GameLab.UI
{
    // 통합 씬 UI 확인용. 플레이 종료 시 초기화
    internal sealed class MemoryDraft : IMemoryGrowth
    {
        internal static readonly int[][] Costs={null,null,null,new[]{8,14,22},new[]{6,12,18},new[]{30},new[]{24},new[]{6,10,14},new[]{4,8,16},new[]{16}};
        internal static int Price(int i,int n)=>i<3?(i==0?4:i==1?8:6)+(i==1?3:2)*n*(n-1):n>Costs[i].Length?0:Costs[i][n-1];
        static long Value(int i,int n)=> i switch{
            0=>100+n*4,1=>n*5,2=>n*10,4=>12+n,5=>3+n,7=>n*10,9=>n+1,_=>n
        };
        internal int Balance{ get; private set; }=100;
        internal bool SpendExample(int cost)
        {
            if (Spent != 0 || cost <= 0 || cost > Balance) return false;
            Balance -= cost;
            return true;
        }
        internal int Spent{ get; private set; }
        internal int Left=>Balance-Spent;
        internal readonly int[] level=new int[10],saved=new int[10];
        internal readonly int[] slot={5,6},kind={0,1};
        readonly int[] oldSlot={5,6},oldKind={0,1};
        internal int Count=>level[8]==0?0:1+level[9];
        internal bool Moved(int j)=>j<Count&&(slot[j]!=oldSlot[j]||kind[j]!=oldKind[j]);
        internal bool Locked(int i)=>i==9&&level[8]==0;
        internal bool Increase(int i){
            int cost=Price(i,level[i]+1);
            if(Locked(i)||cost<=0||cost>Left)return false;
            level[i]++;Spent+=cost;
            if(i==9){
                if(slot[0]==slot[1])slot[1]=(slot[0]+1)%12;
                if(kind[0]==kind[1])kind[1]=(kind[0]+1)%4;
            }
            return true;
        }
        internal bool Decrease(int i){
            if(level[i]<=saved[i])return false;
            Spent-=Price(i,level[i]--);
            if(i==8&&level[8]==0)Decrease(9);
            for(int j=Count;j<2;j++){slot[j]=oldSlot[j];kind[j]=oldKind[j];}
            return true;
        }
        internal void Pick(int[] choices,int j,int value){
            if(j<0||j>=Count)return;
            if(Count==2&&choices[1-j]==value)choices[1-j]=choices[j];
            choices[j]=value;
        }
        internal void Revert(){
            saved.CopyTo(level,0);oldSlot.CopyTo(slot,0);oldKind.CopyTo(kind,0);Spent=0;
        }
        internal static int Gear(int cell)=>cell==1||cell==5?0:cell==2||cell==3||cell==6||cell==7?1:2;
        bool Matches(int j)=>Gear(slot[j])==(kind[j]==3?2:kind[j]==1?1:0);

        MemoryTarget Target(int j)
        {
            if(!Matches(j)) return MemoryTarget.Mismatch;
            if(j==1 && Matches(0) && Gear(slot[0])==Gear(slot[1])) return MemoryTarget.Duplicate;
            return (MemoryTarget)Gear(slot[j]);
        }

        MemoryGrowthView Read()
        {
            var view=new MemoryGrowthView {Balance=Balance, Spent=Spent};
            for(int i=0;i<level.Length;i++)
            {
                view.Offers[(MemoryUpgrade)i]=new MemoryOffer {
                    Rank=level[i], Limit=Costs[i]?.Length??0, Current=Value(i,level[i]),
                    Next=Value(i,level[i]+1), Price=Price(i,level[i]+1),
                    Pending=level[i]>saved[i], Locked=Locked(i)
                };
            }
            for(int k=0;k<4;k++)view.Bonuses[(MemoryPattern)k]=Math.Max(1,level[8])+(k==1?1:0);
            for(int j=0;j<Count;j++)
                view.Stitches.Add(new MemoryPlacement {
                    Cell=slot[j], Pattern=(MemoryPattern)kind[j], Target=Target(j),
                    Changed=Moved(j)||saved[8]==0||j==1&&saved[9]==0
                });
            return view;
        }

        public MemoryGrowthView BeginEdit(){ Revert(); return Read(); }
        public void Cancel()=>Revert();

        public MemoryGrowthView Preview(MemoryEdit edit)
        {
            switch(edit.Action)
            {
                case MemoryAction.Increase: if(!Increase((int)edit.Upgrade))return null; break;
                case MemoryAction.Decrease: if(!Decrease((int)edit.Upgrade))return null; break;
                case MemoryAction.SelectPattern: Pick(kind,edit.Stitch,(int)edit.Pattern); break;
                case MemoryAction.SelectCell: Pick(slot,edit.Stitch,edit.Cell); break;
                case MemoryAction.Reset: Revert(); break;
                default: return null;
            }
            return Read();
        }

        public bool TryApply(out long remaining,out string reason)
        {
            Balance-=Spent; Spent=0;
            level.CopyTo(saved,0);slot.CopyTo(oldSlot,0);kind.CopyTo(oldKind,0);
            remaining=Balance;reason=null;return true;
        }
    }
}
#endif
