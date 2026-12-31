using GameLab.UI;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using System.Collections.Generic;
using Object = UnityEngine.Object;

public sealed partial class ClockworkActor
{
    sealed partial class Meridian
    {
        // 금속은 미리 만든 한 개의 스킨을 쓴다. 구동부는 강체 축 16개, 손목과 빛은 동적 메시다.
        GameObject carriage;
        SkinnedMeshRenderer casing;
        Transform[] axles;
        readonly MaterialPropertyBlock iris = new();
        static readonly int ShellColor = Shader.PropertyToID("_BaseColor");
        static readonly int CoreColor = Shader.PropertyToID("_EmissionColor");
        Mesh casework, filaments, dustMesh;
        MeshRenderer metalDraw, dialDraw, dustOutput;
        BattleFootsteps footsteps;
        Camera lens;
        bool mutedVisual;
        readonly List<Vector3> caseV = new(2048), glowV = new(1280), dustPos = new(1024);
        readonly List<int> bronzeI = new(2048), copperI = new(1024), globeI = new(64), steelI = new(2048), glowI = new(2048), dustIx = new(1536);
        readonly List<Vector4> glowUV = new(1280), dustTex = new(1024);
        readonly List<Color> glowC = new(1280), dustCol = new(1024);
        readonly Vector3[] path = new Vector3[6];
        bool Mount()
        {
            var rig = Resources.Load<GameObject>("ClockworkArmillary");
            if (!rig)
                return false;
            carriage = Object.Instantiate(rig, kt, false);
            carriage.transform.localScale = Vector3.one / Mathf.Max(.0001f, kt.lossyScale.x);
            foreach (var child in carriage.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = kt.gameObject.layer;
            casing = carriage.GetComponentInChildren<SkinnedMeshRenderer>();
            if (!casing || !casing.sharedMesh || casing.bones.Length != countBones || casing.sharedMaterials.Length != 4)
            {
                Object.Destroy(carriage);
                return false;
            }

            axles = casing.bones;
            var steel = casing.sharedMaterials;
            metalDraw = Surface("Wrist valves", out casework, steel);
            dialDraw = Surface("Current", out filaments, owner.filigree);
            var steam = Resources.Load<Material>("FootDust");
            if (steam)
                dustOutput = Surface("Exhaust", out dustMesh, steam);
            return true;
        }

        MeshRenderer Surface(string label, out Mesh mesh, params Material[] materials)
        {
            var surface = new GameObject(label)
            {
                layer = kt.gameObject.layer
            };
            surface.transform.SetParent(carriage.transform, false);
            mesh = new Mesh
            {
                name = label
            };
            mesh.MarkDynamic();
            surface.AddComponent<MeshFilter>().sharedMesh = mesh;
            var output = surface.AddComponent<MeshRenderer>();
            output.enabled = false;
            output.sharedMaterials = materials;
            output.receiveShadows = false;
            output.shadowCastingMode = ShadowCastingMode.Off;
            output.lightProbeUsage = LightProbeUsage.Off;
            output.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return output;
        }

        internal void Dispose()
        {
            footsteps?.Dispose();
            if (carriage)
                Object.Destroy(carriage);
            if (casework)
                Object.Destroy(casework);
            if (filaments)
                Object.Destroy(filaments);
            if (dustMesh)
                Object.Destroy(dustMesh);
        }

        internal void TrackFeet()
        {
            if (Active && footsteps == null && lens && owner.ui)
                footsteps = new BattleFootsteps(kt, lens, owner.ui);
            if (footsteps == null)
                return;
            if (Active)
                footsteps.Draw(owner.host, soles[0], soles[1], home.y, banks[stroke].near, hipsJoint,
                    pairedLanding: Returning && banks[stroke].near && ReturnAge(stroke) >= 10);
            else
                footsteps.Draw(owner.host);
        }

        internal void Idle(float dt)
        {
            if (!Ready)
                return;
            if (!owner.ui || !owner.ui.reduceMotion)
                spinAt -= dt * .428f;
            angleClock = spinAt;
            DrawDial(0, 0, 0, 0, 0, 0, 0);
            RenderMist();
            TrackFeet();
        }

        void Localize(List<Vector3> points)
        {
            var inverse = carriage.transform.worldToLocalMatrix;
            for (int j = 0; j < points.Count; j++)
                points[j] = inverse.MultiplyPoint3x4(points[j]);
        }

        void BeginDraw()
        {
            lens = effects.View;
            if (!lens)
                lens = Camera.main;
            mutedVisual = !lens || owner.ui && owner.ui.reduceMotion;
            cx = lens ? lens.transform.right : Vector3.right;
            cy = lens ? lens.transform.up : Vector3.up;
            eye = lens ? -lens.transform.forward : Vector3.back;
            copperI.Clear();
            globeI.Clear();
            caseV.Clear();
            bronzeI.Clear();
            steelI.Clear();
            glowV.Clear();
            glowUV.Clear();
            glowC.Clear();
            glowI.Clear();
        }

        void EndDraw()
        {
            metalDraw.enabled = caseV.Count > 0 && !mutedVisual;
            if (metalDraw.enabled)
            {
                Localize(caseV);
                casework.Clear();
                casework.SetVertices(caseV);
                casework.subMeshCount = 4;
                casework.SetTriangles(steelI, 0, false);
                casework.SetTriangles(bronzeI, 1, false);
                casework.SetTriangles(copperI, 2, false);
                casework.SetTriangles(globeI, 3, false);
                casework.RecalculateBounds();
                casework.RecalculateNormals();
            }

            dialDraw.enabled = glowI.Count > 0 && !mutedVisual;
            if (dialDraw.enabled)
            {
                Localize(glowV);
                filaments.Clear();
                filaments.SetVertices(glowV);
                filaments.SetUVs(0, glowUV);
                filaments.SetColors(glowC);
                filaments.SetTriangles(glowI, 0, true);
            }
        }

        float steamAge;
        int spray;
        void RenderMist()
        {
            if (!dustOutput)
                return;
            steamAge += Time.deltaTime * 60;
            if (mutedVisual)
                haze.Clear();
            if (haze.Count == 0)
            {
                dustOutput.enabled = false;
                return;
            }

            dustPos.Clear();
            dustCol.Clear();
            dustIx.Clear();
            dustTex.Clear();
            ExhaustClouds(cx, cy);
            dustOutput.enabled = dustPos.Count > 0;
            if (!dustOutput.enabled)
                return;
            Localize(dustPos);
            dustMesh.Clear();
            dustMesh.SetVertices(dustPos);
            dustMesh.SetUVs(0, dustTex);
            dustMesh.SetColors(dustCol);
            dustMesh.SetTriangles(dustIx, 0, true);
        }

        void LitQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color tint, float u, float v, int type = 0, float ray = 0)
        {
            if (u <= .002f && v <= .002f)
                return;
            int i = glowV.Count;
            float start = type == 1 ? -1f : 0f;
            float bot = type == 3 ? 0f : -1f;
            glowV.Add(a);
            glowV.Add(b);
            glowV.Add(c);
            glowV.Add(d);
            tint.a = u;
            glowC.Add(tint);
            glowC.Add(tint);
            tint.a = v;
            glowC.Add(tint);
            glowC.Add(tint);
            glowUV.Add(new Vector4(start, bot, type, ray));
            glowUV.Add(new Vector4(start, 1, type, ray));
            glowUV.Add(new Vector4(1, 1, type, ray));
            glowUV.Add(new Vector4(1, bot, type, ray));
            glowI.Add(i);
            glowI.Add(i + 1);
            glowI.Add(i + 2);
            glowI.Add(i);
            glowI.Add(i + 2);
            glowI.Add(i + 3);
        }

        void Rail(Vector3 a, Vector3 b, Color c, float w, float intensity, float fade = 1)
        {
            if (intensity < .004f)
                return;
            var dx = Vector3.Cross(b - a, eye).normalized * w;
            LitQuad(a - dx, a + dx, b + dx, b - dx, c, intensity * fade, intensity);
        }

        void Jewel(Vector3 pos, Color c, float radius, float intensity, float rays = 0)
        {
            Vector3 a = cx * radius, b = cy * radius;
            LitQuad(pos - a - b, pos - a + b, pos + a + b, pos + a - b, c, intensity, intensity, 1, rays);
        }

        void Lens(Vector3 pos, Vector3 x, Vector3 y, float a, float span, float radius, float width, Color c, float value, int seg)
        {
            if (value < .002f)
                return;
            var p = pos + Ax(x, y, a) * radius;
            for (int i = 1; i <= seg; i++)
            {
                var q = pos + Ax(x, y, a + span * i / seg) * radius;
                Rail(p, q, c, width, value);
                p = q;
            }
        }

        void Plate(Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool gold)
        {
            var list = gold ? bronzeI : steelI;
            int i = caseV.Count;
            caseV.Add(a);
            caseV.Add(b);
            caseV.Add(c);
            caseV.Add(d);
            list.Add(i);
            list.Add(i + 1);
            list.Add(i + 2);
            list.Add(i);
            list.Add(i + 2);
            list.Add(i + 3);
        }

        void Rim(Vector3 center, Vector3 x, Vector3 y, float ri, float ro, float z, float start, float length, bool gold, int steps)
        {
            var n = Vector3.Cross(x, y);
            float taper = Mathf.Min(.006f, z * .33f);
            Vector3 q = Ax(x, y, start), dz = n * z;
            for (int i = 1; i <= steps; i++)
            {
                Vector3 p = Ax(x, y, start + length * i / steps);
                Vector3 a = center + q * ri, b = center + q * ro, c = center + p * ro, d = center + p * ri;
                Vector3 e = b + dz - q * taper, j = c + dz - p * taper;
                Plate(a + dz, e, j, d + dz, gold);
                Plate(b, c, c + dz - n * taper, b + dz - n * taper, gold);
                Plate(b + dz - n * taper, c + dz - n * taper, j, e, gold);
                if (length < Tau * .998f)
                {
                    if (i == 1)
                        Plate(a, b, b + dz, a + dz, gold);
                    if (i == steps)
                        Plate(c, d, d + dz, c + dz, gold);
                }

                q = p;
            }
        }

        void Skin(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int finish)
        {
            var l = finish == 1 ? bronzeI : finish == 2 ? copperI : finish == 3 ? globeI : steelI;
            int z = caseV.Count;
            caseV.Add(a);
            caseV.Add(b);
            caseV.Add(c);
            caseV.Add(d);
            l.Add(z);
            l.Add(z + 1);
            l.Add(z + 2);
            l.Add(z);
            l.Add(z + 2);
            l.Add(z + 3);
        }

        void Hoop(Vector3 center, Vector3 x, Vector3 y, float ri, float ro, float half, int face, int lip, int slices = 40, float start = 0, float extent = Tau)
        {
            if (half <= .00008f || ro <= ri || extent < .002f)
                return;
            Vector3 n = Vector3.Cross(x, y);
            float taper = Mathf.Min((ro - ri) * .23f, half * .46f);
            var a = Ax(x, y, start);
            var v = n * half;
            var t = n * (half - taper);
            for (int j = 1; j <= slices; j++)
            {
                var b = Ax(x, y, start + extent * j / slices);
                var l = center + a * ri;
                var r = center + a * ro;
                var g = center + b * ri;
                var h = center + b * ro;
                var u = l + a * taper;
                var w = r - a * taper;
                var m = g + b * taper;
                var s = h - b * taper;
                Skin(u + v, w + v, s + v, m + v, face);
                Skin(m - v, s - v, w - v, u - v, face);
                Skin(r - t, h - t, h + t, r + t, lip);
                Skin(g - t, l - t, l + t, g + t, lip);
                Skin(r + t, h + t, s + v, w + v, lip);
                Skin(h - t, r - t, w - v, s - v, lip);
                Skin(g + t, l + t, u + v, m + v, lip);
                Skin(l - t, g - t, m - v, u - v, lip);
                if (extent < Tau - .001f)
                {
                    if (j == 1)
                        Skin(l - t, r - t, r + t, l + t, face);
                    if (j == slices)
                        Skin(h - t, g - t, g + t, h + t, face);
                }

                a = b;
            }
        }

        void Drum(Vector3 p, Vector3 d, Vector3 tangent, float inner, float outer, float depth, int face, int lip, int segments = 10)
        {
            if (depth <= .0001f)
                return;
            var x = Vector3.ProjectOnPlane(tangent, d).normalized;
            if (x.sqrMagnitude < .64f)
                x = Vector3.ProjectOnPlane(Mathf.Abs(d.y) > .91f ? Vector3.forward : Vector3.up, d).normalized;
            var y = Vector3.Cross(d, x);
            Hoop(p + d * depth * .5f, x, y, inner, outer, depth * .5f, face, lip, segments);
        }
    }
}
