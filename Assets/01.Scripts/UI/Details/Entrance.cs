using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static GameLab.UI.Details.Inlay;

namespace GameLab.UI.Details
{
    public sealed partial class UiDetails
    {
        float plateOpacity = 1;
        void RevealPlates(BattleHud hud)
        {
            var headings = new CanvasGroup[hud.plates.Length];
            var hit = new bool[headings.Length];
            var baseAlpha = new float[headings.Length];
            float landed = -1;
            bool entering = false;
            for (int i = 0; i < headings.Length; i++)
            {
                var p = hud.plates[i];
                if (!p.TryGetComponent(out headings[i]))
                    headings[i] = p.gameObject.AddComponent<CanvasGroup>();
                hit[i] = headings[i].blocksRaycasts;
                baseAlpha[i] = headings[i].alpha;
            }

            void Visibility(float a)
            {
                if (Mathf.Approximately(plateOpacity, a))
                    return;
                for (int i = 0; i < headings.Length; i++)
                {
                    headings[i].alpha = a * baseAlpha[i];
                    headings[i].blocksRaycasts = hit[i] && a > .02f;
                }

                plateOpacity = a;
            }

            // Attach가 LateUpdate 뒤에 실행돼도 첫 화면부터 명패와 클릭 영역을 함께 감춘다.
            void Conceal()
            {
                entering = true;
                Visibility(0);
            }

            hud.ArrivalStarted += Conceal;
            releaseVital += () =>
            {
                if (hud)
                    hud.ArrivalStarted -= Conceal;
            };
            if (hud.Entering)
                Conceal();
            Listen(hud, first =>
            {
                bool waiting = hud.Entering;
                if (!waiting && entering)
                    landed = Time.unscaledTime;
                entering = waiting;
                float alpha = entering ? 0 : Calm ? 1 : Mathf.Lerp(.72f, 1, Ease(Part(Time.unscaledTime - landed, 0, .13f)));
                Visibility(alpha);
            }, () =>
            {
                Visibility(1);
                landed = -1;
                entering = false;
            });
        }
    }
}
