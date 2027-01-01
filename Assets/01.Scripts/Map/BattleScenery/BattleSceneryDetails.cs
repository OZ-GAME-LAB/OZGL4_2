using GameLab.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameLab.Scenery
{
    [DisallowMultipleComponent, AddComponentMenu("")]
    public sealed class BattleSceneryDetails : MonoBehaviour
    {
        public BattleSceneryClip clip;
        public MeshFilter[] surfaces;
        public Transform[] drifting, swaying;
        public Light[] lamps;
        public Renderer[] lanterns, shafts;
        public ParticleSystem[] particles;
        public float[] leadIn;
        public Color bounce = Color.white;
        public float fill = 1f;

        static readonly int Emission = Shader.PropertyToID("_EmissionColor");
        static readonly int Flux = Shader.PropertyToID("_Flux");

        // 시작할 때 움직이는 메시만 복제한다. 물과 천의 정점 배열은 전투가 끝날 때까지 재사용한다.
        sealed class Surface
        {
            readonly BattleSceneryClip.Track track;
            readonly Mesh mesh;
            readonly Vector3[] vertices, normals;
            readonly Color[] colors;
            readonly bool fine;
            readonly int normalFrames;
            readonly float normalRate;

            internal Surface(MeshFilter filter, BattleSceneryClip.Track source, int frames)
            {
                track = source;
                mesh = filter.mesh;
                mesh.MarkDynamic();
                if (track.positions.Length != 0)
                {
                    vertices = mesh.vertices;
                    fine = track.positions.Length == vertices.Length * frames * 6;
                }
                if (track.opacity.Length != 0 || track.colors.Length != 0) colors = mesh.colors;
                if (track.normals.Length != 0)
                {
                    normals = mesh.normals;
                    normalFrames = track.normals.Length / normals.Length;
                    normalRate = (float)normalFrames / frames;
                }
            }

            // 물결은 축당 1바이트, 이동 거리가 긴 잿가루와 불씨는 2바이트를 사용한다.
            Vector3 Read(int vertex)
            {
                var v = track.positions;
                if (fine)
                {
                    int j = vertex * 6;
                    return new Vector3(v[j] | (v[j + 1] << 8), v[j + 2] | (v[j + 3] << 8),
                        v[j + 4] | (v[j + 5] << 8));
                }
                int k = vertex * 3;
                return new Vector3(v[k], v[k + 1], v[k + 2]);
            }

            internal void Draw(int from, int to, float t)
            {
                int count = mesh.vertexCount;
                int a = from * count;
                int b = to * count;
                const MeshUpdateFlags flags = MeshUpdateFlags.DontRecalculateBounds;
                if (vertices != null)
                {
                    for (int i = 0; i < count; ++i)
                    {
                        var v = Vector3.LerpUnclamped(Read(a + i), Read(b + i), t);
                        vertices[i] = track.origin[i] + Vector3.Scale(v, track.step[i]);
                    }
                    mesh.SetVertices(vertices, 0, count, flags);
                }
                if (colors != null)
                {
                    if (track.colors.Length != 0)
                    {
                        for (int i = 0; i < count; ++i)
                            colors[i] = Color.LerpUnclamped(track.colors[a + i], track.colors[b + i], t);
                    }
                    else
                    {
                        var values = track.opacity;
                        for (int i = 0; i < count; ++i)
                        {
                            var range = track.fade[i];
                            colors[i].a = range.x + range.y * Mathf.LerpUnclamped(values[a + i], values[b + i], t);
                        }
                    }
                    mesh.SetColors(colors, 0, count, flags);
                }
                if (normals != null)
                {
                    // 밧줄의 법선은 정점보다 천천히 변해서 따로 보간한다.
                    float f = (from + t) * normalRate;
                    int n = Mathf.Min((int)f, normalFrames - 1);
                    a = n * count;
                    b = (n + 1) % normalFrames * count;
                    for (int i = 0; i < count; ++i)
                        normals[i] = Vector3.LerpUnclamped(track.normals[a + i], track.normals[b + i], f - n).normalized;
                    mesh.SetNormals(normals, 0, count, flags);
                }
            }

            internal void Release() => Object.Destroy(mesh);
        }

        UiRoot ui;
        Light front;
        Color previous;
        float originalIntensity, appliedIntensity;
        Surface[] dynamicSurfaces;
        MaterialPropertyBlock block;
        bool quiet;
        float time;

        internal void Bind(BattleStageDirector director)
        {
            if (!director) return;
            ui = director.hud ? director.hud.GetComponentInParent<UiRoot>(true) : null;
            // 트랜트 숲의 반사광은 이 전투에서만 적용한다. 주광과 윤곽 조명은 건드리지 않는다.
            if (!front && director.fillLight && fill != 1f)
            {
                front = director.fillLight;
                previous = front.color;
                front.color = bounce;
                originalIntensity = front.intensity;
                appliedIntensity = originalIntensity * fill;
                front.intensity = appliedIntensity;
            }

            if (dynamicSurfaces == null)
            {
                dynamicSurfaces = new Surface[surfaces.Length];
                for (int i = 0; i < surfaces.Length; ++i)
                    dynamicSurfaces[i] = new Surface(surfaces[i], clip.surfaces[i], clip.frames);
                if (lanterns.Length + shafts.Length > 0) block = new MaterialPropertyBlock();
                BattleSceneryGlow.Place(this, director.view, ui);
            }
            SetQuiet(ui && ui.reduceMotion);
        }

        void SetQuiet(bool value)
        {
            quiet = value;
            for (int i = 0; i < particles.Length; ++i)
            {
                var system = particles[i];
                if (quiet)
                {
                    system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                    continue;
                }
                if (leadIn[i] > 0f) system.Simulate(leadIn[i], false, true, true);
                system.Play(false);
            }
        }

        void Update()
        {
            if (dynamicSurfaces == null) return;
            if (ui && quiet != ui.reduceMotion) SetQuiet(ui.reduceMotion);
            if (quiet || clip.frames == 0 || Time.deltaTime <= 0f) return;
            time = Mathf.Repeat(time + Time.deltaTime, clip.duration);
            float sample = time * (clip.frames / clip.duration);
            int a = Mathf.Min((int)sample, clip.frames - 1);
            int b = (a + 1) % clip.frames;
            float t = sample - a;
            for (int i = 0; i < dynamicSurfaces.Length; ++i)
                dynamicSurfaces[i].Draw(a, b, t);
            for (int i = 0; i < drifting.Length; ++i)
                drifting[i].localPosition = Vector3.LerpUnclamped(
                    clip.offsets[a * drifting.Length + i], clip.offsets[b * drifting.Length + i], t);
            for (int i = 0; i < swaying.Length; ++i)
                swaying[i].localRotation = Quaternion.LerpUnclamped(
                    clip.rotations[a * swaying.Length + i], clip.rotations[b * swaying.Length + i], t);
            for (int i = 0; i < lamps.Length; ++i)
                lamps[i].intensity = Mathf.LerpUnclamped(
                    clip.intensity[a * lamps.Length + i], clip.intensity[b * lamps.Length + i], t);
            for (int i = 0; i < lanterns.Length; ++i)
            {
                block.Clear();
                block.SetColor(Emission, Color.LerpUnclamped(
                    clip.emission[a * lanterns.Length + i], clip.emission[b * lanterns.Length + i], t));
                lanterns[i].SetPropertyBlock(block);
            }
            for (int i = 0; i < shafts.Length; ++i)
            {
                block.Clear();
                block.SetFloat(Flux, Mathf.LerpUnclamped(
                    clip.flux[a * shafts.Length + i], clip.flux[b * shafts.Length + i], t));
                shafts[i].SetPropertyBlock(block);
            }
        }

        void OnDisable()
        {
            if (!front) return;
            front.color = previous;
            // 새 전투의 광량을 먼저 정한 경우에는 그 값을 보존한다.
            if (Mathf.Approximately(front.intensity, appliedIntensity)) front.intensity = originalIntensity;
            front = null;
        }

        void OnDestroy()
        {
            if (dynamicSurfaces == null) return;
            foreach (var surface in dynamicSurfaces) surface?.Release();
        }
    }
}
