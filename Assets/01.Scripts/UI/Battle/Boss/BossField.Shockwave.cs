using OZGL4.Monsters;
using System.Collections.Generic;
using UnityEngine.Rendering;
using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class BossField
    {
        // Keep the footprint on the terrain and restore camera roll at the end of each render.
        Mesh earthMesh;
        Material earthMaterial;
        float shockTime = 10, shockPower, shockSpeed;
        float shockRange = 1;
        bool deepImpact, shockRing;
        Vector3 shockCenter;
        int shockCount;
        void DisposeEarth()
        {
            if (earthMesh)
                UnityEngine.Object.Destroy(earthMesh);
            if (earthMaterial)
                UnityEngine.Object.Destroy(earthMaterial);
        }

        void BuildShockwave(Vector3 o, float strength)
        {
            if (!earthMesh)
            {
                var shader = Resources.Load<Shader>("GameLab/Boss/Tremor");
                if (!shader || !shader.isSupported)
                    return;
                earthMaterial = new Material(shader)
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    renderQueue = 2987
                };
                var cam = lens.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                earthMaterial.SetVector("_Flow", new Vector4(cam && cam.requiresColorTexture ? 1 : 0, 0, 0, 0));
                earthMesh = new Mesh()
                {
                    hideFlags = HideFlags.HideAndDontSave
                };
                earthMesh.MarkDynamic();
            }

            var p = new List<Vector3>();
            var offsets = new List<Vector2>();
            var t = new List<int>();
            int cells = 19;
            float width = Max(.32f, .36f * strength);
            for (int y = -cells; y <= cells; y++)
                for (int x = -cells; x <= cells; x++)
                {
                    var xy = new Vector2(x * width, y * width);
                    // Keep the pulse UVs and kick time in their original units.
                    var spot = o + new Vector3(xy.x, 0, xy.y) * shockRange;
                    float ground = floor ? floor.transform.position.y + floor.SampleHeight(spot) : o.y;
                    spot.y = ground + (dragon ? .121f : .079f);
                    int j = p.Count;
                    p.Add(spot);
                    offsets.Add(xy);
                    if (x == -cells || y == -cells)
                        continue;
                    int row = 2 * cells + 1;
                    t.Add(j - row - 1);
                    t.Add(j - 1);
                    t.Add(j);
                    t.Add(j);
                    t.Add(j - row);
                    t.Add(j - row - 1);
                }

            earthMesh.Clear();
            earthMesh.SetVertices(p);
            earthMesh.SetUVs(0, offsets);
            earthMesh.SetTriangles(t, 0);
        }

        void Shake(Vector3 o, float force, float oscillation, bool rock, bool deep, float range = 1)
        {
            shockTime = 0;
            shockCenter = o;
            shockPower = force;
            shockRange = range;
            shockSpeed = oscillation;
            shockRing = rock;
            deepImpact = deep;
            if (rock)
                BuildShockwave(o, force);
            shockCount++;
        }

        // Sample the pose once on contact. The wave stays on that patch of floor
        // while the actor recovers, turns back or moves to a different target.
        Vector3 Footprint(Transform left, Transform right, Vector3 fallback)
        {
            var at = left && right ? (left.position + right.position) * .5f : fallback;
            at.y = actors.GroundAt(at);
            return at;
        }

        int landingStage;
        void FlightLanding(DragonPlayback flight)
        {
            if (actors.PatternBeat != null || flight == null || !flight.LongFlight ||
                actors.PlayingKey is not (MonsterActionKey.Attack or MonsterActionKey.HeavyAttack) ||
                flight.Frame < flight.Touchdown)
            {
                landingStage = 0;
                return;
            }

            // The hind feet already have HeavyLand. On a skipped frame, give
            // priority to the stronger forefoot plant rather than stacking kicks.
            bool heavy = actors.PlayingKey == MonsterActionKey.HeavyAttack;
            float elapsed = flight.Frame - flight.Touchdown;
            if (landingStage < 2 && elapsed >= (heavy ? 6 : 7))
            {
                landingStage = 2;
                var at = Footprint(palmL, palmR, origin);
                Shake(at, heavy ? 1.04f : .91f, 1.08f, true, true);
                LoosenEarth(at, heavy ? 1.16f : 1.04f);
                Sound(Cue(Accent.Thud), heavy ? .57f : .48f);
            }
            else if (landingStage == 0)
            {
                landingStage = 1;
                var at = Footprint(footL, footR, origin);
                Shake(at, heavy ? .61f : .52f, 1.32f, false, false);
                LoosenEarth(at, .83f);
            }
        }

        void DrawShockwave(float dt)
        {
            if (shockTime > .791f || !lens || shockPower <= .001f)
                return;
            float t = shockTime;
            shockTime += dt;
            float z = t * shockSpeed;
            float amp = shockPower;
            float h = Exp(-z * (deepImpact ? 6.75f : 9.76f));
            float main = z * 48.3f;
            float swing = z * 27.4f;
            float kind = deepImpact ? .975f : .817f;
            float y = .266f * Cos(main - .312f) + .102f * Sin(swing + .531f) + .087f * Cos(main * 1.694f + .3f);
            float x = .156f * Sin(main * .852f + 2.65f) + .069f * Cos(main * 1.473f - 1.32f);
            float zoom = .189f * Sin(swing - .386f) + .095f * Sin(main * 1.866f + .61f);
            float roll = .59f * Sin(main * .947f + 2.72f) + .218f * Cos(swing + .135f);
            float tail = deepImpact ? .161f * Ease(.041f, .116f, z) * (1 - Ease(.173f, .556f, z)) : 0;
            // 카메라만 고정하고 바닥 충격파와 접촉 효과는 남긴다.
            float lensForce = root.ScreenShake ? amp * (1 - Ease(.412f, .68f, t)) : 0f;
            var tr = lens.transform;
            FrameCamera();
            float vertical = (h * kind * y + tail * .68f * Cos(29.64f * z)) * lensForce;
            float hor = (h * x + tail * .41f * Sin(55.7f * z)) * lensForce;
            float dolly = (h * zoom + tail * .39f * Sin(23.6f * z)) * lensForce;
            tr.position += tr.up * vertical + tr.right * hor - tr.forward * dolly;
            float tilt = roll * h * lensForce;
            tr.rotation = cameraHome * Quaternion.Euler(0, 0, tilt);
            if (!shockRing || !earthMesh)
                return;
            float wave = 1 - Exp(-4.01f * t);
            float span = 2.36f + 2.88f * amp;
            float radius = .446f + wave * span;
            float life = (1 - Ease(.104f, .429f, t)) * amp;
            if (life > .002f)
            {
                earthMaterial.SetVector("_Pulse", new Vector4(radius, life, wave, amp));
                var draw = new RenderParams(earthMaterial)
                {
                    camera = lens,
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = false,
                    lightProbeUsage = LightProbeUsage.Off
                };
                Graphics.RenderMesh(draw, earthMesh, 0, Matrix4x4.identity);
            }

            if (t > .78f)
                return;
            var soil = dragon ? new Color(.186f, .126f, .119f) : new Color(.179f, .152f, .11f);
            var mineral = dragon ? new Color(.456f, .241f, .165f) : new Color(.424f, .357f, .211f);
            var up = Vector3.up;
            var stone = BossMatter.Surface.Stone;
            for (int i = 0; i < (deepImpact ? 93 : 51); i++)
            {
                float seed = i * 3.1189f + shockCount * .427f;
                float x0 = Scatter(seed + .615f), x1 = Scatter(seed + 1.347f), x2 = Scatter(seed + 2.65f);
                float a = i * 2.39996323f + .538f * x1;
                float distance = (.241f + .618f * x0) * span;
                float onset = -Log(Max(.022f, 1 - (distance - .43f) / span)) * .249f;
                float k = (t - onset - .019f * x1) / (.244f + .27f * x2);
                if (k <= 0 || k >= 1)
                    continue;
                float rising = Sin(PI * k);
                float progress = 1 - Pow(1 - k, 2);
                float alpha = Ease(0, .163f, k) * (1 - Ease(.42f, 1, k));
                var dir = new Vector3(Cos(a), 0, Sin(a));
                var side = Vector3.Cross(up, dir);
                var pos = shockCenter + dir * ((distance + .845f * progress) * shockRange) + up * (.092f + .21f * rising);
                if (i % 3 != 0)
                {
                    float factor = (.393f + .483f * x1) * (.89f + .84f * progress);
                    var at = pos + up * (.154f * k + .21f * x2 * rising);
                    var dirt = Color.Lerp(soil, mineral, x0);
                    Glint(at, factor, seed + x1 * k, 4, .041f + k * .878f, dirt, alpha * amp * (.543f + .16f * x1));
                }

                if (x1 > .11f)
                {
                    float rise = 4 * k * (1 - k);
                    float scale = (.04f + .069f * x2) * Min(1, amp + .08f) * Min(1, rise * 2.38f);
                    var center = shockCenter + dir * ((distance + .39f * k * x1) * shockRange) + up * (.073f + rise * (.15f + .652f * x2 * x2) * amp);
                    var edge = scale * (side * Cos(13 * k + seed) + up * Sin(13 * k + seed));
                    matter?.Carve(center - edge, center + dir * (.65f * scale), center + edge, dir, scale * .79f, scale * .472f, stone, seed, Color.Lerp(soil, mineral, x1), 4);
                }
            }
        }

        BossBeat lastShock;
        int lastPart;
        bool plantedFeet, hadBlock;
        void Landmarks(BossBeat step)
        {
            if (step == null)
                return;
            if (step != lastShock)
            {
                lastShock = step;
                lastPart = -1;
                plantedFeet = false;
                hadBlock = run.player && run.player.CurrentBlock > 0;
            }

            if (step.Entrance || step.Ally != BossAlly.None)
                return;
            if (step.Landed && lastPart != step.Part)
            {
                lastPart = step.Part;
                bool blocked = step.Blocked;
                int part = step.Part;
                if (step.Move == BossMove.Dive && part == 0)
                    Shake(heroAnchor, blocked ? .64f : 1.128f, 1.164f, true, true);
                if (step.Move == BossMove.Dive && part == 1)
                    Shake(heroAnchor, .338f, 1.58f, false, false);
                if (step.Move == BossMove.Quake)
                    Shake(heroAnchor, blocked ? .63f : .965f, .876f, true, true, Heartwood.QuakeScale);
                if (step.Move == BossMove.Bark)
                    Shake(heroAnchor, blocked ? .461f : step.Soft ? .63f : .838f, 1.24f, true, false);
                if (step.Move == BossMove.Roots && part == 0)
                    Shake(heroAnchor, blocked ? .379f : hadBlock ? .509f : .672f, 1.316f, true, false);
                if (step.Move == BossMove.Wing)
                    Shake(heroAnchor, blocked ? .275f : step.Soft ? .327f : .556f, 1.41f, false, false);
                if (step.Move == BossMove.Rain && !step.Dissipates)
                    Shake(heroAnchor, blocked ? .217f : .373f, 1.64f, false, false);
            }

            if (plantedFeet) return;
            if (step.Move == BossMove.Wing && step.Phase >= (step.Soft ? .78f : .80f))
            {
                plantedFeet = true;
                var at = Footprint(palmL, palmR, origin);
                Shake(at, step.Soft ? .42f : .62f, 1.39f, true, false);
                LoosenEarth(at, step.Soft ? .61f : .79f);
                Sound(Cue(Accent.Thud), step.Soft ? .28f : .38f);
            }
            // Only the last part of a dive vaults back to the dragon's starting point.
            if (step.Move == BossMove.Dive && (step.Part == 1 || !step.Linked) && step.Phase >= .99f)
            {
                plantedFeet = true;
                var at = Footprint(footL, footR, origin);
                Shake(at, .73f, 1.21f, true, true);
                LoosenEarth(at, .94f);
                Sound(Cue(Accent.Thud), .49f);
            }
        }
    }
}
