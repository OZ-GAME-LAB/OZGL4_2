using UnityEngine;

namespace GameLab.UI
{
    public sealed partial class UiShowcase
    {
        public PreviewFeedback accents;
        float cueTime,cueLength;
        int restingFrom;
        TMPro.TMP_Text balanceLabel;
        int previousBalance;

        void BindFeedback()
        {
            if(!accents)return;
            if(accents.transform.parent!=root.screens)accents.rectTransform.SetParent(root.screens,false);
            var hud=currentPanel.Find("panel_j-hud_0");
            accents.Bind(previewHud?null:hud?.anchor,previewHP/48f,previewXP/100f);
        }

        void BeginCue(PreviewFeedback.Cue kind,RectTransform anchor,RectTransform start,float duration)
        {
            if(root.reduceMotion || !accents)return;
            cueTime=0;cueLength=duration;
            accents.Play(kind,anchor,start);
        }

        void PlayTrade(int delta)
        {
            inventory.PlayConfirmation();
            if(previewHud)previewHud.TradeChange(delta);
            if(root.reduceMotion)return;
            balanceLabel=previewHud?previewHud.gold:currentPanel.Find("panel_j-hud_0").texts[5];
            previousBalance=gold-delta;
            cueTime=0;
            cueLength=.34f;
            SampleCue(0);
        }

        void PlayRest(int before)
        {
            var stats=currentPanel.Find("panel_j-stats_0");
            stats.texts[3].text="+"+(previewHP-before);
            if(!accents || root.reduceMotion)return;
            accents.Bind(null,before/48f,0);
            BeginCue(PreviewFeedback.Cue.Rest,stats.anchor,null,.72f);
            restingFrom=before;
            stats.texts[1].text=before+" / 48";
        }

        partial void TickScene()
        {
            if(cueLength<=0)return;
            cueTime+=Mathf.Min(.1f,Time.unscaledDeltaTime)*speed;
            SampleCue(root.reduceMotion?1:Mathf.Clamp01(cueTime/cueLength));
        }
        internal void SampleCue(float t)
        {
            if(cueLength<=0)return;
            if(balanceLabel)balanceLabel.text=Mathf.RoundToInt(Mathf.SmoothStep(previousBalance,gold,t))+" G";
            else if(accents)accents.Sample(t);
            if(restingFrom>0){
                int value=Mathf.RoundToInt(Mathf.SmoothStep(restingFrom,previewHP,t));
                currentPanel.Find("panel_j-stats_0").texts[1].text=value+" / 48";
                currentPanel.GetComponentInChildren<RestGauge>(true).Display(value,previewHP-value,48);
            }
            if(t>=1)EndCue();
        }
        void EndCue()
        {
            if(balanceLabel)balanceLabel.text=gold+" G";
            balanceLabel=null;
            cueLength=0;
            restingFrom=0;
        }
    }
}
