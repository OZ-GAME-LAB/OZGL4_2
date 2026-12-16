using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameLab.UI
{
    // Draw on the hit area so the edge stays put while the item responds to the pointer.
    [RequireComponent(typeof(Image))]
    public sealed class ItemHighlight : BaseMeshEffect, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        [SerializeField] bool chosen;
        bool hover,focus;
        public void Select(bool value)
        {
            if(chosen==value)return;
            chosen=value;
            graphic.SetVerticesDirty();
        }
        public void OnPointerEnter(PointerEventData e){hover=true;graphic.SetVerticesDirty();}
        public void OnPointerExit(PointerEventData e){hover=false;graphic.SetVerticesDirty();}
        public void OnSelect(BaseEventData e){focus=true;graphic.SetVerticesDirty();}
        public void OnDeselect(BaseEventData e){focus=false;graphic.SetVerticesDirty();}
        protected override void OnDisable(){hover=focus=false;base.OnDisable();}

        public override void ModifyMesh(VertexHelper mesh)
        {
            if(!IsActive())return;
            mesh.Clear();
            bool lit=hover || focus;
            var rect=graphic.rectTransform.rect;
            void Band(float x,float y,float width,float height,Color start,Color end){
                int i=mesh.currentVertCount;
                mesh.AddVert(new Vector2(x,y),start,Vector2.zero);
                mesh.AddVert(new Vector2(x,y+height),start,Vector2.zero);
                mesh.AddVert(new Vector2(x+width,y+height),end,Vector2.zero);
                mesh.AddVert(new Vector2(x+width,y),end,Vector2.zero);
                mesh.AddTriangle(i,i+1,i+2);
                mesh.AddTriangle(i,i+2,i+3);
            }
            Color start=chosen?new Color32(109,67,29,205):new Color32(25,12,17,174);
            Color finish=chosen?new Color32(49,24,19,196):new Color32(18,10,13,153);
            if(lit){var tint=new Color(.082f,.058f,.031f,0);start+=tint;finish+=tint;}
            Band(rect.xMin,rect.yMin,rect.width,rect.height,start,finish);
            var edge=chosen?new Color32(226,177,104,175):new Color32(201,160,116,(byte)(lit?122:48));
            Band(rect.xMin,rect.yMin,rect.width,1,edge,edge);
            Band(rect.xMin,rect.yMax-1,rect.width,1,edge,edge);
            Band(rect.xMin,rect.yMin+1,1,rect.height-2,edge,edge);
            Band(rect.xMax-1,rect.yMin+1,1,rect.height-2,edge,edge);
        }
    }
}
