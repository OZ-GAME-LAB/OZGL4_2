using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static GameLab.UI.Details.Inlay;

namespace GameLab.UI
{
    // The tutorial continues to own its timer, target, input, words and visibility.
    public sealed partial class RunSession
    {
        internal LessonFocus ActiveLessonCue => guideMark;
        internal int CurrentLessonStage => lesson switch
        {
            Lesson.Intent => 0,
            Lesson.Sword => 1,
            Lesson.Mana => 2,
            Lesson.Shield => 3,
            Lesson.EndTurn => 4,
            _ => -1
        };
    }
}

namespace GameLab.UI.Details
{
    // Render through the original LessonFocus. The pointer passes through the exact
    // same non-interactive surface. No independent overlay has to follow the target.
    internal sealed class LessonLight
    {
        Rect subject, bubble, action;
        readonly LessonFocus graphic;
        internal LessonLight(LessonFocus graphic)
        {
            this.graphic = graphic;
        }

        int step = -1;
        internal enum LabelMode
        {
            Native,
            Named,
            Compact,
            AwaitTarget
        }

        LabelMode mode;
        float phase = 1;
        bool running;
        Vector2 label;
        VertexHelper mesh;
        readonly float[] xs = new float[18], ys = new float[18];
        public void Select(int index, LabelMode visibility, Rect focus, Rect words, Rect band, Vector2 tip, bool still)
        {
            bool change = index != step || visibility != mode;
            if (change)
            {
                step = index;
                mode = visibility;
                phase = 0;
                running = true;
            }

            if (still || mode == LabelMode.Native)
            {
                phase = 1;
                running = false;
            }

            if (!change && !running && focus == subject && words == bubble && action == band && tip == label)
                return;
            subject = focus;
            bubble = words;
            action = band;
            label = tip;
            if (running)
            {
                phase = Mathf.Clamp01(phase + Time.unscaledDeltaTime / (index == 0 ? .70f : .62f));
                running = phase < 1;
            }

            graphic.SetVerticesDirty();
        }

        public void Rest()
        {
            step = -1;
            mode = LabelMode.Native;
            phase = 1;
            running = false;
            if (graphic)
                graphic.SetVerticesDirty();
        }

        internal bool Render(VertexHelper vh)
        {
            if (mode == LabelMode.AwaitTarget)
                return true;
            if (mode == LabelMode.Native || subject.width <= 0 || subject.height <= 0)
                return false;
            mesh = vh;
            mesh.Clear();
            DimExcept(subject, bubble);
            if (step == 0)
                Forecast();
            else if (step == 1)
                TrainingSword();
            else if (step == 2)
                SpentCrystal();
            else if (step == 3)
                FirstGuard();
            else if (step == 4)
                PassTurn();
            mesh = null;
            return true;
        }

        // Interpolate a soft edge at the real speech rectangle. Keep the full paper
        // colour even when the balloon changes size or touches the target aperture.
        static void Divisions(float[] values, float min, float max, float l, float r, float s, float e)
        {
            values[0] = min;
            values[1] = max;
            for (int i = 0; i < 4; i++)
            {
                float feather = i switch
                {
                    0 => 0,
                    1 => 7,
                    2 => 16,
                    _ => 31
                };
                values[2 + i * 4] = Mathf.Clamp(l - feather, min, max);
                values[3 + i * 4] = Mathf.Clamp(r + feather, min, max);
                values[4 + i * 4] = Mathf.Clamp(s - feather * 1.3f, min, max);
                values[5 + i * 4] = Mathf.Clamp(e + feather * 1.3f, min, max);
            }

            Array.Sort(values);
        }

        static float Outside(Rect r, float x, float y)
        {
            float dx = Mathf.Max(r.xMin - x, x - r.xMax);
            float dy = Mathf.Max(r.yMin - y, y - r.yMax);
            return Mathf.Max(dx, dy);
        }

        void DimExcept(Rect r, Rect dialogue)
        {
            var bounds = graphic.rectTransform.rect;
            Divisions(xs, bounds.xMin, bounds.xMax, r.xMin, r.xMax, dialogue.xMin, dialogue.xMax);
            Divisions(ys, bounds.yMin, bounds.yMax, r.yMin, r.yMax, dialogue.yMin, dialogue.yMax);
            for (int j = 0; j < ys.Length; j++)
                for (int i = 0; i < xs.Length; i++)
                {
                    float x = xs[i], y = ys[j];
                    float free = dialogue.width > 0 ? Outside(dialogue, x, y) / 40 : 1;
                    float mask = Ease(Mathf.Min(free, Outside(r, x, y) / 27));
                    Color32 ink = new Color32(10, 7, 16, (byte)Mathf.RoundToInt(113 * mask));
                    int n = mesh.currentVertCount;
                    mesh.AddVert(At(x, y), ink, Vector2.zero);
                    if (i == 0 || j == 0 || x == xs[i - 1] || y == ys[j - 1])
                        continue;
                    int prev = n - xs.Length;
                    mesh.AddTriangle(prev - 1, n - 1, n);
                    mesh.AddTriangle(prev - 1, n, prev);
                }
        }

        void Join(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color left, Color right)
        {
            int i = mesh.currentVertCount;
            mesh.AddVert(a, left, Vector2.zero);
            mesh.AddVert(b, left, Vector2.zero);
            mesh.AddVert(c, right, Vector2.zero);
            mesh.AddVert(d, right, Vector2.zero);
            mesh.AddTriangle(i, i + 1, i + 2);
            mesh.AddTriangle(i, i + 2, i + 3);
        }

        // A solid centre and two half-pixel ramps. The line remains clean at the
        // fractional screen coordinates used by the moving bag and nameplate.
        void Stroke(Vector2 a, Vector2 b, float width, Color ink)
        {
            if (ink.a <= .001f)
                return;
            var axis = Vector2.Perpendicular(b - a).normalized;
            var inside = axis * Mathf.Max(.12f, width * .5f - .38f);
            var outwards = axis * (width * .5f + .42f);
            var zero = Fade(ink, 0);
            Join(a - outwards, b - outwards, b - inside, a - inside, zero, ink);
            Join(a - inside, b - inside, b + inside, a + inside, ink, ink);
            Join(a + inside, b + inside, b + outwards, a + outwards, ink, zero);
        }

        void Halo(Vector2 p, float rx, float ry, Color ink, float alpha)
        {
            if (alpha < .002f)
                return;
            int k = mesh.currentVertCount;
            mesh.AddVert(p, Fade(ink, alpha), Vector2.zero);
            for (int i = 0; i <= 24; i++)
            {
                float a = i * Mathf.PI / 12;
                mesh.AddVert(p + At(rx * Mathf.Cos(a), ry * Mathf.Sin(a)), Fade(ink, 0), Vector2.zero);
                if (i > 0)
                    mesh.AddTriangle(k, k + i, k + i + 1);
            }
        }

        void Pin(Vector2 p, float r, float a)
        {
            if (a < .003f)
                return;
            Halo(p, 6 * r, 3 * r, Amber, .34f * a);
            var cr = Vector2.right * r;
            var up = Vector2.up * r;
            Join(p - up, p - cr, p + up, p + cr, Fade(Amber, a), Fade(Pearl, a));
        }

        void Sparkle(Vector2 p, float size, float a)
        {
            if (a < .003f)
                return;
            Halo(p, 21 * size, 17 * size, Amber, .73f * a);
            Pin(p, 3.3f * size, a);
            Stroke(p - At(8, 0) * size, p + At(8, 0) * size, 1.4f, Fade(Pearl, a));
            Stroke(p - At(0, 7) * size, p + At(0, 7) * size, 1.5f, Fade(Pearl, a));
        }

        void Corners(Rect r, bool open, float light)
        {
            Color brass = new Color32(248, 205, 131, 255);
            float span = Mathf.Min(open ? 21 : 17, Mathf.Min(r.width, r.height) * .34f);
            float cut = Mathf.Min(6, span * .37f);
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                {
                    Vector2 p = At(x < 0 ? r.xMin : r.xMax, y < 0 ? r.yMin : r.yMax);
                    var dx = At(-x, 0);
                    var dy = At(0, -y);
                    Vector2 a = p + dx * cut, b = p + dy * cut;
                    var gold = Color.Lerp(brass, Pearl, .25f + .55f * light);
                    float width = open ? 2.35f : 2;
                    var shadow = Fade(Shade, .91f);
                    Stroke(p + dx * span, a, 4.5f, shadow);
                    Stroke(a, b, 4.5f, shadow);
                    Stroke(b, p + dy * span, 4.5f, shadow);
                    Stroke(p + dx * span, a, width, gold);
                    Stroke(a, b, width, gold);
                    Stroke(b, p + dy * span, width, gold);
                    if (!open)
                    {
                        var mid = Fade(brass, .59f);
                        Stroke(p + dx * span, p + dx * r.width * .5f, 1.14f, mid);
                        Stroke(p + dy * span, p + dy * r.height * .5f, 1.14f, mid);
                    }

                    Pin(p + (dx + dy) * 3, 2.45f + .72f * light, .91f);
                }
        }

        void V(Vector2 tip, Vector2 direction, float size, float a)
        {
            var h = Vector2.Perpendicular(direction) * size;
            var spine = tip - direction * (size * .83f);
            Stroke(spine - h, tip, 4.5f, Fade(Shade, a));
            Stroke(tip, spine + h, 4.5f, Fade(Shade, a));
            Stroke(spine - h, tip, 2.1f, Fade(Pearl, a));
            Stroke(tip, spine + h, 2.1f, Fade(Pearl, a));
        }

        void Forecast()
        {
            float flare = Rise(phase);
            var r = subject;
            Corners(r, false, flare);
            float x = r.center.x, y = r.yMax;
            V(At(x, y + 10 - 3 * flare), Vector2.down, 8, 1);
            Pin(At(x, y + 24), 2.25f, .85f);
            float half = (r.width - 28) * .5f;
            for (int side = -1; side <= 1; side += 2)
            {
                var pos = At(x + side * half * (1 - Ease(phase)), y);
                Halo(pos, 29, 9, HoneyLight, .4f * flare);
                Sparkle(pos, .88f, flare);
            }
        }

        static readonly Color HoneyLight = new Color32(255, 219, 147, 255);
        void SpentCrystal()
        {
            float a = Rise(phase);
            var r = subject;
            Corners(r, false, a * .49f);
            Vector2 end = label + At(-87, 0);
            Vector2 start = At(r.xMax + 8, r.center.y);
            float delta = end.x - start.x;
            if (delta > 15)
            {
                var bend = At(start.x + delta * .38f, start.y);
                Stroke(start, bend, 1.7f, HoneyLight);
                Stroke(bend, end, 1.7f, Fade(HoneyLight, .76f));
                Pin(start, 3.15f, 1);
                Pin(end, 2.4f, .8f);
            }

            if (action.width <= 1)
                return;
            // The empty stone stays empty. Trace only the outer rim of the crystal just consumed.
            var c = action.center;
            var glass = new Color32(170, 236, 228, 255);
            float rx = action.width * .5f + 1.2f, ry = action.height * .5f + 1;
            const float intensity = .70f;
            for (int s = -1; s <= 1; s += 2)
            {
                var p = c + At(s * rx, 0);
                Vector2 top = c + At(0, ry), low = c + At(0, -ry);
                Stroke(top, p, 1.55f, Fade(glass, (.72f + .23f * a) * intensity));
                Stroke(p, low, 1.46f, Fade(Cool, (.59f + .32f * a) * intensity));
                var point = phase < .5f ? Vector2.Lerp(top, p, phase * 2) : Vector2.Lerp(p, low, 2 * phase - 1);
                Halo(point, 9, 8, glass, a * .72f);
            }
        }

        void FirstGuard()
        {
            float a = Rise(phase);
            bool open = mode == LabelMode.Compact;
            var rect = subject;
            Corners(rect, open, a * .84f);
            if (open)
            {
                // Run a matched pair of highlights over the round shield's metal band.
                float angle = Ease(phase) * Mathf.PI;
                float radius = Mathf.Min(rect.width, rect.height) * .412f;
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector2 p = rect.center + At(s * Mathf.Sin(angle), Mathf.Cos(angle)) * radius;
                    Sparkle(p, 1.08f, a);
                }

                Pin(At(rect.center.x, rect.yMin + 1), 3.8f, .96f);
            }
            else
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    float x = rect.center.x + (.5f * rect.width - 10) * s * (1 - Ease(phase));
                    var p = At(x, rect.yMax);
                    Sparkle(p, .87f, a);
                    Pin(label + At(s * 68, 0), 2.65f, .92f);
                }

                V(At(rect.center.x, rect.yMax + 7 + 2 * (1 - Ease(phase))), Vector2.down, 7, 1);
            }
        }

        void PassTurn()
        {
            float a = Rise(phase);
            var r = subject;
            Corners(r, false, a);
            for (int s = -1; s <= 1; s += 2)
            {
                var p = At(r.center.x + (.5f * r.width - 15) * s * (1 - Ease(phase)), r.yMax);
                Halo(p, 34, 8, Amber, .48f * a);
                Sparkle(p, .86f, a);
            }

            V(At(r.center.x, r.yMax + 9 - 2 * a), Vector2.down, 8, 1);
        }

        void TrainingSword()
        {
            var r = subject;
            bool open = mode == LabelMode.Compact;
            float q = Ease(phase), shine = Rise(phase);
            Corners(r, open, shine);
            float x = r.center.x;
            if (open)
            {
                var pos = At(x, Mathf.Lerp(r.yMax - 57, r.yMin + 18, q));
                Sparkle(pos, 1.14f, shine);
                Pin(At(x, r.yMin + 1), 3.8f, .96f);
            }
            else
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    var pos = At(x + r.width * .5f * s, Mathf.Lerp(r.yMax - 9, r.yMin + 9, q));
                    Halo(pos, 10, 32, Amber, .49f * shine);
                    Sparkle(pos, .73f, shine);
                    Pin(label + At(s * 68, 0), 2.65f, .92f);
                }

                V(At(x, r.yMax + 7 + 2 * (1 - q)), Vector2.down, 7, 1);
            }
        }
    }

    public sealed partial class UiDetails
    {
        void PlanLesson(LessonFocus cue)
        {
            var view = cue.rectTransform;
            var plate = cue.tagPlate;
            var caption = cue.caption;
            var bag = Run.battlePanel.bag;
            var slots = bag.grid;
            var title = Field<TMP_Text>(slots, "Caption");
            var cap = slots.capacity;
            var field = cue.Light = new LessonLight(cue);
            var opening = Run.battlePanel.GetComponentInChildren<BattleCompass>(true);
            var corners = new Vector3[4];
            var plateInk = plate.color;
            var paper = caption.color;
            bool hidden = false;
            Rect Current(RectTransform rect, float inset = 0)
            {
                if (!rect || !rect.gameObject.activeInHierarchy)
                    return default;
                rect.GetWorldCorners(corners);
                Vector2 a = view.InverseTransformPoint(corners[0]), b = view.InverseTransformPoint(corners[2]);
                return Rect.MinMaxRect(a.x - inset, a.y - inset, b.x + inset, b.y + inset);
            }

            void PlaceCue(bool first)
            {
                int step = Run.CurrentLessonStage;
                var mode = step >= 0 ? LessonLight.LabelMode.Named : LessonLight.LabelMode.Native;
                Rect rect = default, spoken = default, action = default;
                Vector2 position = default;
                if (step >= 0)
                {
                    var subject = cue.Subject;
                    if (!subject || !subject.gameObject.activeInHierarchy)
                        mode = LessonLight.LabelMode.Native;
                    else
                    {
                        rect = Current(subject, step == 0 ? 5 : 2.8f);
                        spoken = Current(bag.speechAnchor);
                        if (step == 2)
                        {
                            var meter = bag.mana;
                            if (meter.Value >= 0 && meter.Value < meter.Limit && meter.Value < meter.pips.Length)
                                action = Current(meter.pips[meter.Value].rectTransform);
                            var half = plate.rectTransform.rect.size * .5f;
                            position = At(Mathf.Max(rect.xMax + half.x + 49, spoken.xMin + half.x), Mathf.Min(rect.center.y, spoken.yMin - half.y - 18));
                            plate.rectTransform.localPosition = position;
                        }

                        if (step == 1 || step == 3)
                        {
                            // Use the unused centre of the real storage header. A tall or narrow
                            // layout can fall back to the wordless version without covering a count.
                            Rect left = Current(R(title)), right = Current(R(cap));
                            float end = left.xMin + left.width * title.preferredWidth / Mathf.Max(.01f, R(title).rect.width);
                            float start = right.xMax - right.width * cap.preferredWidth / Mathf.Max(.01f, R(cap).rect.width);
                            position = new Vector2((left.xMin + right.xMax) * .5f, right.center.y);
                            if (position.x - end < 84 || start - position.x < 84)
                                mode = LessonLight.LabelMode.Compact;
                            else
                                plate.rectTransform.localPosition = position;
                        }
                    }
                }

                // A skipped or shortened intro can end before the plates have landed.
                if (step == 0 && (Run.battlePanel.battle.Entering || plateOpacity < .99f || (opening && opening.Visible)))
                    mode = LessonLight.LabelMode.AwaitTarget;
                bool named = mode == LessonLight.LabelMode.Named;
                bool mute = mode == LessonLight.LabelMode.Compact || mode == LessonLight.LabelMode.AwaitTarget || step == 4 && named;
                if (hidden != mute)
                {
                    Set(plate, !mute);
                    hidden = mute;
                }

                plate.color = named && (step == 1 || step == 3) ? Color.clear : plateInk;
                caption.color = named ? Honey : paper;
                field.Select(step, mode, rect, spoken, action, position, Root.reduceMotion);
            }

            Listen(cue, PlaceCue, field.Rest);
            if (cue.isActiveAndEnabled)
                PlaceCue(true);
        }
    }
}
