using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace OZGL4.Monsters
{
    internal sealed partial class BernOath
    {
        // A second skeleton shares the actual armour and animation clips. Its
        // driving pose is captured before Bern's own guard is evaluated. No
        // Animator, additional action resolver or targetable unit is created.
        readonly List<(Transform source,Transform actor)> joints = new();
        readonly List<SkinnedMeshRenderer> escorts = new();
        static readonly int Warden = Shader.PropertyToID("_Warden");
        static readonly int Radiance = Shader.PropertyToID("_Radiance");
        int sampled = -1;
        Vector3 wisp, gauntlet;
        Renderer pilot;
        float presence;
        bool pikeman;

        void CallGuards()
        {
            var index=new Dictionary<Transform,Transform>();
            pilot=Model("The watch fire",knight.heart.GetComponent<MeshFilter>().sharedMesh,knight.heart.sharedMaterial);
            var shade=Dye(field.sharedMaterial.shader,"Oath • watchmen");
            shade.SetInt("_Depth",1);
            shade.SetFloat("_Flat",3);
            shade.renderQueue=2496;
            foreach(SkinnedMeshRenderer plate in plates)
            {
                var bones=plate.bones;
                for(int j=0;j<bones.Length;j++)
                {
                    var p=bones[j];
                    if(!p) continue;
                    if(!index.TryGetValue(p,out var copy))
                    {
                        copy=Part(p.name+" • echo").transform;
                        index.Add(p,copy);
                        joints.Add((p,copy));
                    }
                    bones[j]=copy;
                }
                var shape=Part("Watch • "+plate.sharedMesh.name).AddComponent<SkinnedMeshRenderer>();
                shape.sharedMesh=plate.sharedMesh;
                shape.bones=bones;
                shape.rootBone=root;
                shape.localBounds=new Bounds(Vector3.zero,Vector3.one*32);
                Configure(shape,shade);
                if(plate.sharedMesh.subMeshCount>1)
                {
                    var slots=new Material[plate.sharedMesh.subMeshCount];
                    for (int k=0;k<slots.Length;k++) slots[k]=shade;
                    shape.sharedMaterials=slots;
                }
                escorts.Add(shape);
            }
        }

        internal void Remember(BossCompanion arm, BernBlow blow, float t, Vector3 hero)
        {
            if(!arm.TryGetComponent<BernRelic>(out var relic) || !relic.steel) return;
            pikeman=blow==BernBlow.Thrust;
            presence=pikeman ? Gate(-.447f,-.18f,.04f,.338f,t) :
                blow==BernBlow.Cut ? Rise(-.369f,-.139f,t)*(1-.241f*Rise(.047f,.193f,t)) :
                (.759f+.241f*Rise(-.264f,-.073f,t))*(1-Rise(.074f,.346f,t));
            if(presence<.01f) return;
            if(escorts.Count==0) CallGuards();
            sampled=Time.frameCount;
            var heading=Vector3.ProjectOnPlane(hero-arm.Rest,Vector3.up).normalized;
            var face=Quaternion.FromToRotation(axis,heading);
            float scale=pikeman ? .867f : .784f;
            var source=knight.weapons[pikeman?1:0].transform.position;
            var hand=relic.steel.transform.position;
            var off=hand-face*(source-foot)*scale;
            float wanted=hero.y+.119f*Sin(PI*presence);
            off.y=Lerp(off.y,wanted,.62f);
            var delta=hand-(off+face*(source-foot)*scale);
            gauntlet=hand;
            wisp=off+face*(knight.throat.position-foot)*scale+Vector3.up*.178f;
            foreach(var (p,copy) in joints)
            {
                var q=off+face*(p.position-foot)*scale;
                float follow=1-Rise(.15f,1.16f,Vector3.Distance(source,p.position));
                copy.SetPositionAndRotation(q+delta*follow,face*p.rotation);
                copy.localScale=p.lossyScale*scale;
            }
            ink.Clear();
            ink.SetVector(Warden,new Vector4(off.x,off.y,off.z,scale));
            ink.SetVector(Radiance,new Vector4(time,presence,pikeman?1:0,t));
            foreach(var target in escorts) target.SetPropertyBlock(ink);
        }

        void Escort(bool blocked)
        {
            bool show=sampled==Time.frameCount;
            foreach(var target in escorts) if(target.enabled!=show) target.enabled=show;
            if(pilot) pilot.enabled=show;
            if(!show) return;
            var fire=knight.fire;
            pilot.transform.SetPositionAndRotation(wisp+Vector3.up*.346f,fire.rotation);
            pilot.transform.localScale=fire.lossyScale*(pikeman?.648f:.62f);
            ink.Clear();
            knight.heart.GetPropertyBlock(ink);
            ink.SetFloat(Flame,presence*.901f);
            ink.SetFloat(Blaze,.81f);
            ink.SetFloat(Sample,time);
            ink.SetFloat("_Veil",pikeman?.08f:1);
            ink.SetVector("_Lift",new Vector4(.041f,-.028f,-.26f,.014f));
            pilot.SetPropertyBlock(ink);
            var c=pikeman ? Gold : Soul;
            float p=presence*(blocked?.48f:1);
            Flare(wisp,.884f,.86f,c,.544f*p);
            Flare(gauntlet,.842f,.73f,c,.657f*p);
            for(int j=0;j<13;j++)
            {
                float phase=Repeat(time*(1.664f+Seed(j+241))+Seed(j),1);
                float angle=j*2.39996f+phase*2.417f;
                var d=(side*Cos(angle)+axis*Sin(angle))*(.174f+.146f*phase);
                var q=wisp+d+Vector3.up*(.89f*phase-.132f);
                c.a=p*(1-phase)*.579f;
                Flare(q,.064f+.071f*Seed(j+521),1.58f,c,.69f*c.a);
            }
        }
    }
}
