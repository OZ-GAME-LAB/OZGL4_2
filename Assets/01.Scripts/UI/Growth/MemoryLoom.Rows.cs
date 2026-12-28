#if UNITY_EDITOR
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using A=TMPro.TextAlignmentOptions;

namespace GameLab.UI
{
    public sealed partial class MemoryLoom
    {
        RawImage Icon(Transform p,int i,float x,float y,float size)
        {
            var raw=Art(p,"Growth/ThreadIcons",x,y,size,size);
            raw.uvRect=ThreadRegion(i);
            raw.color=new Color(1,.96f,.89f,1);
            return raw;
        }
        void MakeRow(int i)
        {
            int group=i<3?0:1;
            float x=521+(group==0?(i-1)*322:(i-5)*211);
            var pick=Box(sections[group].transform,MemoryText.Names[i],x,211,209,154);
            var area=Fill(pick,104.5f,77,209,154,"FFFFFF00");
            var selected=Box(pick,"Lit",104.5f,59,160,150);
            var glow=selected.gameObject.AddComponent<CanvasGroup>();
            Trim(selected,BagTrim.Style.Pool,80,75,216,216,"FF9D3B64");
            Metal(selected,TitleRelief.Shape.Star,22,75,14,14);
            Metal(selected,TitleRelief.Shape.Star,138,75,14,14);
            var face=Box(pick,"Token",104.5f,59,101,101);
            Trim(face,BagTrim.Style.Pool,50.5f,50.5f,142,142,"0D0603FF");
            var crop=Art(face,"Growth/Hoop",50.5f,50.5f,101,101);
            crop.uvRect=new Rect(.041f,.043f,.916f,.916f);
            Icon(face,i,50.5f,49,62);
            var entry=rows[i]=new Row{pick=Click(area),light=glow,art=face};
            var groupName=Box(pick,"Caption",104.5f,134,204,44);
            var layout=groupName.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment=TextAnchor.MiddleCenter;
            layout.childControlWidth=true;
            layout.childControlHeight=false;
            layout.childForceExpandWidth=layout.childForceExpandHeight=false;
            layout.spacing=9;
            entry.name=Label(groupName,MemoryText.Names[i],62,22,136,42,22);
            entry.rank=Label(groupName,"",157,22,66,38,18,"E4BD83");
            var rollover=area.gameObject.AddComponent<SilkLight>();
            var shine=Box(pick,"Hover",104.5f,151,161,6);
            Line(shine,80,3,150,"F3BE72F0");
            rollover.halo=shine.gameObject.AddComponent<CanvasGroup>();
            rollover.halo.alpha=0;
        }
        void MakeDialog(){
            confirm=Shade("Review changes","080406C9");
            dialog=Center(confirm.transform,"Confirm");
            var frame=Fill(dialog,960,540,836,726,"FFF9FF");
            PanelOrnaments.Slice(frame,"Settings",.57f);
            reviewFrame=frame.rectTransform;
            var head=Box(reviewFrame,"Needle",0,62,260,60);
            head.anchorMin=head.anchorMax=new Vector2(.5f,1);
            reviewGlow=Trim(head,BagTrim.Style.Pool,130,83,718,240,"61419035");
            needle=Icon(head,8,130,30,51);
            needleRays=PanelOrnaments.Wings(head,130,29,99,32,"EAB96EA4");
            title=Label(dialog,"",960,302,642,72,40,"FFEAC6",true);
            reviewTop=Trim(dialog,BagTrim.Style.Rule,960,358,654,1.5f,"C99554AC").rectTransform;
            reviewBottom=Trim(dialog,BagTrim.Style.Rule,960,644,654,1.5f,"C99554AC").rectTransform;
            reviewCenter=Fill(dialog,960,501,1,230,"C995546D").rectTransform;
            for(int i=0;i<entries.Length;i++){
                var group=Box(dialog,"Change "+(i+1),960,501,292,44);
                var item=entries[i]=new ReviewEntry{root=group};
                item.icon=Icon(group,i,-24,21,36);
                item.label=Label(group,"",82,22,160,42,23,"F7EAD6",false,A.Left);
                item.amount=Label(group,"",231,22,122,42,23,"F8CC84",false,A.Right);
            }
            question=Label(dialog,"",960,690,618,58,26,"FFE1A1");
            no=Command(dialog,"돌아가기","gate.388.60",809,782,278,74,25,out keep);
            yes=Command(dialog,"적용하기","action.278.74",1111,782,278,74,25,out accept);
            confirm.gameObject.SetActive(false);
        }
    }
}
#endif
