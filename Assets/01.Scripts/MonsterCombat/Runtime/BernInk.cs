using UnityEngine;

namespace OZGL4.Monsters
{
    internal static class BernInk
    {
        static readonly int Age = Shader.PropertyToID("_Age");
        static readonly int Power = Shader.PropertyToID("_Power");
        static readonly int Pulse = Shader.PropertyToID("_Pulse");
        static readonly int Ascend = Shader.PropertyToID("_Ascend");
        static readonly int Fire = Shader.PropertyToID("_Fire");
        static readonly int Arm = Shader.PropertyToID("_Arm");
        static readonly int Span = Shader.PropertyToID("_Span");
        static readonly int Scatter = Shader.PropertyToID("_Scatter");

        internal static void Write(Renderer part, MaterialPropertyBlock properties, float age, float power,
            float pulse = 0, int arm = 0, float span = 1, float phase = 0, float fire = 0, float scatter = 0)
        {
            bool visible = power > .002f;
            if (part.enabled != visible) part.enabled = visible;
            if (!visible) return;
            properties.Clear();
            properties.SetFloat(Age, age);
            properties.SetFloat(Power, power);
            properties.SetFloat(Pulse, pulse);
            properties.SetFloat(Arm, arm);
            properties.SetFloat(Span, span);
            properties.SetFloat(Ascend, phase);
            properties.SetFloat(Fire, fire);
            if (scatter > 0) properties.SetFloat(Scatter, scatter);
            part.SetPropertyBlock(properties);
        }

        internal static void Point(Renderer part, Vector3 at, float size)
        {
            var placement = part.transform;
            placement.position = at;
            placement.localScale = Vector3.one * (size / placement.parent.lossyScale.x);
        }

        // 칼날을 보는 방향으로만 번지는 빛과 축을 감아 도는 잔불은 같은 두 끝점을 쓴다.
        internal static float Axis(Renderer part, Vector3 hilt, Vector3 tip, float width)
        {
            var placement = part.transform;
            var vector = tip - hilt;
            if (vector.sqrMagnitude < .000001f) return .001f;
            placement.SetPositionAndRotation(hilt, Quaternion.FromToRotation(Vector3.up, vector.normalized));
            placement.localScale = Vector3.one * (width / placement.parent.lossyScale.x);
            return vector.magnitude / width;
        }
    }
}
