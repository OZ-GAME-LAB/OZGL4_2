using UnityEngine;
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine.UI;
namespace GameLab.UI
{
    [Serializable] public class UiLabelState
    {
        public string text,tag;
        public Rect rect;
        public float size;
        public bool heading,bold;
        public Color color;
    }
    [Serializable] public class UiWidgetState
    {
        public string key,role,command,skin;
        public Rect rect,artRect;
        public Sprite sprite;
        public bool disabled;
        public UiLabelState[] labels;
    }
    [Serializable] public class UiWidget
    {
        public string key;
        public RectTransform anchor;
        public bool usePrefabLayout;
        public Image graphic;
        public TMP_Text[] texts;
        public UiControl control;
        internal UiWidgetState EnemyLayout {get;private set;}
        public void Apply(UiWidgetState data,UiStyle style)
        {
            var rect=data.rect;
            anchor.gameObject.SetActive(true);
            anchor.SetAsLastSibling();
            if(usePrefabLayout)
            {
                // 시설 전용 프리팹의 배치와 장식 유지
                if(control)
                {
                    control.command=data.command;
                    ButtonFinish.SetAvailable(control.button,!data.disabled);
                    if(texts.Length>0 && data.labels.Length>0)texts[0].text=data.labels[0].text;
                }
                return;
            }
            Place(anchor,rect);
            if(control){
                control.command=data.command;
                control.button.interactable=!data.disabled;
                control.Refresh();
            }
            if(graphic){
                graphic.enabled=data.sprite;
                graphic.raycastTarget=data.role=="overlay";
                graphic.sprite=data.sprite;
                var art=data.artRect;
                art.position-=rect.position;
                Place(graphic.rectTransform,art);
                bool cut=graphic.sprite && graphic.sprite.border!=Vector4.zero;
                graphic.type=cut?Image.Type.Sliced:Image.Type.Simple;
                if(cut){
                    if(!string.IsNullOrEmpty(data.skin) || key=="hud_readout_0" || control && key.StartsWith("control_j-btn_"))
                        ButtonSurface.Fit(graphic);
                    else graphic.pixelsPerUnitMultiplier=1;
                }
                graphic.preserveAspect=data.role=="logo";
                graphic.material=data.role=="logo"?style.theme.wordmark:null;
            }
            for(int i=0;i<texts.Length;i++){
                var label=texts[i];
                label.gameObject.SetActive(i<data.labels.Length);
                if(i>=data.labels.Length)continue;
                var value=data.labels[i];
                label.color=value.color;label.text=value.text;
                label.font=value.heading?style.typography.title:style.typography.body;
                label.fontStyle=value.bold&&!value.heading?FontStyles.Bold:FontStyles.Normal;
                var box=value.rect;box.position-=rect.position;
                // Controls and HUD values use authored point sizes. Changing a number must
                // not re-fit the type. Prose and variable item details may still wrap.
                bool fixedLabel=data.role is "control" or "enemy" or "hud" ||
                    key is "panel_j-header_0" or "panel_j-hud_0";
                bool multiline=!fixedLabel && box.height>value.size*1.9f;
                label.textWrappingMode=multiline?TextWrappingModes.Normal:TextWrappingModes.NoWrap;
                // The title and location share a fixed left edge and baseline across routes.
                bool section=key is "panel_vellum_0" or "panel_talk-card_0" && data.labels[0].tag=="j-over" && value.tag!="b";
                bool wrapLeft=multiline && value.tag!="item-description";
                bool left=wrapLeft || section || value.tag is "item-search" or "tier" or "key-action";
                bool heading=key is "panel_j-header_0" or "hud_place_0";
                label.alignment=heading ? TextAlignmentOptions.Left :
                    left ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Midline;
                label.characterSpacing=-1;
                label.enableAutoSizing=!fixedLabel;
                label.fontSize=label.fontSizeMax=Mathf.Clamp(value.size,10.8f,120f);
                label.fontSizeMin=label.fontSizeMax*.85f;
                if(wrapLeft)box.width+=6f;
                Place(label.rectTransform,box);
            }
            EnemyLayout=data.role=="enemy"?data:null;
            if(EnemyLayout!=null)HudLayout.Enemy(this);
            if(key=="panel_j-hud_0" && data.labels.Length>=6)HudLayout.Header(texts);
            if(key=="hud_traveller_0" && data.labels.Length>=5)HudLayout.Traveller(texts);
            if(control && control.TryGetComponent<ButtonFinish>(out var finish))finish.Present(data);
        }
        public static void Place(RectTransform r,Rect box){
            r.anchorMin=r.anchorMax=Vector2.up;
            r.pivot=Vector2.one*.5f;
            r.sizeDelta=box.size;
            r.anchoredPosition=new Vector2(box.center.x,-box.center.y);
        }
    }
    public sealed class UiPanel : MonoBehaviour
    {
        public string screenId;
        public UiStyle style;
        public UiWidget[] widgets;
        public RectTransform bagSlot;
        public TalkingBag bag;
        public BattleHud battle;
        public OpeningView film;
        public UiRequests requests;
        public UiFeedback feedback;
        public TMP_InputField search;
        public event Action<string> ActionRequested;
        readonly Dictionary<string,UiWidget> byKey=new();
        public void Index(){
            if(byKey.Count!=0)return;
            foreach(var w in widgets)byKey.Add(w.key,w);
        }
        void Awake(){
            Index();
            foreach(var w in widgets)if(w.control)w.control.Clicked+=Handle;
        }
        void Handle(UiControl control)=>ActionRequested?.Invoke(control.command);
        public UiWidget Find(string key){ Index();return byKey.TryGetValue(key,out var w)?w:null; }
        // The screen layer owns the design area. Gallery instances keep their authored placement.
        void FitScreenLayer()
        {
            var view=GetComponentInParent<UiRoot>(true);
            if(!view || transform.parent!=view.screens)return;
            var rect=(RectTransform)transform;
            rect.anchorMin=Vector2.zero;
            rect.anchorMax=Vector2.one;
            rect.pivot=Vector2.one*.5f;
            rect.sizeDelta=Vector2.zero;
            rect.anchoredPosition3D=Vector3.zero;
            rect.localScale=Vector3.one;
        }

        public void Render(UiWidgetState[] layout)
        {
            FitScreenLayer();
            Index();
            foreach(var w in widgets)w.anchor.gameObject.SetActive(false);
            if(bagSlot)bagSlot.gameObject.SetActive(false);
            foreach(var data in layout){
                if(data.role=="bag"&&bagSlot){
                    bagSlot.gameObject.SetActive(true);
                    bagSlot.SetAsLastSibling();
                    var r=bagSlot;
                    float scale=data.rect.width/TalkingBag.OpenWidth;
                    r.localScale=new Vector3(scale,scale,1);
                    r.pivot=Vector2.up;r.anchorMin=r.anchorMax=Vector2.up;
                    r.anchoredPosition=new Vector2(data.rect.x,-data.rect.y);
                    continue;
                }
                if(battle && data.key=="hud_readout_0")continue;
                if(!byKey.TryGetValue(data.key,out var widget))continue;
                widget.Apply(data,style);
                if(battle && data.key=="hud_traveller_0")battle.ArrangeStatus(widget);
            }
        }
    }
}
