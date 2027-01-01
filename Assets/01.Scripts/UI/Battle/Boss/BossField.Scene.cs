using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static UnityEngine.Mathf;
using static UnityEngine.Object;

namespace GameLab.UI
{
    internal sealed partial class BossField
    {
        GameObject stage;
        BossMatter matter;
        Vector3 stageRight, stageEye;
        Volume volume;
        VolumeProfile grade;
        Light rim, glow, hearth, ruin, fill;
        AudioSource sound, air;
        AudioClip arrival, strike, heavy, guard, power, reflect, veil, tick, chain;
        float clock;
        bool Silent=>!sound || (sound.volume==0 && air.volume==0);
        void SetupScene()
        {
            stage=new GameObject("Boss field");
            stage.transform.SetParent(run.transform,false);
            var surface=Resources.Load<Shader>("GameLab/Boss/Crucible");
            if (floor && surface && surface.isSupported)
            {
                particles=new BossParticles(lens,floor,surface);
                particles.Survey(origin,facing);
                if (dragon) particles.BindBurn(
                    Resources.Load<Texture2D>("GameLab/Boss/BedFire"),
                    Resources.Load<Texture2D>("GameLab/Boss/CrownFire"));
            }
            volume=stage.AddComponent<Volume>();
            volume.isGlobal=true;
            volume.weight=0;
            volume.priority=68;
            grade=ScriptableObject.CreateInstance<VolumeProfile>();
            volume.sharedProfile=grade;
            var tint=grade.Add<ColorAdjustments>();
            tint.postExposure.Override(dragon?-.303f:-.35f);
            tint.contrast.Override(dragon?13:8);
            tint.saturation.Override(dragon?3:12);
            tint.colorFilter.Override(dragon?new Color(1,.905f,.85f):new Color(.71f,.94f,1));
            var tones=grade.Add<SplitToning>();
            tones.shadows.Override(dragon?new Color(.445f,.462f,.513f):new Color(.408f,.506f,.554f));
            tones.highlights.Override(dragon?new Color(.653f,.471f,.357f):new Color(.484f,.569f,.489f));
            // 어두운 숲은 그대로 두고 밝은 쪽에서 눌린 붉은빛을 복원한다.
            if(!dragon)
            {
                var bright=grade.Add<ShadowsMidtonesHighlights>();
                bright.shadowsEnd.Override(.151f);
                bright.highlightsStart.Override(.174f);
                bright.highlightsEnd.Override(.49f);
                bright.highlights.Override(new Vector4(1.424f,.946f,.988f,0));
            }
            var dusk=grade.Add<Vignette>();
            dusk.color.Override(dragon?new Color(.088f,.009f,.025f):new Color(.007f,.063f,.052f));
            dusk.intensity.Override(.41f);
            dusk.smoothness.Override(.62f);
            var bloom=grade.Add<Bloom>();
            bloom.threshold.Override(1.03f);
            bloom.intensity.Override(.28f);
            bloom.scatter.Override(.57f);
            Light Lamp(string title,float range)
            {
                var item=new GameObject(title).AddComponent<Light>();
                item.transform.SetParent(stage.transform,false);
                item.shadows=LightShadows.None;
                item.type=LightType.Point;
                item.range=range;
                item.intensity=0;
                return item;
            }
            rim=Lamp("Field rim",10.8f);
            glow=Lamp("Action light",5.8f);
            rim.color=dragon?new Color(1,.325f,.094f):new Color(.20f,1,.67f);
            rim.transform.position=origin+facing*new Vector3(-2,dragon?2.17f:3.18f,-2.84f);
            if (!dragon)
            {
                fill=Lamp("Light through the canopy",6.8f);
                fill.color=new Color(1,.854f,.51f);
                var toViewer=Vector3.ProjectOnPlane(lens.transform.position-origin,Vector3.up).normalized;
                fill.transform.position=origin+toViewer*2.63f+Vector3.up*3.02f-lens.transform.right*.63f;
            }
            if (dragon && particles!=null)
            {
                hearth=Lamp("Embers by the altar",7.73f);
                ruin=Lamp("Fallen battlement",7.61f);
                hearth.color=new Color(1,.327f,.056f);
                ruin.color=new Color(1,.287f,.059f);
                hearth.transform.position=particles.Altar(-1.59f,5.79f)+Vector3.up*1.04f;
                ruin.transform.position=particles.Altar(8.83f,2.63f)+Vector3.up*1.26f;
            }
            AudioSource Source()
            {
                var s=stage.AddComponent<AudioSource>();
                s.playOnAwake=false;
                s.outputAudioMixerGroup=root.voice ? root.voice.outputAudioMixerGroup:null;
                s.volume=0;
                return s;
            }
            sound=Source();foley=Source();air=Source();air.loop=true;
            AudioClip Sfx(string name)=>Resources.Load<AudioClip>("GameLab/Boss/"+name);
            arrival=Sfx(dragon?"Cinders":"Understory");
            strike=Sfx(dragon?"Hiss":"Knurl");
            heavy=Sfx(dragon?"Bellows":"Bedrock");
            power=Sfx(dragon?"Brand":"Sap");
            guard=Sfx(dragon?"Mail":"Heartwood");
            if (dragon)
            {
                eclipseVoice = Source();
                eclipseStorm = Sfx("Resonance/EclipseStorm");
                eclipseRay = Sfx("Resonance/EclipseRay");
                eclipseFinish = Sfx("Resonance/EclipseFinish");
                reflect=Sfx("Prism");
                tick=Sfx("Tooth");
                chain=Sfx("Clasp");
            }
            else veil=Sfx("Thicket");
            air.clip=Sfx(dragon?"Kiln":"Glen");
        }

        void Sound(AudioClip clip,float gain)
        {
            if (clip && sound && !root.muted) sound.PlayOneShot(clip,gain);
        }
        void Mix(float gain)
        {
            float master=root.muted || !root.style || !root.style.sounds?0:
                Clamp01(root.volume)*root.style.sounds.volume*gain;
            sound.pitch=Clamp(Time.timeScale,.01f,3);
            foley.pitch=sound.pitch;
            foley.volume=master;
            if (eclipseVoice) MixEclipse(master);
            sound.volume=master*OriginalGain();
            air.pitch=Clamp(Time.timeScale,.54f,1.25f);
            float dip=showing?SmoothStep(0,1,InverseLerp(0,.16f,notice))*(1-SmoothStep(0,1,InverseLerp(.55f,1.39f,notice))):0;
            air.volume=master*weather*(dragon?.35f:.31f)*(1-.31f*dip);
            if (weather>0 && air.clip && !air.isPlaying && gain>0) air.Play();
        }

        void Paint(float dt)
        {
            clock+=dt;
            igniteTime+=dt;
            contactTime+=dt;
            float t=still?0:clock;
            volume.weight=weather;
            if(hearth && ruin)
            {
                float wave=still?0:SmoothStep(0,1,InverseLerp(0,.16f,contactTime))*(1-SmoothStep(0,1,InverseLerp(.21f,1.27f,contactTime)));
                hearth.intensity=weather*(34+6*Sin(3.38f*t)+4*Sin(8.89f*t)+12*wave);
                ruin.intensity=weather*(26+3*Sin(6.17f*t)+5*Sin(2.74f*t)+9*wave);
            }
            if(fill) fill.intensity=weather*12.2f;
            if (eclipseSky != null)
            {
                rim.color = new Color(1,.325f,.094f);
                rim.transform.position = origin + facing * new Vector3(-2, 2.17f, -2.84f);
            }
            rim.intensity=weather*(dragon?39:75)*(.95f+.05f*Sin(t*3.4f)+.05f*Sin(t*5.14f));
            glow.intensity=0;
            if (particles==null) return;
            if(second)
            {
                if(dragon)particles.Kiln(still?12:age,weather,still,contactTime);
                else particles.Glen(still?12:age,weather,still);
                if (!still && age>=-.56f && age<1.97f) particles.Wake(origin,facing,dragon,age);
            }
            if (second && shift < 0 && !closing && (!still || encounter.Boss?.Move == OZGL4.Monsters.BossMove.Rain) && matter == null)
            {
                stageRight = Vector3.ProjectOnPlane(lens.transform.right, Vector3.up).normalized;
                stageEye = (lens.transform.position - origin - Vector3.up * 2).normalized;
                matter = new BossMatter(lens, floor, boss, dragon);
            }
            FadeResidue(still || closing || root.HasModal);
            matter?.Begin(t, still || closing || root.HasModal);
            if (matter != null && second && !closing && !still && shift < 0) PrepareCasting(dt);
            bool custom = PaintPattern(t, dt);
            PaintEmbers();
            if (showing && !still && !custom)
            {
                float lit=SmoothStep(0,1,InverseLerp(0,.27f,notice))*(1-SmoothStep(0,1,InverseLerp(.58f,1.53f,notice)));
                bool attack=action is "강공격" or "공격";
                if (action!="행동 미공개")
                {
                    Vector3 at=attack && dragon && head ? BossParticles.Muzzle(head,jaw) :
                        attack && leftHand?leftHand.position:origin+Vector3.up*1.97f;
                    glow.transform.position=at+facing*new Vector3(0,.3f,attack?.48f:1.68f);
                    glow.color=action switch {
                        "방어"=>new Color(.19f,.66f,1),
                        "반사"=>new Color(.68f,.22f,1),
                        "공격 강화"=>new Color(1,.57f,.081f),
                        _=>new Color(1,.26f,.045f)
                    };
                    glow.intensity=lit*(second?12.13f:8.23f)*(action=="강공격"?1.26f:1);
                }
                particles.Sign(origin,facing,dragon,head,jaw,heart,leftHand,rightHand,action,notice,second);
            }
            if(!still && dragon && (pressed || (left>0&&left<=3&&debtAge<.65f)))
                particles.Lock(origin,facing,pressed,pressed?snapAge:debtAge,left,second);
            if (!still && shift<0)
            {
                if (dragon && head && igniteTime<.73f && !showing)
                    particles.FlashBreath(head,jaw,igniteTime,second);
                if (!specialContact && contactTime<1.29f)
                    particles.ContactDust(impactAt,facing,dragon,contactTime,second);
            }
            if (matter != null && !still && !closing && !specialContact && contactTime < .84f && !root.HasModal)
                matter.Spall(impactAt, contactTime, dragon, dragon ? .79f : 1.09f);
            // Follow the whole flight in either phase, including the first breath.
            bool active = !still && !closing && shift < 0 && !root.HasModal;
            var step = actors.PatternBeat;
            if (active && dragon && step == null) Fly(actors.Airborne);
            if (matter != null && second && active)
            {
                ScorePerformance();
                if (dragon)
                {
                    if (step != null) Plunge();
                    DrawMirror(encounter.Boss, step);
                }
                else SlamArc();
                if (dragon) BlastChain();
                Landmarks(step);
            }
            if (!dragon && second) GrowTree(active, dt);
            if (active)
            {
                if (dragon) FlightLanding(actors.Airborne);
                DrawShockwave(dt);
                FlushStreaks();
            }
            else
            {
                shockTime = 10;
                landingStage = 0;
            }
            matter?.Draw();
            particles.Draw(t);
        }

        // Only these leaf emitters are used. Keep the parent flashes, magic circles
        // and camera effects out of the battle. Imported prefabs are never edited.
        readonly System.Collections.Generic.List<ParticleSystem> residue = new();
        void Puff(ParticleSystem source, Vector3 at, Vector3 normal, float scale, Color tint, int count)
        {
            if (!source || !stage || still || closing || root.HasModal || scale <= .01f) return;
            ParticleSystem system = Instantiate(source, stage.transform);
            system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            system.transform.SetPositionAndRotation(at, Quaternion.FromToRotation(Vector3.forward, normal));
            system.transform.localScale = Vector3.one * scale;
            system.gameObject.layer = stage.layer;
            system.useAutoRandomSeed = false;
            system.randomSeed = (uint)(103 + 41 * count + (int)(clock * 31));
            var main = system.main;
            main.loop = main.playOnAwake = false;
            main.startDelay = 0;
            main.startColor = tint;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.stopAction = ParticleSystemStopAction.None;
            var emission = system.emission;
            emission.enabled = false;
            system.gameObject.SetActive(true);
            system.Play(false);
            system.Emit(count);
            residue.Add(system);
        }

        void FadeResidue(bool hide)
        {
            for (int i = residue.Count - 1; i >= 0; i--)
            {
                var ps = residue[i];
                if (!ps) { residue.RemoveAt(i); continue; }
                if (!hide && ps.particleCount > 0) continue;
                ps.gameObject.SetActive(false);
                Destroy(ps.gameObject);
                residue.RemoveAt(i);
            }
        }

        void LoosenEarth(Vector3 at, float strength)
        {
            if (!art) art = OZGL4.Monsters.BossMoveArt.Load();
            if (!art) return;
            at.y = actors.GroundAt(at) + .066f;
            var tint = dragon ? new Color(.87f,.59f,.45f,.51f) : new Color(.67f,.68f,.5f,.44f);
            Puff(art.grit, at, Vector3.up, strength, tint, 11);
            Puff(art.pebbles, at, Vector3.up, strength * .89f, new Color(.77f,.71f,.64f,.87f), 9);
        }

        void HeatBurst(Vector3 at, Vector3 axis, float strength)
        {
            if (!art) art = OZGL4.Monsters.BossMoveArt.Load();
            if (!art) return;
            Puff(art.smoke, at, Vector3.up, strength * .54f, new Color(.64f,.41f,.31f,.29f), 4);
            Puff(art.sparks, at, axis, strength * .62f, new Color(1,.55f,.123f,.76f), 8);
        }

        void SnapResin(Vector3 at, float strength)
        {
            if (!art) art = OZGL4.Monsters.BossMoveArt.Load();
            if (!art) return;
            Puff(art.crack, at, Vector3.up, strength * .47f, new Color(1,.61f,.21f,.85f), 11);
            Puff(art.chips, at, Vector3.up, strength * .34f, new Color(.73f,.33f,.081f,.87f), 6);
        }

        void FreeScene()
        {
            if (stage)
            {
                stage.SetActive(false);
                Destroy(stage);
            }
            if (grade)
            {
                foreach(var part in grade.components) Destroy(part);
                Destroy(grade);
            }
            residue.Clear();
            eclipseSky?.Dispose();
            eclipseSky = null;
            matter?.Dispose();
            matter=null;
            particles?.Dispose();
            particles=null;
        }
    }
}
