using TMPro;
using UnityEngine;

namespace GameLab.UI
{
    // 승리 나침반과 같은 시계와 황동 장식을 쓴다. 보상 지급은 RunProgress가 맡는다.
    [RequireComponent(typeof(CanvasGroup), typeof(CanvasRenderer))]
    public sealed class VictoryRecovery : BattleOrnament
    {
        [SerializeField] TMP_Text gain, health;
        [SerializeField] RectTransform heart;
        [SerializeField] AudioClip recovery;
        CanvasGroup group;
        UiRoot root;
        int start, amount, maximum, shown;
        bool sounded;
        const float Y = 540;

        void Awake()
        {
            group = GetComponent<CanvasGroup>();
            Prepare(640, GetComponent<CanvasRenderer>());
            LoadCue(recovery);
        }

        internal void Bind(UiRoot ui, int before, int restored, int capacity)
        {
            gameObject.SetActive(restored > 0);
            if (restored <= 0) return;
            root = ui;
            start = before;
            amount = restored;
            maximum = capacity;
            shown = -1;
            sounded = false;
            gain.SetText("체력 +{0}", amount);
        }

        internal void Sample(float seconds, bool reduced)
        {
            float t = reduced ? 1.6f : seconds;
            group.alpha = Smooth(.48f, .76f, t);
            if (group.alpha <= 0) return;
            if (!sounded && t >= .86f)
            {
                sounded = true;
                if (root && !reduced) root.PlayAccent(recovery, .46f);
            }

            float fill = Smooth(.84f, 1.47f, t);
            int current = start + Mathf.RoundToInt(amount * fill);
            if (current != shown)
            {
                shown = current;
                health.SetText("{0} / {1}", shown, maximum);
            }
            float pulse = Mathf.Sin(fill * Mathf.PI);
            gain.color = Color.Lerp(Ink(0xffe4ad), Ink(0xfff8df), pulse);
            if (heart) heart.localScale = Vector3.one * (1 + .09f * pulse);
            Meter(t, fill, pulse);
            Submit(0);
        }

        void Meter(float t, float fill, float pulse)
        {
            const float left = -84, right = 108;
            float from = Mathf.Lerp(left, right, (float)start / maximum);
            float edge = Mathf.Lerp(left, right, (start + amount * fill) / maximum);
            Rule(left - 3, Y, right + 3, Y, 18, Ink(0x261414));
            Rule(left - 2, Y, right + 2, Y, 15, Ink(0xb08048));
            Rule(left - 1, Y, right + 1, Y, 13, Ink(0x210f13));

            // 전투 HUD와 같은 붉은 체력 바를 쓰고, 새로 찬 구간에만 회복색을 남긴다.
            Rule(left, Y, from, Y, 11, Ink(0xb52d32));
            Rule(left, Y - 2, from, Y - 2, 5, Ink(0xef6054));
            Rule(from, Y, edge, Y, 11, Ink(0x528d70));
            Rule(from, Y - 2, edge, Y - 2, 5, Ink(0x9ad5a0));
            for (int i = 1; i < 10; i++)
            {
                float x = Mathf.Lerp(left, right, i * .1f);
                Rule(x, Y - 5, x, Y + 5, 1, Ink(0x240811, .44f));
            }
            Gem(left - 4, Y, 4, 5, Ink(0xffe0a0), Ink(0x966033));
            Gem(right + 4, Y, 4, 5, Ink(0xffe0a0), Ink(0x966033));
            Rule(edge, Y - 5, edge, Y + 5, 1.4f, Ink(0xffebb2, .8f));
            Glint(edge, Y, .79f, pulse, 0xffd38e);
            for (int i = 0; i < 6; i++)
            {
                float rise = Mathf.InverseLerp(.89f + .075f * i, 1.36f + .075f * i, t);
                float light = Mathf.Sin(rise * Mathf.PI);
                if (light <= 0) continue;
                float x = Mathf.Lerp(from, edge, .16f * i + .12f);
                Gem(x, Y - 5 - rise * (14 + 13 * Hash(i)), 1.6f, 2.6f, Ink(0xfff4ca, light), Ink(0xdea665, light));
            }
        }
    }
}
