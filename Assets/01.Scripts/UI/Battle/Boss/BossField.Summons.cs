using OZGL4.Monsters;
using UnityEngine.Rendering;
using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class BossField
    {
        readonly MaterialPropertyBlock propInk = new();
        void CarriedModel(Vector3 where, float size, float twist, float glow)
        {
            if (heldArt == null || !heldArt.model || !heldArt.modelMaterial || size < .015f)
                return;
            var b = heldArt.model.bounds;
            var rot = Quaternion.Euler(16, 15 + twist * 23, -11 + twist * 34);
            var eye = lens.transform;
            var aim = eye.rotation * rot;
            float s = 1.04f * size / Max(.001f, Max(b.size.x, b.size.y));
            var mat = Matrix4x4.TRS(where - aim * (b.center * s), aim, Vector3.one * s);
            propInk.SetMatrix("_Pose", Matrix4x4.Rotate(rot));
            propInk.SetFloat("_InWorld", 1);
            propInk.SetFloat("_Focus", glow);
            var settings = new RenderParams(heldArt.modelMaterial)
            {
                camera = lens,
                matProps = propInk,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                lightProbeUsage = LightProbeUsage.Off
            };
            Graphics.RenderMesh(settings, heldArt.model, 0, mat);
        }

        void LivingVine(Vector3 start, Vector3 hand, float now, float reach, float back, float h)
        {
            var face = lens.transform;
            var down = -face.forward;
            var right = face.right;
            var up = face.up;
            var near = new Color(.23f, .47f, .034f, .66f);
            var gold = new Color(.58f, .52f, .075f, .76f);
            Vector3 P(float u, float side)
            {
                float cut = Clamp01(u);
                float span = Sin(cut * PI);
                float a = span * (.13f + .063f * Sin(13 * cut + now * 5));
                var bend = Max(0, h) * (1 + .14f * Sin(now * 6));
                return Vector3.Lerp(start, hand, cut) + up * (span * bend + side * a * Cos(13 * cut - now * 9)) + down * (.32f * span + side * a * Sin(13 * cut - now * 9));
            }

            var vine = BossMatter.Surface.Vein;
            var leaf = BossMatter.Surface.Leaf;
            var wood = BossMatter.Surface.Wood;
            float width = Ease(.008f, .16f, reach) * (1 - Ease(.91f, 1, back));
            if (width < .01f)
                return;
            for (int s = -1; s <= 1; s++)
            {
                var tint = s == 0 ? near : s < 0 ? gold : new Color(.3f, .58f, .04f, .51f);
                float w = width * (s == 0 ? .068f : .027f);
                for (int i = 0; i < 5; ++i)
                {
                    float a = Max(0, i * .20f - .042f) * reach;
                    float z = Min(1, i * .2f + .27f) * reach;
                    var p = P(a, s);
                    var t = P((a + z) * .5f, s);
                    var q = P(z, s);
                    matter.Carve(p, t * 2 - (p + q) * .5f, q, up, w, w * .87f, s == 0 ? wood : vine, 30f + i, tint, 9);
                }
            }

            for (int i = 1; i < 16; i++)
            {
                float u = i / 16f;
                float w = Ease(u - .04f, u + .05f, reach);
                if (w < .03f)
                    break;
                float side = i % 2 == 1 ? 1 : -1;
                var baseP = P(u, side);
                var tangent = (P(u + .013f, side) - P(u - .013f, side)).normalized;
                var axial = Vector3.Cross(down, tangent).normalized * side;
                var endP = baseP + (tangent * .18f + axial * (.17f + .064f * Sin(5 * i))) * w;
                matter.Carve(baseP - tangent * .12f, baseP + axial * .15f * w, endP, tangent, .047f * w * width, .019f * w * width, leaf, 10f + i, i % 3 == 1 ? gold : near, 6);
            }
        }

        void Snatch(BossTurn state)
        {
            if (captive == null || state.BoundItem == null)
                return;
            var unit = encounter.UnitAt(2);
            if (!unit || !unit.TryGetComponent<BossCompanion>(out var thorn))
                return;
            float t = beat.FollowTime;
            if (t < .07f)
                return;
            if (t >= .235f)
                PlayOnce(Foley.Tendril);
            if (!reachedBag)
            {
                if (run.ui.inventory && run.ui.inventory.library)
                    heldArt = run.ui.inventory.library.Find(captive);
                var bag = hud.panel.bag;
                if (bag && bag.grid)
                    foreach (var candidate in bag.grid.Items)
                        if (candidate && candidate.entry?.source == captive)
                        {
                            tile = candidate;
                            break;
                        }

                OpenVine();
                thorn.Cast(1.59f);
                reachedBag = true;
                var bounds = tile ? tile.icon.rectTransform : null;
                var canvas = tile ? tile.GetComponentInParent<Canvas>()?.rootCanvas : null;
                Vector2 point = bounds && canvas ? RectTransformUtility.WorldToScreenPoint(canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, bounds.TransformPoint(bounds.rect.center)) : new Vector2(Screen.width * .185f, Screen.height * .48f);
                var z = lens.WorldToScreenPoint(playerCenter).z - 1.1f;
                bagPoint = lens.ScreenToWorldPoint(new Vector3(point.x, point.y, z));
                AccentOnce(Accent.Tension, .38f);
            }

            float reach = Ease(.245f, .66f, t), pull = Ease(.88f, 1.59f, t);
            float grip = t >= BossBeat.BindTime ? 1 : 0;
            {
                PullItem(thorn.transform, t - .228f * Ease(.53f, .927f, t));
                var palm = thorn.VinePalm;
                var start = (palm ? palm.position : thorn.Origin) - lens.transform.forward * .31f;
                var branch = new Color(.44f, .85f, .056f);
                var up = lens.transform.up;
                if (t < .395f)
                    particles.DrawIn(start, branch, clock, Ease(.07f, .27f, t) * (1 - Ease(.27f, .395f, t)), .78f);
                // Keep the lash inside the camera's foreground, between the emerging actors and the bag.
                var tr = lens.transform;
                var socket = palm ? palm.position : start;
                var b = thorn.transform.position;
                var dest = b + tr.right * 1.13f + Vector3.up * (1.16f + .037f * Sin(clock * 2.64f)) - tr.forward * .34f + Vector3.ClampMagnitude(socket - b - Vector3.up * .8f, 1.05f) * .19f;
                var end = Vector3.Lerp(bagPoint, dest, pull);
                var h = 2.49f * (1 - pull);
                float raise = Ease(.654f, .903f, t) * (1 - Ease(.121f, .52f, pull));
                end += up * (2.59f * Sin(pull * PI) + .64f * raise) + cameraRight * (.71f * Sin(pull * PI) + .47f * raise);
                if (t < BossBeat.BindTime)
                    DrawVine(start, end, h, reach, pull, t, false);
                if (reach > 0 && pull < 1)
                {
                    LivingVine(start, end, t, reach, pull, h);
                    var tip = Vector3.Lerp(start, end, reach) + up * Sin(reach * PI) * h;
                    particles.Comet(tip, end - start, clock, fresh, .64f * (1 - pull), 5);
                    if (t > .632f)
                    {
                        AccentOnce(Accent.CastBark, .26f);
                        var flight = Ease(.66f, .787f, t);
                        float size = flight * Ease(.257f, .469f, pull);
                        if (grip == 0)
                            CarriedModel(end, size * (1 + .15f * Sin(pull * PI)), Sin(pull * PI), 2.64f);
                        particles.PollenKnot(end, size, clock);
                    }
                }

                if (t >= BossBeat.BindTime && !settled)
                {
                    EndVine();
                    settled = true;
                    hud.bagStatus.PendingVine = null;
                    PlayOnce(Foley.Clasp);
                    ReportVine(state, beat);
                    AccentOnce(Accent.Buckle, .43f);
                }

                if (t >= 1.573f && t < 2.113f)
                    particles.Opening(dest, InverseLerp(1.573f, 2.113f, t), fresh, 1.09f);
            }
        }

        void Siphon(BossTurn state)
        {
            var bag = hud.panel.bag;
            var t = beat.FollowTime;
            if (t < 0 || !run.player)
                return;
            if (t >= BossBeat.DrainTime - .773f)
                PlayOnce(Foley.Drain);
            Inhale(t);
            var source = heroAnchor + Vector3.up * 1.14f;
            var core = breast + stageEye * 1.12f - Vector3.up * .58f - cameraRight * .376f;
            if (t >= .095f)
            {
                AccentOnce(Accent.Stream, .29f);
                var travel = Ease(.182f, .862f, t);
                var p = Vector3.Lerp(source, core, travel) + Vector3.up * (1.72f * Sin(PI * travel));
                ManaPulse(core, t);
                DrainTrails(source, core, t);
                var scale = Ease(.085f, .225f, t) * (1 - Ease(.819f, 1.024f, t));
                if (scale > .01f)
                {
                    particles.DrawIn(source, frost, clock, (1 - travel) * scale, .91f);
                    if (travel > .76f)
                        particles.DrawIn(core, frost, clock, scale * .72f, .91f);
                }

                if (t >= BossBeat.DrainTime && !settled)
                {
                    settled = true;
                    if (bag && bag.mana)
                        bag.mana.Display(run.player.CurrentMp, run.player.MaxMp, 0);
                    ReportDrain(state, beat, core + Vector3.up * .56f);
                }

                if (settled)
                    particles.Opening(core, InverseLerp(.848f, 1.357f, t), frost, 1.2f);
            }
        }
    }
}
