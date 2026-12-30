using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static GameLab.UI.Details.Inlay;

namespace GameLab.UI.Details
{
    // Rearrange the two original strips of PF_EnemyPlate in the mesh of the live Image.
    // BattlePlate owns its material, icon, predicted hit glint, condition, gauges and focus.
    // Keep the die and icon square and use only the unprinted middle to vary line length.
    internal sealed class BossPlateRows : BaseMeshEffect
    {
        public override void ModifyMesh(VertexHelper h)
        {
            if (!IsActive())
                return;
            var r = graphic.rectTransform.rect;
            float width = r.width;
            if (width < 153 || r.height < 101)
                return;
            var color = (Color32)graphic.color;
            h.Clear();
            void RectUV(float x, float y, float right, float bottom, float u, float v, float endU, float endV)
            {
                int at = h.currentVertCount;
                void Vertex(float a, float b, float s, float t)
                {
                    h.AddVert(new Vector2(r.xMin + a, r.yMax - b), color, new Vector2(s * .005f, 1 - t / 102));
                }

                Vertex(x, y, u, v);
                Vertex(right, y, endU, v);
                Vertex(right, bottom, endU, endV);
                Vertex(x, bottom, u, endV);
                h.AddTriangle(at, at + 1, at + 2);
                h.AddTriangle(at + 2, at + 3, at);
            }

            RectUV(0, 0, 79, 48, 21, 7, 86, 47);
            RectUV(79, 0, width - 22, 48, 86, 7, 156, 47);
            RectUV(width - 22, 0, width, 48, 156, 7, 175, 47);
            const float y = 52;
            RectUV(0, y, width, y + 31, 19, 47, 181, 71);
            RectUV(0, y + 31, width, y + 67, 19, 71, 181, 98);
        }
    }

    public sealed partial class UiDetails
    {
        readonly struct LayoutPose
        {
            readonly RectTransform rect;
            readonly Vector2 min, max, pivot, size, position;
            readonly Vector3 scale;
            readonly TMP_Text caption;
            readonly float nominal, lower, upper;
            readonly bool fit;
            readonly TextAlignmentOptions align;
            readonly TextWrappingModes wrap;
            internal LayoutPose(Component source)
            {
                rect = R(source);
                min = rect.anchorMin;
                max = rect.anchorMax;
                pivot = rect.pivot;
                size = rect.sizeDelta;
                position = rect.anchoredPosition;
                scale = rect.localScale;
                caption = source as TMP_Text;
                nominal = caption ? caption.fontSize : 0;
                fit = caption && caption.enableAutoSizing;
                lower = caption ? caption.fontSizeMin : 0;
                upper = caption ? caption.fontSizeMax : 0;
                align = caption ? caption.alignment : default;
                wrap = caption ? caption.textWrappingMode : default;
            }

            internal void Restore(bool move = true)
            {
                if (!rect)
                    return;
                rect.anchorMin = min;
                rect.anchorMax = max;
                rect.pivot = pivot;
                rect.sizeDelta = size;
                rect.localScale = scale;
                if (move)
                    rect.anchoredPosition = position;
                if (!caption)
                    return;
                caption.alignment = align;
                caption.enableAutoSizing = fit;
                caption.fontSizeMin = lower;
                caption.fontSizeMax = upper;
                caption.fontSize = nominal;
                caption.textWrappingMode = wrap;
            }
        }

        // Only the last encounter with a single boss uses the wider nameplate.
        // The existing material owns health, target, forecast, stagger and the active icon.
        void InstallBoss(BattleHud hud)
        {
            var plate = hud.plates[0];
            var owner = hud.panel.Find("enemy_nameplate_0");
            var art = owner.graphic;
            var skill = owner.texts[0];
            var order = owner.texts[1];
            var amount = owner.texts[2];
            var name = owner.texts[3];
            var health = owner.texts[4];
            var hit = plate.GetComponent<Image>();
            BossPlateRows rows = null;
            Inlay guide = null;
            const float span = 327, actionY = 25, labelY = 67.5f, meter = span * 140 / 162;
            LayoutPose home = default;
            var poses = new LayoutPose[6];
            Vector4 padding = default;
            int maximum = 0;
            float room = 0, changeTime = -2;
            string lastAction = null, lastValue = null;
            float DamageRoom(int maximum)
            {
                var sample = hud.damage;
                int digits = Mathf.Clamp(maximum.ToString().Length, 1, 4);
                float extent = sample.GetPreferredValues(new string ('8', digits)).x;
                // BattleNumbers displays damage at 40, peaks at 125% and drifts 13 units.
                float half = extent * 40 / Mathf.Max(1, sample.fontSize) * .625f;
                return Mathf.Ceil((half + 13 + 8) / Mathf.Max(.01f, Mathf.Abs(plate.localScale.x)));
            }

            void Revert()
            {
                if (maximum == 0)
                    return;
                maximum = 0;
                rows.enabled = false;
                if (hit)
                    hit.raycastPadding = padding;
                if (guide)
                    guide.Show(false);
                home.Restore(false);
                foreach (var pose in poses)
                    pose.Restore();
                lastAction = lastValue = null;
            }

            void Open(int hp)
            {
                maximum = hp;
                home = new LayoutPose(plate);
                poses[0] = new LayoutPose(art);
                for (int i = 0; i < 5; i++)
                    poses[i + 1] = new LayoutPose(owner.texts[i]);
                if (!rows)
                    rows = art.gameObject.AddComponent<BossPlateRows>();
                rows.enabled = true;
                room = DamageRoom(hp);
                if (hit)
                {
                    padding = hit.raycastPadding;
                    hit.raycastPadding = new Vector4(room, 0, room, 0);
                }

                if (hp < 150 || hp > 600)
                    return;
                if (!guide)
                    guide = Accent(plate, "Boss health marks", meter, 12, (g, t) =>
                    {
                        for (int step = 50; step < maximum; step += 50)
                        {
                            float x = (step / (float)maximum - .5f) * meter;
                            const float hair = 1.25f;
                            g.Line(At(x, 4.6f), At(x, -.35f), hair, Fade(Shade, .93f), Fade(Shade, .46f));
                            g.Line(At(x + hair, 4.6f), At(x + hair, .5f), hair, Fade(Pearl, .56f), Fade(Honey, .12f));
                        }
                    }, 0, -32);
                guide.Show(true);
                guide.SetVerticesDirty();
            }

            void Align()
            {
                Size(plate, span + 2 * room, 121);
                Center(art, 0, 0, span, 121);
                art.rectTransform.localScale = Vector3.one;
                float value = string.IsNullOrWhiteSpace(amount.text) ? 0 : Mathf.Clamp(Mathf.Ceil(amount.GetPreferredValues(amount.text).x + 17), 54, 88);
                HudLayout.Line(order, room + 7.3f, actionY, 34, 20.5f, TextAlignmentOptions.Midline, 18);
                HudLayout.Line(skill, room + 88, actionY, span - 111 - value, 24.5f, TextAlignmentOptions.MidlineLeft, 18.5f);
                HudLayout.Line(amount, room + span - 17 - value, actionY, Mathf.Max(1, value), 25.5f, TextAlignmentOptions.MidlineRight, 19);
                HudLayout.Line(name, room + 14, labelY, 159, 22, TextAlignmentOptions.MidlineLeft, 18);
                HudLayout.Line(health, room + span - 145, labelY, 131, 21, TextAlignmentOptions.MidlineRight, 16);
                art.SetVerticesDirty();
            }

            Listen(hud, shown =>
            {
                if (hud.Guide == null || hud.VisibleCount != 1 || Run.map.Current?.Type != Dungeon.NodeType.FinalBoss || Run.combat.Battle?.Enemies == null)
                {
                    Revert();
                    return;
                }

                int hp = Run.combat.Battle.Enemies[0].MaxHp;
                bool entered = maximum != hp;
                if (entered)
                {
                    Revert();
                    Open(hp);
                }

                bool changed = lastAction != skill.text || lastValue != amount.text;
                if (changed || entered || shown || Mathf.Abs(skill.rectTransform.anchoredPosition.y + actionY) > .1f)
                {
                    if (changed)
                        changeTime = Time.unscaledTime;
                    lastAction = skill.text;
                    lastValue = amount.text;
                    Align();
                    if (entered)
                        hud.ProjectAll();
                }

                float t = Calm ? 1 : Part(Time.unscaledTime - changeTime, 0, .31f);
                float factor = 1 + .068f * Rise(t);
                var rect = R(amount);
                if (Mathf.Abs(rect.localScale.x - factor) > .0005f)
                    rect.localScale = new Vector3(factor, factor, 1);
            }, Revert);
        }
    }
}
