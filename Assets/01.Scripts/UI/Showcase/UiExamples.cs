using UnityEngine;

namespace GameLab.UI
{
    [System.Serializable]
    public sealed class UiExample
    {
        public string screen,route,mode,title,caption,line,hint;
        public int mana,limit,slots;
        public string action;
        public Rect bubble;
        public Vector2Int[] cells,choices;
        public BagEntry[] items;
        public ItemData[] drops;
        public string gold,experience;
        public bool folded;
        public UiExample Copy()=>(UiExample)MemberwiseClone();
        public UiWidgetState[] layout;
    }

    public sealed class UiExamples : ScriptableObject
    {
        public UiExample[] entries,variations;
        public UiExample Alternative(string route,string command){
            string key=route+"@"+command;
            foreach(var item in variations)if(item.route==key)return item;
            return Resolve(route);
        }
        public UiExample Resolve(string route)
        {
            foreach(var item in entries)if(item.route==route)return item;
            foreach(var item in entries)if(item.screen==route||item.screen+"/"+item.mode==route)return item;
            return null;
        }
    }
}
