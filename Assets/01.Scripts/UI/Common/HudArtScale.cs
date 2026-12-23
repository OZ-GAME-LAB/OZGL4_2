using UnityEngine;

namespace GameLab.UI
{
    // 공용 UiControl이 움직이는 자식에만 적용한다. 입력 영역은 그대로 두고 원화와 문자를 같은 비율로 누른다.
    [DefaultExecutionOrder(240)]
    public sealed class HudArtScale : MonoBehaviour
    {
        RectTransform art;
        void Awake() => art=(RectTransform)transform;
        void LateUpdate()
        {
            var scale=art.localScale;
            if(!Mathf.Approximately(scale.x,scale.y))art.localScale=new Vector3(scale.x,scale.x,1);
        }
    }
}
