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
        Volume volume;
        VolumeProfile grade;
        Light rim, glow, hearth, ruin;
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
            sound=Source();air=Source();air.loop=true;
            AudioClip Sfx(string name)=>Resources.Load<AudioClip>("GameLab/Boss/"+name);
            arrival=Sfx(dragon?"Cinders":"Understory");
            strike=Sfx(dragon?"Hiss":"Knurl");
            heavy=Sfx(dragon?"Bellows":"Bedrock");
            power=Sfx(dragon?"Brand":"Sap");
            guard=Sfx(dragon?"Mail":"Heartwood");
            if (dragon)
            {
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
            sound.volume=master;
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
            rim.intensity=weather*(dragon?39:75)*(.95f+.05f*Sin(t*3.4f)+.05f*Sin(t*5.14f));
            glow.intensity=0;
            if (particles==null) return;
            if(second)
            {
                if(dragon)particles.Kiln(still?12:age,weather,still,contactTime);
                else particles.Glen(still?12:age,weather,still);
                if (!still && age>=-.56f && age<1.97f) particles.Wake(origin,facing,dragon,age);
            }
            if (showing && !still)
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
                if (contactTime<1.29f)
                    particles.ContactDust(impactAt,facing,dragon,contactTime,second);
            }
            particles.Draw(t);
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
            particles?.Dispose();
            particles=null;
        }
    }
}
