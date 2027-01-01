using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace OZGL4.Monsters
{
    // 한 전장에서 순차적으로 재생되는 모든 기사가 연기 두 개와 잔상 버퍼를 공유한다.
    internal sealed class KnightShadow
    {
        readonly GameObject root;
        readonly Material ink, dust, haze;
        readonly Texture2D shadow;
        readonly MeshRenderer pad;
        readonly Smoke appear, disappear;
        readonly LineRenderer[] lines = new LineRenderer[50];
        readonly LineRenderer[] sparks = new LineRenderer[12];
        readonly Gradient gradient = new();
        readonly GradientColorKey[] colors = new GradientColorKey[2];
        readonly GradientAlphaKey[] alpha = new GradientAlphaKey[3];
        static readonly Vector3 Up = Vector3.up;
        static readonly Color Night = new(.017f, .016f, .059f);
        static readonly Color Purple = new(.36f, .28f, .74f);
        static readonly Color Silver = new(.66f, .72f, 1);

        static float S(float a, float b, float t) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));
        static float Pulse(float a, float b, float c, float d, float t) => S(a, b, t) * (1 - S(c, d, t));
        static float Rand(int i) => Mathf.Repeat(Mathf.Sin(i * 32.716f) * 4872f, 1);

        internal sealed class Smoke
        {
            readonly Transform anchor;
            readonly ParticleSystem system;
            readonly Material mat;
            readonly bool entering;

            internal Smoke(GameObject source, Transform parent, bool arrival)
            {
                entering = arrival;
                anchor = Object.Instantiate(source, parent).transform;
                system = anchor.GetComponentInChildren<ParticleSystem>(true);
                system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                system.useAutoRandomSeed = false;
                system.randomSeed = (uint)(143 + system.name.Length);
                var main = system.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                var emission = system.emission;
                var burst = emission.GetBurst(0);
                burst.count = 3;
                emission.SetBurst(0, burst);
                var renderer = system.GetComponent<ParticleSystemRenderer>();
                mat = new Material(renderer.sharedMaterial);
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.SetFloat("_AlphaCutoffEnable", 0);
                renderer.sharedMaterial = mat;
            }

            internal void Draw(Vector3 at, Vector3 forward, bool atHome, float f, float scale, float density = 0)
            {
                float t = entering ? (f - 17) / 33 : (f - 1) / 32;
                bool visible = t > 0 && t < 1;
                anchor.gameObject.SetActive(visible);
                if (!visible) return;
                float a = Pulse(.018f, .25f, .45f, .93f, t);
                mat.SetFloat("_VertexAlphaThreshold", Mathf.Lerp(.98f, .25f-.182f*density, a));
                mat.SetFloat("_VertexAlphaMultiplier", (1.45f+.564f*density)*a);
                mat.SetColor("_Color", density > 0
                    ? new Color(1.69f, 2.29f, 5.81f, (.52f+.32f*density)*a)
                    : new Color(2.36f, 2.16f, 6.3f, .52f*a));
                float height = .04f + (entering ? .13f*(1-S(.03f, .69f, t)) : .21f*S(.09f, .86f, t));
                float z = (atHome ? -.245f : -.06f) + (entering ? -.065f : .065f);
                anchor.SetPositionAndRotation(at + scale * (Up*height + forward*z), Quaternion.LookRotation(forward));
                float y = entering ? .46f-.22f*S(.25f,.87f,t) : .25f+.28f*S(.04f,.66f,t);
                anchor.localScale = new Vector3(.52f, y, .46f) * scale;
                system.Simulate(.54f + 1.38f*t, false, true, true);
            }

            internal void Dispose() => Object.Destroy(mat);
        }

        internal KnightShadow(Transform owner, KnightVeilMotion source)
        {
            root = new GameObject("Knight shadow");
            root.transform.SetParent(owner, true);
            root.SetActive(false);
            appear = new Smoke(source.smokeIn, root.transform, true);
            disappear = new Smoke(source.smokeOut, root.transform, false);
            ink = new Material(source.thread);
            dust = new Material(Shader.Find("Sprites/Default"));
            shadow = new Texture2D(128, 128, TextureFormat.RGBA32, false);
            for (int y = 0; y < 128; y++)
                for (int x = 0; x < 128; x++)
                {
                    float r = new Vector2(x - 63.5f, y - 63.5f).sqrMagnitude / 4096;
                    shadow.SetPixel(x, y, new Color(.035f, .047f, .08f, .63f * Mathf.Pow(Mathf.Max(0, 1-r), 3)));
                }
            shadow.Apply(false, true);
            haze = new Material(dust) { mainTexture = shadow };
            pad = new GameObject("Haze").AddComponent<MeshRenderer>();
            pad.transform.SetParent(root.transform, false);
            pad.gameObject.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            pad.sharedMaterial = haze;
            pad.shadowCastingMode = ShadowCastingMode.Off;
            for (int j = 0; j < lines.Length; j++) lines[j] = Line(j < 44 ? dust : ink, j < 44 ? 3 : 22);
            for (int j = 0; j < sparks.Length; j++) sparks[j] = Line(dust, 2);
        }

        LineRenderer Line(Material material, int count)
        {
            var line = new GameObject("Trail").AddComponent<LineRenderer>();
            line.transform.SetParent(root.transform, false);
            line.sharedMaterial = material;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.positionCount = count;
            line.numCapVertices = line.numCornerVertices = 1;
            line.enabled = false;
            return line;
        }

        internal void Draw(float u, bool outbound, float peak, Transform face, float size, float smokeScale,
            Vector3 home, Vector3 goal, Vector3 exit, Vector3 from, Vector3 to, ChaSpellGlow glow)
        {
            if (!root.activeSelf) root.SetActive(true);
            var forward = face.forward;
            float scale = size * smokeScale;
            disappear.Draw(outbound ? home : exit, forward, outbound, u, scale);
            appear.Draw(outbound ? goal : home, forward, !outbound, u, scale);
            var center = outbound ? from : to;
            var dest = outbound ? to : from;
            pad.enabled = peak > 0;
            float radial = (1.57f + S(23, 42, u)*.62f)*size;
            pad.transform.localScale = new Vector3(radial*.81f, radial, 1);
            pad.transform.SetPositionAndRotation((u < 21 ? center : dest) + Up*.009f, face.rotation * Quaternion.Euler(90,0,0));
            haze.color = new Color(.71f, .52f, 1, peak);
            ink.SetFloat("_Travel", u*.102f);
            foreach (var line in lines) line.enabled = false;
            if (u < 1 || u > 42) return;
            var side = face.right * size;
            var fw = forward * size;
            var up = Up * size;
            for (int j = 0; j < lines.Length; j++)
            {
                float a = Rand(j+402), b = Rand(j+718), c = Rand(j+81);
                var line = lines[j];
                if (j < 44)
                {
                    float delay = a*10;
                    float alive = Pulse(6+delay, 13+delay, 22+delay, 29+delay, u);
                    if (alive < .0001f) continue;
                    float q = S(6+delay, 25+delay, u);
                    var start = Vector3.Lerp(center, dest, S(13+delay*.72f, 23+delay*.72f, u));
                    float angle = c*6.2832f + q*3.8f;
                    float radius = .14f + .33f*b + Mathf.Sin(q*Mathf.PI)*.1f;
                    float height = .1f + (1.32f*a+.23f)*(.72f+.28f*Mathf.Sin(q*3.14f)) + .16f*Mathf.Cos(angle);
                    var pos = start + fw*(Mathf.Cos(angle)*radius*.89f) + side*(Mathf.Sin(angle)*radius) + up*height;
                    float fast = Pulse(12+delay*.72f,17+delay*.72f,20+delay*.72f,26+delay*.72f,u);
                    var drag = up*(.028f+.042f*b) + fw*((outbound?1:-1)*(.042f+fast*.073f) + Mathf.Sin(angle)*.058f)
                        + side*.04f*Mathf.Cos(angle);
                    bool hot = j % 5 == 0;
                    Color col = hot ? Color.Lerp(Purple, Silver, .56f) : Night;
                    col.a = alive*(hot ? .85f : .53f);
                    line.startColor = col;
                    col.a = 0;
                    line.endColor = col;
                    line.enabled = true;
                    line.startWidth = (hot ? .012f : .009f+.011f*c)*alive*size;
                    line.endWidth = 0;
                    line.SetPosition(0, pos);
                    line.SetPosition(1, pos - drag*.41f + side*.014f);
                    line.SetPosition(2, pos - drag);
                    if (j%10 == 0) glow.Dot(pos, .125f*size, Purple, .17f*alive);
                    continue;
                }
                float lag = (j-44)*.85f;
                float amount = Pulse(10+lag, 17+lag, 23+lag, 31+lag, u);
                if (amount < .0001f) continue;
                float phase = S(12+lag, 28+lag, u);
                var tint = j == 46 ? new Color(.22f, .17f, .44f) : Night;
                colors[0] = new GradientColorKey(tint, 0);
                colors[1] = new GradientColorKey(tint, 1);
                alpha[1] = new GradientAlphaKey(amount*(j == 46 ? .53f : .70f), .53f);
                alpha[2] = new GradientAlphaKey(0, 1);
                gradient.SetKeys(colors, alpha);
                line.colorGradient = gradient;
                line.enabled = true;
                line.startWidth = (j == 46 ? .10f : .34f+.18f*c)*amount*size;
                line.endWidth = line.startWidth*.55f;
                for (int n = 0; n < 22; n++)
                {
                    float travel = Mathf.Clamp01(phase + (n/21f-.5f)*.46f);
                    float angle = travel*8.1f + c*6.28f + phase*3.2f;
                    var pos = Vector3.Lerp(center, dest, travel) + side*(.27f*Mathf.Cos(angle))
                        + up*(.3f+.59f*a+.16f*Mathf.Cos(angle)+.22f*Mathf.Sin(Mathf.PI*travel));
                    line.SetPosition(n, pos);
                }
            }
        }

        internal void Strike(float age, Vector3 contact, Transform face)
        {
            float t = Mathf.Max(.06f, age/13);
            for (int i = 0; i < sparks.Length; i++)
            {
                var line = sparks[i];
                line.enabled = age >= 0 && t < 1;
                if (!line.enabled) continue;
                var dir = (Up*Mathf.Sin(i*2.4f) + face.right*Mathf.Cos(i*2.4f) + face.forward*(Rand(i+1)*.9f-.35f)).normalized;
                var end = contact + (dir*(1-(1-t)*(1-t))*(.23f+Rand(i+2)*.43f)-Up*t*t*.25f)*1.32f;
                line.startColor = line.endColor = i%3 == 0 ? new Color(1,.98f,.86f) : new Color(1,.78f,.36f);
                line.startWidth = .021f*(1-t)*1.32f;
                line.endWidth = 0;
                line.SetPosition(0, end);
                line.SetPosition(1, end-dir*1.32f*(1-t)*.19f);
            }
        }

        internal void Clear() => root.SetActive(false);

        internal void Dispose()
        {
            appear.Dispose();
            disappear.Dispose();
            Object.Destroy(root);
            Object.Destroy(ink);
            Object.Destroy(dust);
            Object.Destroy(haze);
            Object.Destroy(shadow);
        }
    }
}
