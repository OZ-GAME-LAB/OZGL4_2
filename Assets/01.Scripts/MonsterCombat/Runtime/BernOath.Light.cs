using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static UnityEngine.Mathf;
using static UnityEngine.Object;

namespace OZGL4.Monsters
{
    internal sealed partial class BernOath
    {
        Volume volume;
        VolumeProfile profile;
        ColorAdjustments grade;
        Vignette shade;
        Bloom bloom;
        DepthOfField focus;
        ChromaticAberration splitLight;
        Light rim, pool;

        void LightChapel()
        {
            volume = root.gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 96;
            volume.weight = 0;
            volume.sharedProfile = profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "Bern • Last oath";
            shade = profile.Add<Vignette>();
            shade.smoothness.Override(.573f);
            grade = profile.Add<ColorAdjustments>();
            grade.contrast.Override(13);
            grade.saturation.Override(-4);
            bloom = profile.Add<Bloom>();
            bloom.highQualityFiltering.Override(true);
            bloom.scatter.Override(.681f);
            bloom.threshold.Override(.945f);
            focus = profile.Add<DepthOfField>();
            focus.mode.Override(DepthOfFieldMode.Gaussian);
            focus.highQualitySampling.Override(true);
            var tones = profile.Add<SplitToning>();
            tones.shadows.Override(new Color(.45f,.477f,.557f));
            tones.highlights.Override(new Color(.477f,.494f,.55f));
            splitLight = profile.Add<ChromaticAberration>();
            rim = Lamp("Rim behind the knight",new Color(.539f,.147f,1),9.11f);
            pool = Lamp("Paving",new Color(.297f,.603f,1),15.7f);
            pool.type = LightType.Spot;
            pool.spotAngle = 116;
            pool.innerSpotAngle = 85;
        }

        void ReleaseChapel()
        {
            if (!profile) return;
            foreach (var c in profile.components) Destroy(c);
            Destroy(profile);
        }

        void Expose(float call, bool final, float t, float flashStrength, float breakLight)
        {
            var entry = final ? Gate(-3.027f,-2.613f,1.079f,1.818f,t) : 0;
            var light = final ? Gate(-2.25f,-1.045f,-.23f,.43f,t) : 0;
            var focusHand = final ? Gate(-2.781f,-2.547f,-2.204f,-1.655f,t) : 0;
            var impact = flashStrength + .226f*breakLight;
            float eclipse = final ? Gate(-.413f,-.084f,-.059f,0,t) : 0;
            var amount = Max(entry,Max(call,.725f*breakLight));
            volume.weight = amount;
            focus.active = focusHand>.015f;
            if (amount > 0)
            {
                grade.postExposure.Override(-.071f+.111f*focusHand-.269f*light-.641f*eclipse+.18f*impact);
                shade.intensity.Override(.313f+.066f*focusHand+.084f*eclipse-.21f*impact);
                bloom.intensity.Override(.316f+.089f*call+.102f*light+.137f*impact);
                splitLight.intensity.Override(.017f+.124f*impact+.032f*eclipse);
                focus.gaussianStart.Override(Lerp(33,6.497f,focusHand));
                focus.gaussianEnd.Override(Lerp(53,11.23f,focusHand));
                focus.gaussianMaxRadius.Override(Lerp(.624f,1.295f,focusHand));
            }
            var from = foot - axis*1.829f + Vector3.up*3.487f+side*.62f;
            LightAt(rim,from,10*call+17*entry+24*focusHand);
            var floor = foot+axis*.414f+Vector3.up*6.647f;
            LightAt(pool,floor,178*call+21*entry);
            pool.transform.rotation = Quaternion.LookRotation(Vector3.down+.339f*axis);
        }
    }
}
