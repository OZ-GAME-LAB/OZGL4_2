using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

namespace GameLab.UI
{
    // 전투 중인 루시아의 이펙트 인스턴스에만 적용한다. 검, 활, 구슬은 각각 다른 슬롯을 쓴다.
    internal sealed class LuciaContact
    {
        const float OrbSize = .44f;
        // 명중 순간의 섬광, 불티, 장미에만 적용한다. 날아가는 구슬과 화살은 제외한다.
        internal const float ImpactScale = .75f;
        const float FlashSize = .23f * ImpactScale;
        internal const float Spread = .86f;

        readonly List<(Transform child, Vector3 scale, Vector3 offset)> flecks = new(5);
        readonly List<ParticleSystem> hidden = new(12);
        readonly List<(Transform child, Vector3 scale)> flight = new(6);
        readonly List<(ParticleSystem layer, Vector3 scale, Vector3 offset, ParticleSystem.MinMaxCurve lifetime,
            ParticleSystem.MinMaxGradient color)> flash = new(7);
        readonly ParticleSystem orb;
        ParticleSystem motes, sparks;
        float moteWidth, sparkSpeed;
        TrailRenderer wake;

        public LuciaContact(LuciaMagic magic, CombatBurst[] pool)
        {
            var silk = Resources.Load<Material>("LuciaRoseSilk");
            if (silk)
                foreach (var burst in pool)
                    if (burst) burst.PreparePetals(silk);

            if (magic.hits != null)
            {
                for (int slot = 0; slot < Mathf.Min(3, magic.hits.Length); slot++)
                {
                    if (!magic.hits[slot]) continue;
                    foreach (var part in magic.hits[slot].GetComponentsInChildren<ParticleSystem>(true))
                    {
                        if (slot == 2) TuneFlash(part);
                        else if (part.name is "Flecks_Clipped_Alpha 1" or "Flecks_Shiny_Additive")
                            ScaleFlecks(part);
                        else if (part.name is "Flare" or "Flare_AnamorphicWide_Alpha" or "ImpactFlare_alpha_soft" or
                            "Circle_Add_Flowy_Soft" or "Smoke_Twirly_Alpha_soft" or "Fire_Flames_v2_add_soft")
                            Hide(part);
                    }
                }
            }

            if (magic.missiles == null || magic.missiles.Length < 2 || !magic.missiles[1]) return;
            orb = magic.missiles[1];
            foreach (var part in orb.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (part == orb) continue;
                if (part.name == "ParticlesAB")
                {
                    motes = part;
                    var main = part.main;
                    moteWidth = main.startSizeMultiplier;
                    main.startSizeMultiplier = moteWidth * .36f;
                    continue;
                }
                if (part.name is not ("BeamAB" or "CircleGlow" or "RingsAB" or "Glowing" or "Electricity" or "Swirl")) continue;
                // LuciaMagic은 매 프레임 투사체 루트에 원래 크기를 다시 지정한다.
                var child = part.transform;
                flight.Add((child, child.localScale));
                child.localScale *= OrbSize * (part.name == "BeamAB" ? .83f : part.name == "Electricity" ? .86f : 1);
            }
        }

        void ScaleFlecks(ParticleSystem part)
        {
            var child = part.transform;
            flecks.Add((child, child.localScale, child.localPosition));
            child.localScale *= ImpactScale;
            child.localPosition *= ImpactScale;
        }

        void Hide(ParticleSystem layer)
        {
            var emission = layer.emission;
            if (!emission.enabled) return;
            hidden.Add(layer);
            emission.enabled = false;
        }

        void TuneFlash(ParticleSystem layer)
        {
            var main = layer.main;
            if (layer.name is "DarkBeam" or "ParticlesAB")
            {
                Hide(layer);
                return;
            }
            if (layer.name == "Particles")
            {
                ScaleFlecks(layer);
                sparks = layer;
                sparkSpeed = main.startSpeedMultiplier;
                main.startSpeedMultiplier = sparkSpeed * Spread;
                return;
            }

            // 첫 섬광을 짧게 모으고 꽃잎이 펴지는 동안 소용돌이와 전기만 희미하게 남긴다.
            var (size, life, opacity) = layer.name switch
            {
                "Beam"        => (1f, .48f, .96f),
                "CircleGlow"  => (1.13f, .108f, .71f),
                "Glowing"     => (.77f, .144f, .69f),
                "Swirl"       => (1.02f, .265f, .80f),
                "Electricity" => (1.28f, .32f, .84f),
                "Shockwave"   => (1.30f, .44f, .66f),
                "Ring"        => (1.20f, .31f, .60f),
                _             => (0f, 0f, 0f)
            };
            if (size == 0 || !layer.emission.enabled) return;
            var child = layer.transform;
            var color = main.startColor;
            flash.Add((layer, child.localScale, child.localPosition, main.startLifetime, color));
            child.localScale *= FlashSize * size;
            child.localPosition *= .32f * ImpactScale;
            main.startLifetimeMultiplier *= life;
            var fade = new Color(1, 1, 1, opacity * .9f);
            if (color.mode == ParticleSystemGradientMode.Color) main.startColor = color.color * fade;
            else if (color.mode == ParticleSystemGradientMode.TwoColors)
                main.startColor = new ParticleSystem.MinMaxGradient(color.colorMin * fade, color.colorMax * fade);
        }

        public void PrepareOrb(bool reduceMotion)
        {
            foreach (var part in flash)
            {
                if (!part.layer) continue;
                var emission = part.layer.emission;
                emission.enabled = !reduceMotion;
            }
            if (!orb) return;
            if (!wake && !reduceMotion)
            {
                var material = Resources.Load<Material>("ShadowWake");
                if (!material) return;
                var node = new GameObject("Lucia wake") { layer = orb.gameObject.layer };
                node.transform.SetParent(orb.transform, false);
                wake = node.AddComponent<TrailRenderer>();
                wake.sharedMaterial = material;
                wake.shadowCastingMode = ShadowCastingMode.Off;
                wake.receiveShadows = false;
                wake.alignment = LineAlignment.View;
                wake.textureMode = LineTextureMode.Stretch;
                wake.time = .149f;
                wake.minVertexDistance = .038f;
                wake.widthCurve = AnimationCurve.EaseInOut(0, .67f, 1, .105f);
                wake.widthMultiplier = OrbSize * 1.06f;
                wake.startColor = Color.white;
                wake.endColor = Color.clear;
            }
            if (!wake) return;
            wake.Clear();
            wake.enabled = !reduceMotion;
        }

        public void Restore()
        {
            foreach (var layer in hidden)
            {
                if (!layer) continue;
                var emission = layer.emission;
                emission.enabled = true;
            }
            foreach (var entry in flecks)
            {
                if (!entry.child) continue;
                entry.child.localScale = entry.scale;
                entry.child.localPosition = entry.offset;
            }
            foreach (var entry in flight)
                if (entry.child) entry.child.localScale = entry.scale;
            foreach (var entry in flash)
            {
                if (!entry.layer) continue;
                var child = entry.layer.transform;
                child.localScale = entry.scale;
                child.localPosition = entry.offset;
                var main = entry.layer.main;
                main.startLifetime = entry.lifetime;
                main.startColor = entry.color;
                var emission = entry.layer.emission;
                emission.enabled = true;
            }
            if (sparks)
            {
                var main = sparks.main;
                main.startSpeedMultiplier = sparkSpeed;
            }
            if (motes)
            {
                var main = motes.main;
                main.startSizeMultiplier = moteWidth;
            }
            if (wake) Object.Destroy(wake.gameObject);
        }
    }
}
