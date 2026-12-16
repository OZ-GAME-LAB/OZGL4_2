using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameLab.UI
{
    public sealed class InventorySampleButton : Button
    {
        public override void OnPointerEnter(PointerEventData e)
        {
            base.OnPointerEnter(e);
            if(IsInteractable()) GetComponentInParent<InventoryDesk>()?.Preview(this);
        }
        public override void OnPointerExit(PointerEventData e)
        {
            base.OnPointerExit(e);
            GetComponentInParent<InventoryDesk>()?.Preview(null);
        }
    }
}
