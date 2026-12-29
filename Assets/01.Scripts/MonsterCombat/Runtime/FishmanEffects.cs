using UnityEngine;
using UnityEngine.Rendering;

namespace OZGL4.Monsters
{
    // 같은 메시와 재질의 물보라, 흙먼지와 잔상은 한 묶음으로 그린다.
    internal sealed class FishmanEffects
    {
        Matrix4x4[] instances = System.Array.Empty<Matrix4x4>();

        // 원본 잔상의 분포는 남기고, 시전 거리와 투척 높이가 달라져도 발사체 앞에 뜨지 않게 한다.
        internal readonly struct Flight
        {
            readonly Vector3 start, delta;
            readonly float bend, front;
            readonly float thickness;
            public float Thickness => thickness > 0 ? thickness : 1f;
            public Flight(Vector3 from, Vector3 to, float height, float progress, float streakSize)
            {
                start = from;
                thickness = streakSize;
                delta = to - from;
                bend = height * Vector3.ProjectOnPlane(delta, Vector3.up).magnitude;
                front = progress * (.88f + .12f * progress);
            }
            public Vector3 Trail(Vector3 original, float fraction)
            {
                if (fraction <= .001f || bend <= 0) return original;
                float u = Mathf.Min(fraction, front);
                var center = start + u * delta + Vector3.up * (4f * u * (1 - u) * bend);
                return center + Vector3.ClampMagnitude(original - center, .34f) * .44f;
            }
        }

        internal void Draw(FishmanArt.Take take, float frame, Matrix4x4 localToWorld,
            Vector3 adjustment, bool impactOnly = false, Flight flight = default)
        {
            foreach (var stroke in take.effects)
            {
                var parts = stroke.particles;
                if (instances.Length < parts.Length) instances = new Matrix4x4[parts.Length];
                int count = 0;
                foreach (var part in parts)
                {
                    if (impactOnly && !part.impact) continue;
                    float at = frame - part.start;
                    if (at < 0 || at >= part.frames.Length) continue;
                    int i = (int)at;
                    ref var a = ref part.frames[i];
                    ref var b = ref part.frames[Mathf.Min(i + 1, part.frames.Length - 1)];
                    float t = at - i;
                    var position = Vector3.Lerp(a.position, b.position, t);
                    float travel = Mathf.Lerp(a.travel, b.travel, t);
                    position += adjustment * travel;
                    var size = Vector3.Lerp(a.scale, b.scale, t);
                    if (!part.impact)
                    {
                        position = flight.Trail(position, travel);
                        size *= flight.Thickness;
                    }
                    instances[count++] = localToWorld * Matrix4x4.TRS(position,
                        Quaternion.Lerp(a.rotation, b.rotation, t), size);
                }
                if (count == 0) continue;
                var render = new RenderParams(stroke.material)
                {
                    receiveShadows = false,
                    shadowCastingMode = ShadowCastingMode.Off,
                    lightProbeUsage = LightProbeUsage.Off
                };
                if (SystemInfo.supportsInstancing && stroke.material.enableInstancing)
                    Graphics.RenderMeshInstanced(render, stroke.mesh, 0, instances, count);
                else
                    for (int i = 0; i < count; i++)
                        Graphics.RenderMesh(render, stroke.mesh, 0, instances[i]);
            }
        }
    }
}
