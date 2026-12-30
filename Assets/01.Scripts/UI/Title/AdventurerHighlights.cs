using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 12/31 전찬우. 선택 장비와 재봉실에 한 번만 비추는 37~39번 승인 연출.
    public sealed class AdventurerHighlights : MonoBehaviour
    {
        [SerializeField] Shader reflection;
        [SerializeField] RawImage first, second;
        [SerializeField] CanvasGroup thread;
        [SerializeField] RectTransform spark;
        [SerializeField] RawImage[] dust;

        static readonly int Phase = Shader.PropertyToID("_Phase");
        Material left, right;
        float axis, lightAge, lastGear = -1;
        bool paying;

        internal void ShowGear(Image blade, Image guard)
        {
            if (!reflection || !reflection.isSupported) return;
            Bind(blade, first, ref left);
            Bind(guard, second, ref right);
            lastGear = -1;
        }

        void Bind(Image icon, RawImage face, ref Material material)
        {
            if (!material)
            {
                material = new Material(reflection) { hideFlags = HideFlags.HideAndDontSave };
                material.SetColor("_Gold", new Color(1, 221/255f, 160/255f, .76f));
                face.material = material;
            }
            var uv = UnityEngine.Sprites.DataUtility.GetOuterUV(icon.sprite);
            var extent = icon.rectTransform.rect.size;
            material.SetVector("_Box", new Vector4(uv.x, uv.y, uv.z - uv.x, uv.w - uv.y));
            material.SetVector("_Extent", new Vector4(extent.x, extent.y, 16, 19));
            material.SetFloat(Phase, 0);
            face.texture = icon.sprite.texture;
            face.enabled = true;
            icon.enabled = false;
        }

        internal void ShowPrice(float center, bool missing, bool confirming)
        {
            axis = center;
            paying = confirming;
            lightAge = missing || confirming ? 0 : 1;
            thread.alpha = 0;
        }

        internal void Tick(float dt, float elapsed, float focusTime, bool still)
        {
            if (left && right && !paying)
            {
                float time = Mathf.Min(focusTime, Mathf.Max(0, elapsed - .40f));
                float phase = still ? 1 : Mathf.Clamp01(time / .53f);
                if (phase != lastGear)
                {
                    lastGear = phase;
                    left.SetFloat(Phase, Mathf.InverseLerp(.06f, .65f, phase));
                    right.SetFloat(Phase, Mathf.InverseLerp(.33f, .92f, phase));
                }
            }
            if (lightAge >= 1) return;
            lightAge = still ? 1 : Mathf.Clamp01(lightAge + dt / .39f);
            float strength = lightAge >= 1 ? 0 : Mathf.Sin(Mathf.PI * lightAge);
            thread.alpha = strength;
            if (strength <= 0) return;
            float x = Mathf.SmoothStep(paying ? -27 : 8, paying ? 147 : 137, lightAge);
            ((RectTransform)thread.transform).anchoredPosition =
                new Vector2(axis + x, (paying ? -727 : -843) + strength * 8);
            spark.localScale = Vector3.one * ((7 + strength * 4) / 11);
            for (int i = 0; i < dust.Length; i++)
            {
                float p = Mathf.Repeat(lightAge + i * .6172f, 1);
                var mote = dust[i];
                mote.rectTransform.anchoredPosition = new Vector2(70 + Mathf.Sin(19.34f*i)*19,
                    -31 - 7*Mathf.Cos(3.61f*i) + 20*p);
                mote.color = new Color(1,1,1,.74f*Mathf.Sin(Mathf.PI*p));
            }
        }

        void OnDestroy()
        {
            if (left) Destroy(left);
            if (right) Destroy(right);
        }
    }
}