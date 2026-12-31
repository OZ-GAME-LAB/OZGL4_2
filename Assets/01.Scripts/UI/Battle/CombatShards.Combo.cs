using System.Collections.Generic;
using UnityEngine;

namespace GameLab.UI
{
    internal sealed partial class CombatShards
    {
        // 몸과 검의 회전은 원래 모션에 맡긴다. 잔상만 이전 프레임의 손과 검 끝 사이를 잇는다.
        readonly List<Sample> wake = new(20);
        int strikeIndex;

        static float Glow(float a, float b, float x) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));

        void SwordLight(Matrix4x4 local, PlayerCombo combo)
        {
            if (!form || !form.enabled || strikeIndex != combo.Index) return;
            float offset = combo.SinceHit;
            bool thrust = strikeIndex % 3 == 2, rising = strikeIndex % 3 == 1;
            float enter = thrust ? -11 : rising ? -14 : -16;
            float fade = thrust ? 3 : rising ? 5 : 4;
            float end = thrust ? 10 : rising ? 12 : 11;
            if (offset < enter || offset >= end) return;
            var grip = hand.position;
            var tip = form.Tip;
            var edge = tip - grip;
            float length = edge.magnitude;
            if (length < .19f || length > 4) return;
            float unit = PixelAt(tip);
            if (unit <= 0) return;
            float finish = 1-Glow(fade,end,offset);
            float gain = Glow(enter, enter + (thrust ? 5.7f : 6.5f), offset) * finish;
            float stamp = Mathf.Min(offset,0) + Mathf.Max(0,offset-2);
            if ((wake.Count == 0 || wake[wake.Count-1].phase < stamp-.05f) && offset <= fade+1)
                wake.Add(new Sample { phase = stamp, grip = grip, edge = edge });
            float life = thrust ? 7.8f : rising ? 10.1f : 10.6f;
            while (wake.Count > 1 && wake[1].phase < stamp-life) wake.RemoveAt(0);

            var amber = new Color(1,.48f,.093f);
            if (thrust)
            {
                // 찌르기는 검이 그린 면적이 작아 칼날을 따라 끝으로 모이는 빛을 쓴다.
                float force = Glow(-7,-1,offset) * (1-Glow(2,8,offset));
                var forward = edge / length;
                var normal = Vector3.Cross(forward,eye).normalized;
                var point = tip + forward*(unit*1.1f);
                float light = gain * (.46f+.54f*force);
                Line(grip+edge*.13f,point,unit*7.5f,.45f*light,amber);
                Line(grip+edge*.47f,point,unit*2.95f,.58f*light,new Color(1,.73f,.32f));
                float width = Mathf.Min(length*.09f,unit*(3.8f+2.2f*force));
                Line(grip+edge*.19f-normal*width,tip-forward*unit,unit*2,.57f*light,amber);
                Line(grip+edge*.29f+normal*width,tip-forward*unit,unit*1.65f,.45f*light,amber);
                if (wake.Count > 1)
                {
                    var past = wake[0].grip + wake[0].edge;
                    if ((past-tip).sqrMagnitude > .004f)
                        Line(past-edge*.16f,tip,unit*4.5f,gain*.28f,new Color(.99f,.33f,.045f));
                }
                return;
            }

            float rest = .29f+.71f*(1-Glow(-8,-3,offset));
            Line(grip+edge*.09f,tip+edge*.012f,unit*4.5f,gain*(.16f+.18f*rest),amber);
            int first = points.Count;
            for (int i = 1; i < wake.Count; i++)
            {
                var a = wake[i-1];
                var b = wake[i];
                float angle = Vector3.Angle(a.edge,b.edge);
                if (angle > 78 || (b.grip-a.grip).sqrMagnitude > .46f)
                {
                    first = points.Count;
                    continue;
                }
                int count = Mathf.Clamp(Mathf.CeilToInt(angle/4),1,14);
                for (int j = first == points.Count ? 0 : 1; j <= count; j++)
                {
                    float t = j/(float)count;
                    float phase = Mathf.Lerp(a.phase,b.phase,t);
                    float age = Mathf.Clamp01(1-(stamp-phase)/life);
                    float weight = Glow(enter,enter+5.7f,phase)*(1-Glow(1,5.5f,phase));
                    float alpha = (.31f+.29f*(1-Glow(-9,-3,phase)))*finish*weight;
                    float width = (.25f+.75f*age)*(.30f+.32f*weight);
                    var hilt = Vector3.Lerp(a.grip,b.grip,t);
                    var ray = Vector3.Slerp(a.edge,b.edge,t);
                    int v = points.Count;
                    var tint = new Color(1,.405f,.062f,alpha);
                    Vertex(hilt+ray*(1.052f-width),new Vector4(age,0,3,phase*.012f),tint);
                    Vertex(hilt+ray*1.052f,new Vector4(age,1,3,phase*.012f),tint);
                    if (v > first) Join(v-2);
                }
            }

            void Vertex(Vector3 p, Vector4 tex, Color tint)
            {
                points.Add(local.MultiplyPoint3x4(p));
                uv.Add(tex);
                colors.Add(tint);
            }

            void Join(int v)
            {
                indices.Add(v); indices.Add(v+2); indices.Add(v+1);
                indices.Add(v+1); indices.Add(v+2); indices.Add(v+3);
            }

            void Line(Vector3 a, Vector3 b, float pad, float alpha, Color tint)
            {
                if (alpha < .003f) return;
                var cross = Vector3.Cross(b-a,eye);
                if (cross.sqrMagnitude < .00001f) return;
                var half = cross.normalized*pad;
                int v = points.Count;
                tint.a = Mathf.Clamp01(alpha);
                Vertex(a-half,new Vector4(0,-1,2,1),tint);
                Vertex(a+half,new Vector4(0,1,2,1),tint);
                Vertex(b-half,new Vector4(1,-1,2,1),tint);
                Vertex(b+half,new Vector4(1,1,2,1),tint);
                Join(v);
            }
        }
    }
}
