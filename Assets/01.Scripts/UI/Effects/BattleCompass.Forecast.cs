using TMPro;
using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class BattleCompass
    {
        const float ForecastY = 202;
        internal const float ForecastTime = 2.08f;
        internal bool AvailableForForecast => !owner && visibility && caption && plate && transform;
        bool wasCounter;
        Sprite sign;
        bool originalRich, announcing, heavy, defensive;
        int accent, flare;
        float sealX;

        // 전투 시작에 쓴 나침반이 완전히 닫힌 뒤에만 쓴다. 입력을 받는 별도 창을 만들지 않는다.
        internal bool BeginForecast(BattleSymbols symbols,bool dragon,string title,string value,bool second,int limit,
            string hint = null, Sprite technique = null)
        {
            if (!AvailableForForecast || announcing || symbols==null) return false;
            defensive = title is "방어" or "반사";
            heavy = title=="강공격";
            bool stopped=title=="턴 강제 종료";
            sign = stopped ? symbols.gem : title=="행동 미공개" ? symbols.inspect :
                defensive ? symbols.shield : symbols.sword;
            if (technique) sign = technique;
            if (!sign) return false;
            (accent,flare) = title switch {
                "행동 미공개" => (0x5a6b74,0xbbd6da),
                "턴 강제 종료" => (0xb92717,0xff7646),
                "방어" => (0x428bc9,0xa5eaff),
                "반사" => (0x9763d8,0xedc6ff),
                "공격 강화" => (0xca761e,0xffd67c),
                _ => (0xca3920,0xff9970)
            };
            if (technique && title != "행동 미공개")
            {
                if (technique == symbols.shield) (accent, flare) = (0x428bc9, 0xa5eaff);
                else if (technique == symbols.heal) (accent, flare) = (0x5b9832, 0xc6f69c);
                else if (technique == symbols.gem) (accent, flare) = (0x9763d8, 0xedc6ff);
            }
            string who = dragon ? "흑룡" : "트렌트";
            announcing = true;
            originalRich = caption.richText;
            caption.richText = true;
            caption.fontSize = 35.5f;
            caption.characterSpacing = 1.5f;
            string line=stopped ? $"장비 사용 {limit}회" : $"{who}의 다음 행동  ·  {(second?2:1)}페이즈";
            if (!string.IsNullOrWhiteSpace(hint)) line = hint;
            caption.text = $"<size=19.5><color=#F5CE92>{line}</color></size>\n" +
                           $"<color=#FFF4D9>{title}</color> <b><color=#{flare:X6}>{value}</color></b>";
            caption.ForceMeshUpdate(true,true);
            var bounds = caption.textBounds;
            float fit = Min(1,222/Max(1,bounds.size.x));
            caption.rectTransform.localScale = Vector3.one*fit;
            caption.rectTransform.anchoredPosition = new Vector2(34-bounds.center.x*fit,540-ForecastY-bounds.center.y*fit);
            sealX = -11-bounds.size.x*fit*.5f;
            return true;
        }

        internal void EndForecast()
        {
            if (!announcing) return;
            announcing = false;
            if (detailing && caption) caption.OnPreRenderText -= AlignWarning;
            detailing = false;
            sign = null;
            if (caption) { caption.richText = originalRich; caption.text=""; }
            if (visibility && !owner) visibility.alpha=0;
            wasCounter=false;
        }

        internal void ReleaseForecast()
        {
            EndForecast();
            wasCounter=false;
            if (visibility && !owner) visibility.alpha=0;
        }

        internal void Forecast(float elapsed,bool still,RectTransform target,TMP_Text counter,int limit,
            int remains,float tick,float snap,bool second)
        {
            if (!AvailableForForecast) return;
            var size = ((RectTransform)transform).rect.size;
            float fit = Min(size.x/1920,size.y/1080);
            if (fit <= 0) return;
            if (announcing && detailing)
            {
                plate.localScale = Vector3.one * fit;
                plate.anchoredPosition = new Vector2(0, size.y * .5f - 540 * fit);
                wasCounter = false;
                WarningFrame(elapsed, still);
                if (counter) Gauge(counter, limit, remains, tick, snap, still, second);
                Submit(2);
                return;
            }
            const float y = ForecastY;
            float t = still ? .87f : elapsed;
            float reveal = Ease(0,.31f,t);
            float spark = 1-Smooth(.11f,.57f,t);
            float shine = Smooth(0,.08f,t)*spark;
            float leave = Smooth(1.52f,ForecastTime,elapsed);
            plate.localScale = Vector3.one*fit;
            plate.anchoredPosition = new Vector2(-36*fit,size.y*.5f-540*fit);
            if (!announcing)
            {
                if (!wasCounter)
                {
                    caption.text="";
                    Submit(0);
                    Submit(1);
                    wasCounter=true;
                }
                visibility.alpha=1;
                if (counter) Gauge(counter,limit,remains,tick,snap,still,second);
                Submit(2);
                return;
            }
            wasCounter=false;
            visibility.alpha = Smooth(0,still?.095f:.148f,elapsed)*(1-leave);

            // 안쪽은 거의 불투명하게 눌러 안개와 성벽의 명암이 달라도 예고가 읽히게 한다.
            float edge = 155+reveal*60;
            Ribbon(y,edge+69,59,Ink(0x080609,.84f),Ink(0x0f090f,0));
            Ribbon(y,edge+30,42,Ink(0x17101a,.971f),Ink(0x1c1013,.77f));
            Bloom(sealX,y,127,59,Ink(accent,.22f+.22f*shine));
            Bloom(75,y+17,81,24,Ink(accent,.14f+.11f*shine));
            for (int s=-1;s<=1;s+=2)
            {
                for (int j=-1;j<=1;j+=2)
                {
                    float h = y+j*42;
                    Stroke(new Vector2(0,h),new Vector2(s*(edge-39),h),1.56f,Ink(0xffdfa1,.88f),Ink(0xbb8447,.67f));
                    Stroke(new Vector2(s*(edge-39),h),new Vector2(s*(edge+24),h),1.4f,Ink(0xddaa60,.62f),Ink(0xbf8247,0));
                    float x = s*(edge-43);
                    Rule(x,h,x+19*s,h-12*j,1.41f,Ink(0xc89452,.72f));
                    Stroke(new Vector2(x-42*s,h-4*j),new Vector2(x-4*s,h-4*j),1,Ink(0xbf743a,0),Ink(0xf6d99e,.89f));
                    Rule(x-4*s,h-4*j,x+9*s,h-12*j,1.04f,Ink(0xe9b77a,.76f));
                }
                float a = s*(edge-23);
                Gem(a,y,6.9f,10,Ink(0xffdda6,.96f),Ink(0xba7932));
                Gem(a,y,5.4f,8.1f,Ink(0x321e1f),Ink(0x180d16));
                Gem(a,y,3.4f,5.6f,Ink(flare),Ink(accent));
                Stroke(new Vector2(a+9*s,y),new Vector2(a+51*s,y),1.69f,Ink(0xf6c78a,.78f),Ink(0xeab679,0));
                Glint(a,y,shine*.83f,shine,flare);
                if (second)
                {
                    for (int n=-1;n<=1;n+=2)
                    {
                        float dx=a+12*s;
                        Stroke(new Vector2(dx,y+n*9),new Vector2(dx+29*s,y+n*24),
                            2,Ink(flare,.93f),Ink(accent,0));
                        Gem(a,y+n*17,2.78f,4.78f,Ink(flare),Ink(accent));
                    }
                }
            }

            // 기존 나침반의 황동 테두리와 실제 명패의 검·방패 그림을 함께 쓴다.
            float x0 = sealX;
            Bloom(x0,y,48,47,Ink(accent,.48f+.31f*shine));
            Arc(x0,y,15,0,Tau,30.4f,Ink(0x100b0e,.94f),50,0);
            Bloom(x0,y,30,30,Ink(accent,.65f+.2f*shine));
            Arc(x0,y,29,0,Tau,2.7f,Ink(0x89582d),52,0);
            Arc(x0,y,28,-2.92f,3.57f,1.84f,Ink(0xffe6a6),38);
            Arc(x0,y,25.7f,0,Tau,1,Ink(0xfed390,.52f),55,0);
            for (int i=0;i<4;i++)
            {
                float angle = i*Tau*.25f;
                var p = Polar(x0,y,30,angle);
                Gem(p.x,p.y,3.2f,4.65f,Ink(0xffe5a2),Ink(0x976033));
                Arc(x0,y,33,angle+.13f-.5f*spark,1.32f*reveal,1.59f,Ink(flare,.53f+.32f*shine),15);
            }
            Submit(0);
            var uv = UnityEngine.Sprites.DataUtility.GetOuterUV(sign);
            float w = (defensive?19:21)*(1+.16f*spark);
            void Illustration(bool reverse)
            {
                float a = reverse ? uv.z : uv.x, b = reverse ? uv.x : uv.z;
                int start = Vertex(new Vector2(x0-w,y-w),Color.white,a,uv.w);
                Vertex(new Vector2(x0+w,y-w),Color.white,b,uv.w);
                Vertex(new Vector2(x0-w,y+w),Color.white,a,uv.y);
                Vertex(new Vector2(x0+w,y+w),Color.white,b,uv.y);
                Quad(start);
            }
            if (heavy) Illustration(true);
            Illustration(false);
            Submit(1,sign.texture);

            Glint(x0+18,y-20,.86f*shine,.92f*shine,flare);
            if (target && target.gameObject.activeInHierarchy)
            {
                // 명패가 움직이는 동안 실제 행동 줄 양끝을 따라간다.
                var r = target.rect;
                var left = plate.InverseTransformPoint(target.TransformPoint(new Vector3(r.center.x-r.width*.366f,r.yMax-r.height*.26f)));
                var right = plate.InverseTransformPoint(target.TransformPoint(new Vector3(r.center.x+r.width*.366f,r.yMax-r.height*.26f)));
                float center = 540-left.y;
                float half = (right.x-left.x)*.123f;
                for (int s=-1;s<=1;s+=2)
                {
                    float x = (s<0 ? left.x : right.x)+s*(6+9*(1-reveal));
                    Bloom(x,center,16,28,Ink(accent,.42f));
                    for (int j=-1;j<=1;j+=2)
                    {
                        float h=center+half*j;
                        Rule(x,center+j*5,x,h-4*j,2,Ink(flare));
                        Rule(x,h-4*j,x-5*s,h,2,Ink(flare));
                        Stroke(new Vector2(x-5*s,h),new Vector2(x-25*s,h),1.9f,Ink(flare),Ink(flare,0));
                    }
                    Gem(x,center,3,5,Ink(0xfff5cd),Ink(flare));
                    Glint(x,center,shine,.65f*shine,flare);
                }
            }
            if(counter)Gauge(counter,limit,remains,tick,snap,still,second);
            Submit(2);
        }

        // 10칸은 실제 전투가 보고한 사용 한도에 맞춘다. 남은 수와 강제 종료는 기존 층수 표시에 붙인다.
        void Gauge(TMP_Text counter,int limit,int remaining,float tick,float snap,bool still,bool second)
        {
            if(limit<=0)return;
            bool released=snap<1.05f;
            int left=released?0:Clamp(remaining,0,limit);
            var at=plate.InverseTransformPoint(counter.rectTransform.TransformPoint(counter.textBounds.center));
            float x=at.x,y=540-at.y+23;
            float gap=Min(12.5f,130f/limit);
            float sweep=still?0:1-Smooth(.03f,.45f,tick);
            float hit=still?0:1-Smooth(.08f,.71f,snap);
            int hot=left<=1?0xff4c27:left<=3?0xff962e:second?0xff9855:0xffce7d;
            int pale=left<=1?0xffac7b:left<=3?0xffdf86:0xffefba;
            float edge=gap*limit*.5f+5;
            Bloom(x,y,edge*1.6f,17,Ink(0x070408,.89f));
            Rule(x-edge,y,x+edge,y,3,Ink(0x291b18,.96f));
            if(left<=3)Bloom(x,y,edge+26,24,Ink(hot,.21f+.26f*hit+.13f*sweep));
            for(int i=0;i<limit;i++)
            {
                float xx=x+(i-(limit-1)*.5f)*gap;
                float burst=i==left?1.19f*sweep:0;
                float r=4.08f+burst;
                float yy=y;
                if(released)yy+=Sin(2.36f*i)*9*hit;
                Gem(xx,yy,r+1,5.88f+burst,Ink(left<=3?0xe3804a:0xc59057),Ink(0x4a271b));
                Gem(xx,yy,r,4.88f+burst,Ink(0x140f12),Ink(0x371d16));
                if(i>=left)
                {
                    if(released)Glint(xx,yy,hit*.49f,hit,hot);
                    else if(i==left)Glint(xx,yy,sweep*.64f,sweep,0xffbe64);
                    continue;
                }
                Bloom(xx,y,9,9,Ink(hot,left<=3?.81f:.49f));
                Gem(xx,yy,r-.68f,4.06f,Ink(pale),Ink(hot));
                if(left<=3&&i==left-1)Glint(xx,yy,.69f+.16f*sweep,.66f,pale);
            }
            for(int side=-1;side<=1;side+=2)
            {
                var clip=x+side*edge;
                Stroke(new Vector2(clip,y-6),new Vector2(clip+side*6,y),1.68f,Ink(pale),Ink(hot));
                Stroke(new Vector2(clip+side*6,y),new Vector2(clip,y+6),1.68f,Ink(hot),Ink(pale));
            }
        }
    }
}

