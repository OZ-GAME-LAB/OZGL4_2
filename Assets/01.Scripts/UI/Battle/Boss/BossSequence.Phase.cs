using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class BossSequence
    {
        // 골격 갱신 직후 목을 받친다. 전투로 돌아가기 전에 원래 변신 모션에 완전히 넘긴다.
        internal void BraceShift(float t)
        {
            if (!dragon || !shift) return;
            float brace=Ease(1.724f,1.83f,t)*(1-Ease(2.48f,2.73f,t));
            Brace(t-1.84f,brace,World(-.043f,4.246f,2.57f),36.5f,24.4f,.54f);
        }

        void TransformBoss(float t)
        {
            float fade = Ease(3.12f, 3.985f, t);
            if (t >= 3.47f && concealed.Count > 0) RevealGear();
            float strength = 1 - Ease(3.04f, 3.78f, t);
            float beat = dragon ? 1.55f : 2.2f;
            float pulse = Ease(beat-.08f, beat+.035f, t) * (1-Ease(beat+.035f, beat+.44f, t));
            float charge = Ease(beat-1.11f, beat, t);
            var skull = Local(head);
            if (dragon)
            {
                var mouth = Ember(Ease(1.59f,1.74f,t)*(1-Ease(2.48f,2.74f,t)));
                var point = Quaternion.Inverse(basis)*(mouth-origin);
                // 앞발에서 비늘을 따라 목까지 올라간다. 양 날개가 펴지면 솟구치는 불길까지 담는다.
                if (t < .91f)
                {
                    float arc = Ease(-.26f, 1.24f, t);
                    Frame(new Vector3(3.31f+.16f*arc,.38f+1.39f*arc,5.14f+.84f*arc),
                        new Vector3(.17f,1.18f+2.13f*arc,2.39f+.69f*arc),31+2*arc,4-5*arc);
                }
                else if (t < 1.71f)
                {
                    float track = Ease(.77f, 1.94f, t);
                    Frame(skull+new Vector3(3.71f-.93f*track,.88f-1.21f*track,1.01f+1.02f*track),
                        Vector3.Lerp(skull+new Vector3(0,.01f,.09f),point,.42f*track),
                        33-2*track,2.5f*track,Jolt(beat)*.44f);
                }
                else
                {
                    float burst = 1-Exp((1.71f-t)*4.6f);
                    float pan = Ease(1.64f,3.62f,t);
                    float settle = Ease(2.25f,2.94f,t);
                    Frame(new Vector3(2.69f-5.74f*pan,.56f+1.76f*pan,10.45f+3.95f*burst-1.16f*settle),
                        new Vector3(.19f-.34f*pan,3.32f+.39f*burst-.91f*settle,1.65f),49+3*burst-11*settle,
                        3.3f*(1-burst),Jolt(1.77f)*.66f+Jolt(2.72f)*.34f,fade);
                }
                var axis = Vector3.Slerp((head.forward-jaw.up).normalized,SprayDirection(65.5f),
                    Ease(1.71f,1.83f,t)*(1-Ease(2.48f,2.77f,t)));
                const float ignite = 1.84f;
                float flare=Ease(ignite,1.917f,t)*(1-Ease(2.18f,2.48f,t));
                float inferno = charge*(1-Ease(2.21f,3.32f,t));
                heat.transform.position = mouth + axis*.03f;
                heat.intensity = (.33f + 1.4f*inferno + 16*flare)*strength;
                bounce.transform.position = World(0,1.67f,1.51f);
                bounce.intensity = inferno*(31+46*pulse+24*flare);
                Gather(mouth,axis,t,1.19f,ignite,1);
                particles.Fire(mouth,axis,t,.38f*inferno,flare,4.42f*flare);
                particles.WingSparks(origin,basis,t-beat);
                particles.Air(t, World(0,0,2),(.35f+inferno)*strength,true);
                if (Crossed(1.78f)) particles.Impact(World(1.21f,0,1.32f),1.78f,.86f,true);
                if (Crossed(1.84f)) particles.Impact(World(-1.14f,0,1.59f),1.84f,.81f,true);
            }
            else
            {
                // 뿌리가 몰려드는 발밑에서 시작한다. 나무껍질이 벌어지는 순간 시점을 지면으로 내린다.
                if (t < .98f)
                {
                    float slide = Ease(-.38f,1.23f,t);
                    Frame(new Vector3(3.46f-1.31f*slide,.53f+.17f*slide,3.08f+.97f*slide),
                        new Vector3(.71f-.65f*slide,.31f+.61f*slide,.48f),29+5*slide,-3+2*slide,Jolt(.29f)*.23f);
                }
                else if (t < 2.17f)
                {
                    float raise = Ease(.81f,2.33f,t);
                    Frame(new Vector3(-3.37f+1.61f*raise,1.57f+.92f*raise,4.05f-.42f*raise),
                        Vector3.Lerp(new Vector3(-.27f,2.08f,.64f),skull+new Vector3(.04f,0,.24f),raise),
                        31-6*raise,2-4*raise,Jolt(1.21f)*.24f);
                }
                else
                {
                    float burst = 1-Exp((2.17f-t)*4.85f);
                    float rise = Ease(2.21f,3.61f,t);
                    Frame(new Vector3(-1.76f+3.33f*rise,.43f+1.32f*rise,6.04f+2.87f*burst),
                        new Vector3(-.06f,2.38f+.18f*burst,.39f),45+4*burst-6*rise,
                        -3.6f*(1-burst),Jolt(beat)*1.13f+Jolt(2.73f)*.26f,fade);
                }
                particles.Canopy(origin,basis,t,strength);
                particles.Roots(origin,basis,t);
                particles.Leaves(origin,basis,t,Ease(2.14f,2.77f,t),strength);
                particles.Air(t,World(0,0,.88f),strength*(.33f+.77f*charge),false);
                if (Crossed(.29f)) particles.Impact(World(.86f,0,.93f),.29f,.42f);
                if (Crossed(1.19f)) particles.Impact(World(-1.25f,0,.41f),1.19f,.64f);
                if (Crossed(2.26f)) particles.Impact(World(.29f,2.52f,1),2.26f,1.18f,false,true);
            }
            Footprint(footL);
            Footprint(footR);
            float release = charge*(1-fade);
            key.color = Color.Lerp(new Color(1,.72f,.45f),new Color(1,.41f,.16f),release);
            key.intensity *= (.72f + .75f*pulse - .33f*charge);
            edge.intensity *= 1+1.61f*pulse;
            edge.color = Color.Lerp(new Color(.18f,.69f,1),dragon ? new Color(1,.17f,.031f) :
                new Color(.19f,.92f,.71f),charge);
            grade.postExposure.Override(.16f - .55f*charge + .83f*pulse +
                (dragon ? -.5f*Ease(1.37f,1.64f,t)*(1-Ease(1.81f,1.90f,t))+.42f*Jolt(1.84f) : 0));
            particles.Glint(head,dragon,(.23f+.71f*charge)*strength);
            last = t;
        }
    }
}
