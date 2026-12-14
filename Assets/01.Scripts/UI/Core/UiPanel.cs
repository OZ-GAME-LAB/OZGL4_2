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
        public Image graphic;
        public TMP_Text[] texts;
        public UiControl control;
        public void Apply(UiWidgetState data,UiStyle style)
        {
            var rect=data.rect;
            anchor.gameObject.SetActive(true);
            anchor.SetAsLastSibling();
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
                bool cut=!string.IsNullOrEmpty(data.skin);
                graphic.type=cut?Image.Type.Sliced:Image.Type.Simple;
                if(cut)graphic.pixelsPerUnitMultiplier=graphic.sprite.rect.height/Mathf.Max(1,art.height);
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
                label.fontSize=Mathf.Clamp(value.size,9,100);
                label.fontStyle=value.bold&&!value.heading?FontStyles.Bold:FontStyles.Normal;
                var box=value.rect;box.position-=rect.position;
                bool multiline=box.height>value.size*1.9f;
                label.textWrappingMode=multiline?TextWrappingModes.Normal:TextWrappingModes.NoWrap;
                label.alignment=multiline||value.tag=="item-search"||value.tag=="tier"?TextAlignmentOptions.MidlineLeft:TextAlignmentOptions.Midline;
                label.characterSpacing=-1;
                label.enableAutoSizing=true;label.fontSizeMax=Mathf.Clamp(value.size,9,100);label.fontSizeMin=label.fontSizeMax*.85f;
                if(multiline)box.width+=5;
                Place(label.rectTransform,box);
            }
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
        public void Render(UiWidgetState[] layout)
        {
            Index();
            foreach(var w in widgets)w.anchor.gameObject.SetActive(false);
            if(bagSlot)bagSlot.gameObject.SetActive(false);
            foreach(var data in layout){
                if(data.role=="bag"&&bagSlot){
                    bagSlot.gameObject.SetActive(true);
                    bagSlot.SetAsLastSibling();
                    var r=bagSlot;
                    float scale=data.rect.width/400f;
                    r.localScale=new Vector3(scale,scale,1);
                    r.pivot=Vector2.up;r.anchorMin=r.anchorMax=Vector2.up;
                    r.anchoredPosition=new Vector2(data.rect.x,-data.rect.y);
                    continue;
                }
                if(byKey.TryGetValue(data.key,out var widget))widget.Apply(data,style);
            }
        }
    }
}
