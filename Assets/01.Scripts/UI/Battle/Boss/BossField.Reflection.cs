using OZGL4.Monsters;
using System.Collections.Generic;
using UnityEngine.Rendering;
using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class BossField
    {
        // The first contact refracts; the second splits the suspended plates.
        Material glassMaterial;
        Mesh glassMesh;
        BossTurn mirrored;
        readonly List<Vector3> facePoints = new(), faceNormals = new();
        readonly List<Vector4> faceTints = new(), faceUv = new();
        readonly List<int> faceIndices = new();
        float glassAge = 0, reflectAge = 100, splitAge = 100;
        int reflected = -1;
        void InitGlass()
        {
            var shader = Resources.Load<Shader>("GameLab/Boss/Facets");
            if (!shader || !shader.isSupported)
                return;
            glassMaterial = new Material(shader)
            {
                hideFlags = HideFlags.HideAndDontSave,
                renderQueue = 3042
            };
            glassMesh = new Mesh()
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            glassMesh.MarkDynamic();
            var cam = lens.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            glassMaterial.SetVector("_Energy", new Vector4(cam && cam.requiresColorTexture ? 1 : 0, 0, 0, 0));
        }

        void DisposeGlass()
        {
            if (glassMesh)
                UnityEngine.Object.Destroy(glassMesh);
            if (glassMaterial)
                UnityEngine.Object.Destroy(glassMaterial);
        }

        void DrawMirror(BossTurn s, BossBeat step)
        {
            bool upNow = step == null && s != null && s.Move == BossMove.Mirror && observed == s;
            bool closing = step is { Move: BossMove.Mirror, Ally: BossAlly.None };
            if (!upNow && !closing)
                return;
            if (upNow && mirrored != s)
            {
                mirrored = s;
                glassAge = 0;
                reflected = -1;
                reflectAge = 100;
                splitAge = 100;
                if (!glassMaterial)
                    InitGlass();
            }

            if (!glassMaterial || mirrored == null)
                return;
            int count = upNow ? Min(2, s.Direct) : reflected;
            if (count != reflected)
            {
                if (count == 1)
                    reflectAge = 0;
                if (count == 2)
                    splitAge = 0;
                if (count == 0)
                    Resonate(Foley.Mirror);
                else if (count == 1)
                {
                    Resonate(Foley.Refract);
                    Soften(.667f, .34f);
                }
                else
                {
                    Resonate(Foley.Fracture);
                    Soften(.705f, .29f);
                }

                reflected = count;
            }

            float turn = glassAge;
            glassAge += frameDelta;
            float burst = splitAge;
            float wave = reflectAge;
            splitAge += frameDelta;
            reflectAge += frameDelta;
            if (!closing && reflectAge <= .41f)
                ReflectionPath(reflectAge);
            if (closing && reflected < 2)
                PlayOnce(Foley.Unfold);
            if (count >= 2 && burst > .64f)
                return;
            var cam = lens.transform;
            var center = MirrorCenter;
            var x = cam.right;
            var y = cam.up;
            var eye = -cam.forward;
            var direction = Vector3.ProjectOnPlane(heroAnchor - origin, Vector3.up).normalized;
            var normal = (eye + .534f * direction + x * .069f).normalized;
            var across = Vector3.Cross(normal, y).normalized;
            if (Vector3.Dot(across, x) < 0)
                across = -across;
            var vertical = Vector3.Cross(across, normal).normalized;
            if (Vector3.Dot(vertical, y) < 0)
                vertical = -vertical;
            var cant = Quaternion.AngleAxis(-8.4f + 3.5f * Sin(turn * 1.617f), normal);
            across = cant * across;
            vertical = cant * vertical;
            float disappear = closing ? Ease(.02f, .81f, step.Phase) : 0;
            float show = Ease(.02f, .417f, turn) * (1 - disappear);
            float open = count == 0 ? 0 : Ease(.025f, .342f, wave);
            float broken = count >= 2 ? Ease(.012f, .496f, burst) : 0;
            float ripple = 1 - Ease(.013f, .214f, wave);
            float splitting = 1 - Ease(.024f, .247f, burst);
            float flash = Max(ripple, splitting);
            float wind = turn * 1.91f;
            var pivot = center + x * .072f + eye * (.472f - .33f * Sin(24 * wave) * ripple) + y * (.097f * Sin(2.037f * turn) + .087f);
            float hinge = 1 - Ease(0, .575f, turn);
            float release = Ease(.05f, .525f, burst);
            if (count < 2)
                release = 0;
            if (show < .001f)
                return;
            glassMaterial.SetVector("_Chime", new Vector4(turn, open, flash, release));
            var blue = Color.Lerp(new Color(.424f, .274f, 1.476f), new Color(1.64f, .731f, .131f), open);
            var white = Color.Lerp(new Color(1.31f, 1.39f, 2.58f), new Color(1.62f, 1.38f, .76f), open);
            for (int n = 0; n < 7; ++n)
            {
                int ix = (n + 1) / 2;
                float signed = n % 2 == 0 ? 1 : -1;
                bool core = n == 0;
                float phase = .46f * ix + signed * .41f;
                float drift = turn * 1.77f + signed * .35f;
                float tick = Sin(drift + .71f * ix);
                var outwards = across * signed;
                float c = ix - 1;
                float delay = core ? 0 : .039f + .049f * c;
                float showPiece = Ease(delay, delay + .326f, turn) * (1 - disappear);
                float closingArc = 1 - showPiece;
                float exposed = 1 - .19f * open;
                float bloom = showPiece * (1 - .2f * open) * (1 - Ease(.14f, .569f, burst) * (count >= 2 ? 1 : 0));
                if (bloom < .001f)
                    continue;
                var baseAt = core ? pivot - vertical * (.858f + .063f * tick) + normal * .076f : pivot + outwards * (.241f + .071f * c + .309f * open) + vertical * (-.302f - .285f * c - .056f * open) + eye * (.07f - .08f * c);
                var apex = core ? pivot + vertical * (.887f + .084f * tick) + normal * .115f : pivot + outwards * (1.589f + .147f * tick - .093f * c + .22f * open) + vertical * (1.293f - .698f * c + .097f * tick - .442f * open) + normal * (-.815f + .194f * c + .13f * tick);
                var mid = core ? Vector3.Lerp(baseAt, apex, .50f) + normal * .148f : Vector3.Lerp(baseAt, apex, .55f) + outwards * (.219f - .058f * c) + vertical * (-.63f + .235f * c) + eye * .13f;
                float weight = core ? .393f : .254f - .057f * c;
                float rotation = (core ? 11.42f : 17.25f) * Sin(wind + phase) + 28.14f * closingArc;
                float catchA = Ease(.06f, .24f, wave) * (1 - Ease(.32f, .517f, wave));
                rotation += signed * (21.53f * catchA + 13 * open);
                var longAxis = (apex - baseAt).normalized;
                var side = (Quaternion.AngleAxis(rotation, longAxis) * Vector3.Cross(longAxis, normal)).normalized;
                float fold = core ? 0 : 1;
                Vector3 Center(float t)
                {
                    var p = Vector3.Lerp(Vector3.Lerp(baseAt, mid, t), Vector3.Lerp(mid, apex, t), t);
                    return p + normal * (Sin(t * 3.14159f) * .138f) + outwards * .032f * Sin(4.61f * t + phase);
                }

                float Radius(float t)
                {
                    float width = Max(.004f, Sin(t * 3.14159265f));
                    width = Pow(width, .78f);
                    if (!core)
                        width *= 1.176f - .41f * t;
                    return width * weight * (.73f + .27f * showPiece) * exposed;
                }

                int pieces = core ? 5 : 4;
                for (int panel = 0; panel < pieces; panel++)
                {
                    float id = n * 17 + panel * 5.41f;
                    float h = Scatter(id + .2f);
                    float m = Scatter(id + 5.13f);
                    float basis = panel / (float)pieces;
                    float seam = (core ? 1.21f : 1) * .192f * (h - .5f);
                    float openness = open * (1 - release);
                    float pull = closingArc * (1 - disappear) + .39f * disappear;
                    float fraction = (panel + .5f) / pieces;
                    var org = Center(fraction);
                    var slide = (org - pivot).normalized * 1.41f + across * ((m - .5f) * 1.94f) + vertical * (h - .41f) + normal * ((m - .14f) * 1.46f);
                    float fall = burst < 1 && count >= 2 ? burst : 0;
                    float angle = (pull * 22 + release * (91 + 234 * h) + openness * (h - .5f) * 28) * signed;
                    var orient = Quaternion.AngleAxis(angle, (longAxis + side * (h - .41f)).normalized) * Quaternion.AngleAxis((.5f - h) * 121 * release, vertical);
                    var offset = slide * ((.673f + .438f * m) * release + .056f * openness) + outwards * (pull * .74f * fold) + vertical * (pull * (.455f - .23f * c) - fall * fall * 4.51f) - normal * (pull * 1.24f);
                    Vector3 Point(float u, float v)
                    {
                        float e = Min(v, 1 - v);
                        float depth = (.69f - .442f * Abs(u) - .157f * Ease(.74f, 1, Abs(u)));
                        float split = Sin(v * 3.14f) * .171f * Sin(panel * 2.23f + u * 1.95f);
                        float along = (panel + v) / pieces;
                        along += .036f * Sin(along * 3.14159f) * Sin(along * 11.73f + phase) * u;
                        var res = Center(along) + (side * u + normal * depth) * Radius(along);
                        return org + offset + orient * (res - org) * (1 - release * .91f);
                    }

                    float Axis(int k) => k == 0 ? -1 : k == 1 ? -.843f : k == 2 ? -.115f : k == 3 ? .843f : 1;
                    for (int col = 0; col < 4; col++)
                    {
                        float x0 = Axis(col);
                        float x1 = Axis(col + 1);
                        var a = Point(x0, 0);
                        var b = Point(x1, 0);
                        var d = Point(x0, 1);
                        var e = Point(x1, 1);
                        var face = Vector3.Cross(e - a, d - b).normalized;
                        float halo = col == 0 || col == 3 ? 1 : 0;
                        var plane = new Vector4(face.x, face.y, face.z, phase);
                        void Add(Vector3 p, float u, float v)
                        {
                            facePoints.Add(p);
                            faceTints.Add(new Vector4(u, (panel + v) / pieces, halo, bloom));
                            faceUv.Add(plane);
                            faceNormals.Add(new Vector3(Vector3.Dot(p - pivot, across), Vector3.Dot(p - pivot, vertical), n));
                        }

                        int j = facePoints.Count;
                        Add(a, x0, 0);
                        Add(b, x1, 0);
                        Add(d, x0, 1);
                        Add(e, x1, 1);
                        faceIndices.AddRange(new[] { j, j + 1, j + 2, j + 2, j + 1, j + 3 });
                    }
                }

                if (count < 2)
                {
                    var point = Center(.934f) + outwards * (closingArc * .73f * fold) + vertical * (closingArc * (.43f - .21f * c)) - normal * (closingArc * 1.24f);
                    float sheen = Pow(Max(0, Sin(turn * 4.91f + phase * 2.83f)), 5);
                    Glint(point + eye * .13f, .254f + .094f * sheen, 0, 5, turn, white, bloom * (.226f + .716f * sheen));
                    Glint(Center(.56f) - eye * .24f, .62f, 0, 5, turn, blue, .511f * bloom);
                }
            }

            if (facePoints.Count > 0)
            {
                glassMesh.Clear();
                glassMesh.SetVertices(facePoints);
                glassMesh.SetUVs(0, faceTints);
                glassMesh.SetUVs(1, faceUv);
                glassMesh.SetUVs(2, faceNormals);
                glassMesh.SetTriangles(faceIndices, 0);
                var draw = new RenderParams(glassMaterial)
                {
                    camera = lens,
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = false,
                    lightProbeUsage = LightProbeUsage.Off
                };
                Graphics.RenderMesh(draw, glassMesh, 0, Matrix4x4.identity);
            }

            facePoints.Clear();
            faceTints.Clear();
            faceUv.Clear();
            faceNormals.Clear();
            faceIndices.Clear();
            var active = show * (1 - release);
            Glint(pivot, .96f, 0, 5, turn, blue, (.357f + 1.58f * flash) * active);
            if (count > 0 && (wave < .448f || burst < .595f))
            {
                float t = count == 1 ? wave : burst;
                for (int j = 0; j < (count == 1 ? 16 : 49); j++)
                {
                    float a = j * 2.39996f;
                    float h = Scatter(j + 7f);
                    float age = Clamp01(t / (.283f + .31f * h));
                    float e = 1 - Pow(1 - age, 2.06f);
                    var arm = (across * Cos(a) + vertical * Sin(a));
                    var d = arm * (.74f + 1.21f * h) + eye * (.39f + .329f * Sin(a));
                    var pos = pivot + arm * (.91f * Sin(a * 2.71f)) + d * e - Vector3.up * (age * age * .82f);
                    float gain = 1 - Ease(.05f, 1f, age);
                    Trace(x => pos + d * ((x - 1) * (.23f - .157f * age)), .024f + .021f * h, 7, 0, white, gain, 5);
                    Glint(pos, .128f + .093f * h, 0, 5, age, blue, gain);
                }
            }

            if (wave < .31f && count == 1)
            {
                float arc = Ease(.009f, .227f, wave);
                var goal = playerCenter + eye * .42f;
                float intensity = Ease(.009f, .067f, wave) * (1 - Ease(.222f, .31f, wave));
                for (int i = -1; i <= 1; i += 2)
                {
                    Vector3 Flow(float t)
                    {
                        float k = Lerp(Max(0, arc - .79f), arc, t);
                        var p = Vector3.Lerp(pivot + across * (.883f * i), goal, k);
                        return p + (vertical * (1.187f - .26f * i) + across * (.627f * i) + eye * .799f) * Sin(k * 3.141593f);
                    }

                    Trace(Flow, .29f, 0, turn * 8, blue, intensity * .807f, 17);
                    Trace(Flow, .119f, 2, turn * 6, white, intensity * 1.39f, 17);
                    Glint(Flow(1), .411f, 0, 5, turn, white, intensity * 1.04f);
                }
            }
        }

        void ReflectionPath(float waveTime)
        {
            float h = Ease(.011f, .229f, waveTime);
            float k = Ease(.011f, .074f, waveTime) * (1 - Ease(.21f, .41f, waveTime));
            var from = MirrorCenter - lens.transform.forward * .31f;
            var end = playerCenter - lens.transform.forward * .28f;
            var violet = new Color(1.268f, .56f, 2.16f);
            Vector3 Reflect(float u) => Vector3.Lerp(from, end, u) + (Vector3.up * .673f + lens.transform.right * .41f) * Sin(PI * u);
            Trace(q => Reflect(Lerp(Max(0, h - .838f), h, q)), .241f, 0, waveTime * 7, violet, k);
            Trace(q => Reflect(Lerp(Max(0, h - .762f), h, q)), .119f, 2, waveTime * 7, Color.white, k * 1.39f);
            Glint(Reflect(h), .47f, 0, 5, h, violet, k);
            if (waveTime >= .207f)
                particles.Opening(end, InverseLerp(.207f, .44f, waveTime), violet, .72f);
        }
    }
}
