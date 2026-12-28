using UnityEngine;
using UnityEngine.UI;
using static GameLab.UI.MasteryArt;

namespace GameLab.UI
{
    public sealed partial class AdventurerSheet
    {
        [Header("화면 전환과 별빛")]
        [SerializeField] CanvasGroup landscape, navigation, signature, astrolabe;
        [SerializeField] RawImage mountains, departing;
        [SerializeField] Image curtain;
        [SerializeField] MasteryLight sky, highlights;
        RawImage source;
        int openingHero, direction;
        float leaving, launchScale;
        Vector2 launchFoot;
        bool closing;
        const float Departure = .405f;
        static float Smooth(float start, float end, float t) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, t));
        static float Beat(float t) => t <= 0 || t >= 1 ? 0 : Mathf.Sin(t*Mathf.PI);
        static void Layer(CanvasGroup group, float phase, float x, float y)
        {
            group.alpha = phase;
            ((RectTransform)group.transform).anchoredPosition = new Vector2(x,y);
        }

        void BeginJourney(RawImage from, int heroId)
        {
            closing = dismissing = false;
            leaving = 0;
            openingHero = heroId;
            direction = 0;
            departed = false;
            departing.enabled = false;
            launchFoot = new Vector2(640,808);
            launchScale = .82f;
            sky.Clear();
            highlights.Clear();
            source = from && from.enabled ? from : null;
            AdjustPage();
            if (!source) return;

            // 선택창에 있던 바로 그 인물의 발 위치와 화면상 크기에서 출발한다.
            var art = source.rectTransform;
            Vector2 low = page.InverseTransformPoint(art.TransformPoint(new Vector2(art.rect.center.x,art.rect.yMin)));
            Vector2 high = page.InverseTransformPoint(art.TransformPoint(new Vector2(art.rect.center.x,art.rect.yMax)));
            if (high.y-low.y > 1)
            {
                launchFoot = new Vector2(low.x+960,540-low.y);
                launchScale = (high.y-low.y)/673;
            }
            source.enabled = false;
        }

        void AdjustPage()
        {
            Vector2 size = ((RectTransform)transform).rect.size;
            page.localScale = Vector3.one * Mathf.Min(size.x / 1920f, size.y / 1080f);
        }
        void ReleasePortrait()
        {
            if (source) source.enabled = true;
            source = null;
        }
        bool departed;

        void TurnPage(int step)
        {
            direction = step;
            departed = !root.reduceMotion;
            spinBase -= direction*21;
            if (departed)
            {
                departing.texture = portrait.texture;
                departing.rectTransform.sizeDelta = portrait.rectTransform.sizeDelta;
                departing.enabled = true;
            }
            Select(Neighbor(step));
            Sample(0);
        }

        void Finish()
        {
            ReleasePortrait();
            root.DismissModal();
        }
        void AnimateJourney(float dt, bool still)
        {
            if (closing) leaving += dt;
            float fade = closing ? Smooth(.045f, Departure, leaving) : 0;
            float opening = still ? 1 : elapsed;
            float t = still ? 2 : switched;
            bool shared = source && number == openingHero;
            float travel = 1-Smooth(0,Departure,leaving);
            float enter = Smooth(0,.57f,opening);
            float glide = (1-(1-enter)*(1-enter)) * travel;
            float cover = Smooth(0,.185f,opening)*(1-Smooth(.17f,Departure,leaving));
            float angle = still ? 0 : OrbitAngle(t);
            float flash = still ? 0 : Beat((applyTime-.08f)/.79f);
            float drop = still ? 0 : Beat((t-.09f)/.47f);
            float pop = still ? 0 : Beat(used/.31f);
            float outRows = Smooth(0,.244f,leaving);
            float outHero = shared ? 0 : fade;
            float change = Ease(t/.395f);
            float camera = Smooth(0,.64f,opening);
            if (closing) camera *= travel;

            // 원화는 유지하고 카메라와 인물의 속도를 조금 다르게 잡아 깊이를 만든다.
            modal.alpha = report ? Smooth(0,.31f,opening)*(1-fade) : 1;
            curtain.color = new Color(.055f,.047f,.082f,cover);
            landscape.alpha = report ? 1 : cover;
            mountains.rectTransform.anchoredPosition = Vector2.Lerp(new Vector2(960,-540),new Vector2(530,-566),camera);
            mountains.rectTransform.localScale = Vector3.one*Mathf.Lerp(1f/1.455f,1,camera);
            float nav = Smooth(.11f,.37f,opening)*(1-outRows);
            Layer(navigation,nav,0,0);
            float intro = Ease((t-(departed ? .065f : .135f))/.42f);
            float pageFade = 1-outRows;
            float introDir = departed ? direction : 1;
            Layer(profile,intro*pageFade,45*introDir*(1-intro)+34*outRows,0);
            float buttons = Ease((opening-.285f)/.38f);
            Layer(footer,buttons*pageFade,0,-15*(1-buttons+outRows));
            float ring = Ease((opening-.04f)/.58f)*(1-Smooth(.06f,.31f,leaving));
            astrolabe.alpha = ring;
            orbit.localScale = Vector3.one*(.76f+.24f*ring+.035f*flash+.013f*drop);
            orbit.localEulerAngles = Vector3.forward*angle;
            lightRing.localScale = Vector3.one*(1+.185f*flash+.09f*drop);
            float plant = glide;
            var foot = Vector2.Lerp(launchFoot,new Vector2(432,856),plant);
            float size = Mathf.Lerp(launchScale,1,plant);
            if (!shared)
            {
                size = 1 - .072f*(1-change) - .046f*fade;
                foot = new Vector2(432-26*fade,856);
            }
            var rig = (RectTransform)hero.transform;
            rig.localScale = Vector3.one*size;
            rig.anchoredPosition = new Vector2(foot.x-960+528*size,540-foot.y+316*size);
            hero.alpha = (1-outHero)*(shared||departed?1:change);
            float name = Ease((t-.132f)/.317f);
            Layer(signature,name*pageFade,0,-13*(1-name));
            float shift = departed ? 106*direction*(1-change) : 0;
            float appear = !departed ? 1 : Smooth(.022f,.29f,t);
            Anchor(portrait.rectTransform,432+shift);
            portrait.color = new Color(1,1,1,appear);
            Anchor(starlight.rectTransform,432+shift);
            starlight.color = new Color(1,1,1,appear*(still ? 1 : .93f+.057f*Mathf.Cos(elapsed*1.7f)+flash*.13f));
            if (departed)
            {
                float age = Smooth(0,.234f,t);
                Anchor(departing.rectTransform,432-direction*82*age);
                departing.color = new Color(1,1,1,1-age);
                if (age >= 1) departing.enabled = false;
            }

            float meterTime = Ease((t-.145f)/.68f);
            if (meterTime < 1 || drawingMeter)
            {
                var state = saved;
                float goal = state.Level==OZGL4.Growth.AdventurerMastery.MaxLevel ? 1 :
                    (state.experience-OZGL4.Growth.AdventurerMastery.Threshold(state.Level))/(20f*state.Level);
                meter.Display(state.experience,goal*meterTime);
                drawingMeter = meterTime < 1;
            }
            points.rectTransform.localScale = Vector3.one*(1+.154f*pop);
            for (int i=0;i<rows.Length;i++)
            {
                var row=rows[i];
                float on = Ease((t-(departed ? .11f : .191f)-.043f*i)/.37f);
                float off = Smooth(.03f*(3-i),.198f+.031f*(3-i),leaving);
                Layer(row.group,on*(1-off),introDir*34*(1-on)+off*33,-9*(1-on));
                float lift = (i==struck?pop:0) + (i==3&&autoRaised?Beat((used-.1f)/.4f):0);
                float ink = !still && (confirmed & (1<<i))!=0 ? Beat((applyTime-i*.059f)/.48f):0;
                row.medallion.localScale=Vector3.one*(.932f+.068f*on+.137f*lift+.132f*ink);
                row.target.rectTransform.localScale=Vector3.one*(1+.075f*lift);
                row.rim.rectTransform.localScale=Vector3.one*(1+.052f*ink);
                int pip = draft[i]-1;
                for(int j=0;j<row.pips.Length;j++)
                    row.pips[j].position.localScale=Vector3.one*(1+(j==pip ? .38f*lift+.35f*ink : 0));
            }
            if (still || leaving>.1f)
            {
                sky.Pause();
                highlights.Pause();
                return;
            }
            sky.Sky(elapsed,ring,t,applyTime,angle);
            highlights.Panel(elapsed, opening, t, applyTime,
                new Vector2(917+meter.marker.anchoredPosition.x+45*introDir*(1-intro),276),drawingMeter && meter.marker.anchoredPosition.x>0);
        }

        bool drawingMeter, autoRaised;
        float spinBase;
        int confirmed;
        float OrbitAngle(float t) => elapsed*1.64f + 32*(1-Ease(elapsed/.98f)) +
            direction*21*(1-Ease(t/.72f)) + spinBase + 17*Ease(Mathf.Max(0,applyTime-.14f)/.85f);
    }
}
