using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI.Details
{
    // The existing dark bed owns the whole fill, its moving edge and the little
    // splinters. There is still just one image and a single quad, with no input target.
    sealed class CutGlass : BaseMeshEffect
    {
        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive())
                return;
            var box = graphic.rectTransform.rect;
            if (box.width <= 0 || box.height <= 0)
                return;
            mesh.Clear();
            void Corner(float x, float y)
            {
                Vector2 uv = new((x - box.xMin) / box.width, (y - box.yMin) / box.height);
                mesh.AddVert(new Vector3(x, y, 0), new Color32(255, 255, 255, 255), uv);
            }

            Corner(box.xMin - 9, box.yMin - 7);
            Corner(box.xMin - 9, box.yMax + 13);
            Corner(box.xMax + 9, box.yMax + 13);
            Corner(box.xMax + 9, box.yMin - 7);
            mesh.AddTriangle(0, 1, 2);
            mesh.AddTriangle(2, 3, 0);
        }
    }

    public sealed partial class UiDetails
    {
        static readonly int Life = Shader.PropertyToID("_Health"), Atlas = Shader.PropertyToID("_Tile"), Feedback = Shader.PropertyToID("_Recoil");
        // Follow the displayed health. The underlying attack can already know
        // its result while the sword is still in the air. Predictions never
        // enter this state machine. A second hit starts at the last real edge.
        internal struct PulseClock
        {
            float last, previous, at, lastGauge, fromGauge, struck;
            bool exposed, valid;
            internal Vector4 Sample(float life, Vector4 meter, bool instant)
            {
                float time = Time.unscaledTime;
                bool full = meter.z > .5f;
                float amount = meter.w > 0 ? meter.x / meter.w : 0;
                if (!valid || instant)
                {
                    valid = true;
                    previous = last = life;
                    fromGauge = lastGauge = amount;
                    at = struck = time - 2;
                    exposed = full;
                }

                if (!Mathf.Approximately(life, last))
                {
                    previous = last;
                    last = life;
                    at = time;
                }

                if (amount + .0001f < lastGauge)
                {
                    fromGauge = amount;
                    struck = time - 2;
                }
                else if ((full && !exposed) || (amount > lastGauge + .00001f && time - struck > .235f))
                {
                    fromGauge = lastGauge;
                    struck = time;
                }

                lastGauge = amount;
                exposed = full;
                float duration = previous > life ? .57f : .68f;
                return new Vector4(previous, Mathf.Clamp01((time - at) / duration), fromGauge, Mathf.Clamp01((time - struck) / .67f));
            }
        }

        readonly struct StatusLine
        {
            readonly TMP_Text line;
            readonly Vector2 position, size;
            readonly float upper, lower;
            readonly Color colour;
            internal StatusLine(TMP_Text target)
            {
                line = target;
                position = line.rectTransform.anchoredPosition;
                size = line.rectTransform.sizeDelta;
                upper = line.fontSizeMax;
                lower = line.fontSizeMin;
                colour = line.color;
            }

            internal void Restore()
            {
                if (!line)
                    return;
                line.rectTransform.anchoredPosition = position;
                line.rectTransform.sizeDelta = size;
                line.fontSize = line.fontSizeMax = upper;
                line.fontSizeMin = lower;
                line.color = colour;
            }
        }

        static readonly int Peril = Shader.PropertyToID("_Peril");
        // 체력 숫자와 같은 프레임에서만 위험도를 바꾼다. 예상 피해는 반영하지 않는다.
        System.Action<float, bool> BindVignette(BattleHud hud)
        {
            var rim = Badge(hud.transform, "Last breath", Texture2D.whiteTexture, 1, 1);
            var rect = rim.rectTransform;
            rect.SetAsFirstSibling();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            // 가방과 체력바는 중앙 HUD 안에 두고, 경고만 실제 화면 끝까지 늘린다.
            // HUD의 크기는 창 비율을 바꿔도 그대로일 수 있다.
            var frame = (RectTransform)hud.transform;
            void FitCorners()
            {
                if (!rim || !rim.isActiveAndEnabled || !rim.canvas)
                    return;
                var canvas = rim.canvas.rootCanvas;
                var extra = canvas.renderMode == RenderMode.WorldSpace ? Vector2.zero : ((RectTransform)canvas.transform).rect.size - frame.rect.size;
                if (rect.sizeDelta != extra)
                    rect.sizeDelta = extra;
            }

            Canvas.preWillRenderCanvases += FitCorners;
            releaseVital += () => Canvas.preWillRenderCanvases -= FitCorners;
            var tint = new Material(sheen)
            {
                name = "Low health vignette"
            };
            tint.EnableKeyword("DETAIL_PERIL");
            materials.Add(tint);
            rim.material = tint;
            rim.enabled = false;
            float level = 0, phase = 0;
            return (life, instant) =>
            {
                const float threshold = .35f;
                float target = life <= 0 ? 0 : Mathf.Clamp01(1 - life / threshold);
                if (level <= 0 && target <= 0)
                    return;
                float dt = Time.unscaledDeltaTime;
                level = instant || life <= 0 ? target : Mathf.MoveTowards(level, target, dt * (target > level ? 3.6f : 2.1f));
                if (level <= 0)
                {
                    rim.enabled = false;
                    phase = 0;
                    return;
                }

                if (!rim.enabled)
                    rim.enabled = true;
                float beat = 0;
                if (!Calm)
                {
                    phase = Mathf.Repeat(phase + dt * Mathf.Lerp(.628f, 1.051f, level), 1);
                    // 강한 박동과 작은 박동 사이에 빛을 빼고, 다음 박자 전에는 잠시 쉰다.
                    float first = Inlay.Rise(phase / .276f);
                    float second = Inlay.Rise((phase - .303f) / .244f);
                    beat = first * first + .54f * second * second;
                }

                var value = new Vector4(level, beat, 0, 0);
                if (tint.GetVector(Peril) != value)
                    tint.SetVector(Peril, value);
            };
        }

        void HeroEnamel(BattleHud hud)
        {
            var source = hud.lifeTrail;
            var bed = source.GetComponent<Graphic>();
            var vignette = BindVignette(hud);
            var fill = (RectTransform)source.GetChild(0);
            var art = fill.GetComponent<Graphic>();
            var trail = source.GetChild(1).GetComponent<Graphic>();
            var glass = source.gameObject.AddComponent<CutGlass>();
            glass.enabled = false;
            var material = new Material(sheen)
            {
                name = "Hero health finish"
            };
            material.EnableKeyword("DETAIL_LIFE");
            materials.Add(material);
            Material original = null;
            Graphic heart = null, ruby = null;
            TMPro.TMP_Text limit = null;
            StatusLine originalLimit = default;
            int digits = -1;
            Vector3 resting = Vector3.one;
            Color textInk = Color.white;
            bool bound = false, fillEnabled = true, trailEnabled = true, rubyEnabled = true;
            PulseClock timing = default;
            Vector2 size = Vector2.zero;
            var repair = new Color32(157, 255, 207, 255);
            var damage = new Color32(255, 173, 115, 255);
            void Return()
            {
                if (!bound)
                    return;
                if (glass)
                    glass.enabled = false;
                if (bed && bed.material == material)
                    bed.material = original;
                if (art)
                    art.enabled = fillEnabled;
                if (ruby)
                    ruby.enabled = rubyEnabled;
                if (trail)
                    trail.enabled = trailEnabled;
                if (heart)
                    heart.rectTransform.localScale = resting;
                if (hud && hud.health)
                    hud.health.color = textInk;
                if (limit)
                    originalLimit.Restore();
                digits = -1;
                vignette(0, true);
                timing = default;
                bound = false;
            }

            releaseVital += Return;
            Listen(hud, entered =>
            {
                if (hud.Guide == null || !hud.health.isActiveAndEnabled || !bed.isActiveAndEnabled)
                {
                    Return();
                    return;
                }

                if (!bound)
                {
                    var frame = hud.Readout;
                    if (!frame)
                        return;
                    heart = Field<Graphic>(frame, "Health");
                    ruby = frame.healthFill.GetComponent<Graphic>();
                    resting = heart.rectTransform.localScale;
                    textInk = hud.health.color;
                    limit = hud.panel.Find("hud_traveller_0").texts[3];
                    originalLimit = new StatusLine(limit);
                    original = bed.material;
                    fillEnabled = art.enabled;
                    trailEnabled = trail.enabled;
                    rubyEnabled = ruby.enabled;
                    art.enabled = trail.enabled = ruby.enabled = false;
                    bed.material = material;
                    glass.enabled = true;
                    bound = true;
                }

                if (size != source.rect.size)
                {
                    size = source.rect.size;
                    material.SetVector(Atlas, new Vector4(size.x, size.y, 0, 0));
                }

                // The native numeric face uses tabular advances. Reserve space for this
                // number of digits so replacing one digit cannot nudge the fraction.
                int count = hud.health.text.Length;
                if (count != digits)
                {
                    digits = count;
                    float current = Mathf.Min(62, Mathf.Ceil(hud.health.GetPreferredValues(hud.health.text).x));
                    var caption = limit.rectTransform;
                    var position = caption.anchoredPosition;
                    position.x = hud.health.rectTransform.anchoredPosition.x - hud.health.rectTransform.rect.width * hud.health.rectTransform.pivot.x + current + 6 + caption.rect.width * caption.pivot.x;
                    caption.anchoredPosition = position;
                }

                float life = Mathf.Clamp01(fill.rect.width / Mathf.Max(1, size.x));
                vignette(life, Calm || entered);
                var pulse = timing.Sample(life, Vector4.zero, Calm || entered);
                if (material.GetFloat(Life) != life)
                    material.SetFloat(Life, life);
                if (material.GetVector(Feedback) != pulse)
                    material.SetVector(Feedback, pulse);
                float t = pulse.y;
                float strength = t < 1 ? Mathf.Sin(Mathf.PI * Mathf.Min(1, t * 2.3f)) : 0;
                strength = Mathf.Max(0, strength);
                bool healing = pulse.x < life;
                float beat = strength;
                if (healing && t > .44f && t < .84f)
                    beat = .46f * Mathf.Sin(Mathf.PI * (t - .44f) / .40f);
                Vector3 scale = resting * (1 + (healing ? .16f : .21f) * beat);
                if (heart.rectTransform.localScale != scale)
                    heart.rectTransform.localScale = scale;
                Color hue = Color.Lerp(textInk, healing ? repair : damage, beat * .91f);
                if (hud.health.color != hue)
                    hud.health.color = hue;
            }, Return);
        }

        System.Action releaseVital;
    }
}
