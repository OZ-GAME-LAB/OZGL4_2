using UnityEngine;

namespace GameLab.UI
{
    // 보스 카메라가 활성화된 동안만 화면 위아래를 가린다.
    internal sealed class CinematicBars
    {
        readonly RectTransform frame;
        readonly RectTransform top,bottom;

        internal CinematicBars(Transform layer)
        {
            var source=Resources.Load<RectTransform>("GameLab/Story/CinemaBars");
            if(!source)return;
            frame=Object.Instantiate(source,layer,false);
            top=(RectTransform)frame.GetChild(0);
            bottom=(RectTransform)frame.GetChild(1);
            frame.gameObject.SetActive(false);
        }

        internal void Draw(float amount)
        {
            if(!frame)return;
            bool visible=amount>.0001f;
            if(frame.gameObject.activeSelf!=visible)frame.gameObject.SetActive(visible);
            if(!visible)return;
            top.anchorMin=new Vector2(0,1-amount);
            bottom.anchorMax=new Vector2(1,amount);
        }

        internal void Release()
        {
            if(!frame)return;
            frame.gameObject.SetActive(false);
            Object.Destroy(frame.gameObject);
        }
    }
}
