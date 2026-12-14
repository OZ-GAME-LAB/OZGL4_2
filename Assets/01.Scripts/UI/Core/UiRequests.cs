using UnityEngine;

namespace GameLab.UI
{
    public enum UiIntent { Use, EndTurn, Move, Expand, Travel, Trade, Reward, Apply, Navigate }

    public readonly struct UiOrder
    {
        public readonly long ticket;
        public readonly UiIntent intent;
        public readonly string itemId,route;
        public readonly int target;
        public readonly Vector2Int cell;
        public readonly Vector2Int[] unlock;
        public UiOrder(long ticket,UiIntent intent,string itemId,string route,int target,Vector2Int cell,Vector2Int[] unlock){
            this.ticket=ticket;this.intent=intent;this.itemId=itemId;this.route=route;this.target=target;this.cell=cell;
            this.unlock=unlock==null?System.Array.Empty<Vector2Int>():(Vector2Int[])unlock.Clone();
        }
    }

    public sealed class UiRequests : MonoBehaviour
    {
        public event System.Action<UiOrder> Requested;
        public event System.Action<UiOrder,bool,string> Answered;
        public bool Pending{get;private set;}
        public UiOrder Current{get;private set;}
        long serial;
        public bool Request(UiIntent intent,string route,string itemId=null,int target=-1,Vector2Int cell=default,Vector2Int[] unlock=null){
            if(!isActiveAndEnabled||Pending)return false;
            Current=new UiOrder(++serial,intent,itemId,route,target,cell,unlock);
            Pending=true;
            Requested?.Invoke(Current);
            return true;
        }
        public bool Reply(long ticket,bool accepted,string reason=""){
            if(!isActiveAndEnabled||!Pending||Current.ticket!=ticket)return false;
            Pending=false;
            Answered?.Invoke(Current,accepted,reason);return true;
        }
        public void Cancel(){Pending=false;}
        void OnDisable()=>Cancel();
    }
}
