using UnityEngine;
using UnityEngine.Sprites;

namespace GameLab.UI
{
    // A response lives on the same material and UVs as the moving flap or charm.
    internal static class BagAura
    {
        static readonly int Stroke=Shader.PropertyToID("_Stroke");
        static readonly int Swing=Shader.PropertyToID("_Swing");
        static readonly int Rest=Shader.PropertyToID("_Rest");
        static readonly int Pendant=Shader.PropertyToID("_Pendant");
        // Weight depends on construction. A latch should not flash on the same
        // beat as a coal, a crystal or a strand of silk.
        internal struct Rhythm
        {
            float age,drive,cycle,span,lead,power;
            bool clock,sun,loom,coal;
            public Rhythm(string id)
            {
                age=drive=0;
                clock=id=="watch";loom=id=="loom";coal=id=="oven";
                sun=id=="eclipse";
                (cycle,span,lead,power)=id switch {
                    "wood"=>(6.7f,2.2f,2.1f,.67f),
                    "bin"=>(4.7f,1.32f,.78f,.49f),
                    "letter"=>(5.67f,1.73f,1.37f,.68f),
                    "void"=>(7.6f,2.28f,1.92f,.69f),
                    "moon"=>(9.25f,3.83f,1.14f,.86f),
                    "oven"=>(2.94f,2.91f,.21f,.66f),
                    "dragon"=>(5.6f,2.69f,.64f,.62f),
                    "shroom"=>(6.5f,4.5f,.77f,.62f),
                    "oak"=>(7.8f,3.78f,1.4f,.58f),
                    "sun"=>(7.2f,2.6f,2.65f,.54f),
                    "loom"=>(6.8f,2.37f,1.53f,.69f),
                    "bell"=>(5.7f,2.33f,.96f,.54f),
                    "left"=>(9.1f,2.53f,2f,.55f),
                    "stars"=>(6.32f,2.9f,1.22f,.76f),
                    "scale"=>(6.92f,3.38f,1.76f,.61f),
                    "eclipse"=>(10.3f,6.67f,1.24f,.56f),
                    _=>(8.12f,2.44f,1.64f,.59f)
                };
            }
            internal Vector4 Advance(float dt,float stroke,bool still)
            {
                if(still)return Vector4.zero;
                age=Mathf.Repeat(age+dt,cycle);
                float q=Mathf.Clamp01(Mathf.Repeat(age-lead,cycle)/span);
                float k=Mathf.SmoothStep(0,1,q*5.7f)*Mathf.SmoothStep(0,1,(1-q)*4);
                if(clock){
                    drive=Mathf.Repeat(drive+dt*(1.28f+stroke*3.98f),120);
                    return new Vector4(drive*.25f,.56f+.44f*stroke,0,1);
                }
                if(loom){
                    // The needle and the six spokes share the flywheel. Speed up
                    // on touch without letting the spokes run back to zero.
                    drive=Mathf.Repeat(drive+dt*(.074f+.238f*k+.91f*stroke),1);
                    return new Vector4(drive,.22f+.48f*k,0,1);
                }
                if(coal){
                    float light=.53f+.13f*Mathf.Sin(10*Mathf.PI*age/cycle)+.07f*Mathf.Sin(22*Mathf.PI*age/cycle);
                    return new Vector4(.5f-.36f*Mathf.Cos(age*(2*Mathf.PI/cycle)),light,0,1);
                }
                float sway=Mathf.Sin(6.2831853f*age/cycle);
                return new Vector4(q,k*power,sway,sun?.5f-.5f*Mathf.Cos(6.2831853f*age/cycle):1);
            }
        }

        // A single feature on each flap, in the coordinates used by the existing lid curves.
        internal static void Focus(Material mat,string id)
        {
            (Vector4 area, int finish) target=id switch {
                "void"    => (new Vector4(61,89,24,22),2),       // ruby
                "bin"     => (new Vector4(172,66,118,42),1),     // bent tin
                "dragon"  => (Vector4.zero,4),                    // inside the iris only
                "wood"    => (new Vector4(299,39,37,34),1),       // axe edge
                "stars"   => (new Vector4(437,54,39,38),2),       // objective
                "shroom"  => (Vector4.zero,3),     // gills
                "oven"    => (new Vector4(73,31,46,22),0),        // copper chimney
                "loom"    => (new Vector4(148,51,25,28),7),       // silk
                "bell"    => (new Vector4(240,38,63,31),0),       // lower casting
                "left"    => (new Vector4(249,73,96,36),1),       // visor
                "oak"     => (new Vector4(208,26,50,20),0),      // leaf
                "moon"    => (new Vector4(238,50,63,12),0),       // brass sphere
                "scale"   => (Vector4.zero,8),       // cooling fissures
                "sun"     => (new Vector4(240,24,29,25),0),       // inset disc
                "letter"  => (new Vector4(64,104,17,17),6),       // pressed wax
                "watch"   => (Vector4.zero,5),       // balance wheel
                "hero" => (new Vector4(252,5,44,30),0),
                "clock" => (new Vector4(240,43,22,19),1),
                "spell" => (new Vector4(451,9,27,24),2),
                "lucia" => (new Vector4(240,24,40,29),0),
                "fury" => (new Vector4(407,9,50,11),1),
                "shade" => (new Vector4(219,92,21,13),2),
                _ => (Vector4.zero,0)
            };
            int movement=id switch {
                "loom"=>1, "bell"=>2, "moon"=>3, "oven"=>4, "stars"=>5,
                "shroom"=>6, "oak"=>7, "scale"=>9, "wood"=>10, "left"=>11,
                "sun"=>12, "bin"=>13, "dragon"=>14, "letter"=>15, "void"=>16, _=>0
            };
            if(id=="eclipse")mat.EnableKeyword("BAG_ECLIPSE");
            else if(id=="watch")mat.EnableKeyword("BAG_CLOCKWORK");
            else if(movement!=0)mat.EnableKeyword("BAG_WORKSHOP");
            mat.SetFloat("_Movement",movement);
            mat.SetVector("_Facet",target.area);
            mat.SetFloat("_Finish",target.finish);
        }

        internal static void Step(Material mat,float seconds,bool still,float fold,ref Rhythm rhythm,float dt)
        {
            // The interaction finishes once. The slow mechanical cycle keeps
            // its own clock and survives a tap or a mid-stroke reversal.
            float t=Mathf.Clamp01(seconds/.96f);
            float amount=still || t>=1 ? 0 : Mathf.SmoothStep(0,1,t/.24f)*Mathf.SmoothStep(0,1,(1-t)/.47f);
            float tuck=Mathf.SmoothStep(0,1,Mathf.Clamp01(fold/77f));
            mat.SetVector(Stroke,new Vector4(t,amount,tuck,0));
            mat.SetVector(Rest,rhythm.Advance(dt,amount,still));
        }

        internal static Material Surface(Sprite sprite,int tone,int id,Material material)
        {
            if(!material){
                var shader=Resources.Load<Shader>(BagLook.Path+"AtelierLight");
                if(!shader || !shader.isSupported)return null;
                material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
            }
            if(id<24)material.SetFloat(Pendant,id);
            material.SetVector("_Tile",DataUtility.GetOuterUV(sprite));
            // Bell, silk, cut glass, clasp, wood and pearl have different specular lobes.
            material.SetVector("_Grain",tone switch {
                0=>new Vector4(1,.83f,.52f,.17f),
                1=>new Vector4(.34f,.27f,.21f,.33f),
                2=>new Vector4(.70f,.93f,1,.14f),
                3=>new Vector4(.89f,.79f,.65f,.12f),
                4=>new Vector4(.48f,.32f,.15f,.28f),
                _=>new Vector4(.64f,.92f,.88f,.25f)
            });
            material.SetVector(Swing,Vector4.zero);
            return material;
        }

        internal static void Tilt(Material m,float angle,float velocity,float phase,bool still)
        {
            if(!m)return;
            float amplitude=Mathf.SmoothStep(0,1,Mathf.InverseLerp(9,82,Mathf.Abs(velocity)));
            // Idle breathing is below the threshold. The glint follows the actual pendulum.
            m.SetVector(Swing,new Vector4(Mathf.Clamp(angle/16f,-.44f,.44f),amplitude,still?0:phase,still?0:1));
        }
    }
}
