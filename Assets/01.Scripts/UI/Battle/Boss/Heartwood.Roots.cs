using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace GameLab.UI
{
    internal sealed partial class Heartwood
    {
        // Use the same moving frame for the trunk, its twisted bark and the lateral shoots.
        readonly struct Limb
        {
            readonly Vector3 a, b, c, d, side;
            internal Limb(Vector3 start, Vector3 lift, Vector3 elbow, Vector3 tip, Vector3 right)
            {
                a = start; b = lift; c = elbow; d = tip; side = right;
            }

            internal Vector3 At(float u, out Vector3 along, out Vector3 x, out Vector3 y)
            {
                float v = 1-u;
                along = Unit((b-a)*(v*v)+(c-b)*(2*u*v)+(d-c)*(u*u), up);
                y = Unit(Cross(along, side), forward);
                x = Cross(y, along);
                return (v*v*v)*a + (3*u*v*v)*b + (3*u*u*v)*c + (u*u*u)*d;
            }
        }

        static float Radius(float root, float top, float u) =>
            Lerp(root, top, u) * (1 + .094f * Sin(PI*u) + .028f * Sin(17.11f*u));

        void Trunk(in Limb path, float radius, float end, float reach, int seed, float sap, int rings,
            int sides, float braid = 0, float start = 0, float wrap = 0, float wind = 0)
        {
            if (reach <= start+.006f || radius < .009f) return;
            float spin = R(seed) * 6.28f, tint = .65f + .54f * R(seed+12);
            float length = 0;
            Vector3 previous = default;
            for (int j = 0; j <= rings; j++)
            {
                float u = Lerp(start, reach, (float)j/rings);
                var p = path.At(u, out var axis, out var x, out var y);
                float r = Radius(radius, end, u);
                if (braid > 0)
                {
                    float a = wrap + u * wind + .17f*Sin(u*11+seed);
                    p += (x*Cos(a) + y*Sin(a)) * Radius(braid, end, u);
                    r = radius*(.81f+.26f*Sin(u*PI))*(1-.81f*S(.774f,1,u));
                }
                if (reach < .993f) r *= Lerp(.09f,1,S(0,.16f,reach-u));
                if (j != 0) length += Distance(p,previous);
                previous = p;
                int k = wood.Count;
                float rough = .158f + .059f * Sin(PI*u);
                float twist = spin + u * (1.07f + .46f * Sin(seed)) + .154f * Sin(8.9f*u+spin);
                for (int i = 0; i <= sides; i++)
                {
                    float v = i/(float)sides;
                    float a = v*2*PI, phi = a + twist;
                    float ridge = Cos(5*a + .36f*Sin(12*u+spin)) + .47f*Sin(3*a + spin + u*2);
                    float split = Sin(23*u+seed+2*a)*.051f + .045f*Sin(7*a+seed+u*31);
                    float bump = Sin(5*a) * .25f + split;
                    var outwards = x*Cos(phi) + y*Sin(phi);
                    var normal = outwards + (y*Cos(phi)-x*Sin(phi))*bump + axis * (.11f*(1-end/radius));
                    var at = p + outwards * (r * (1+rough*ridge+split));
                    var c = Bark * (tint * (.83f+.19f*ridge) * (.59f+.41f*S(0,.28f,u)));
                    float bright = sap * (.51f+.35f*Sin(3*a+spin+u*7-now*4.3f)) * (1-S(.74f,1,u)*.76f);
                    wood.Vertex(at, normal, v*(radius > .54f ? 2 : 1)+R(seed), length*.376f+R(seed+7), 0, spin, Tint(c,bright));
                    if (i==0 || j==0) continue;
                    int m = k+i;
                    wood.Quad(m-sides-2,m-sides-1,m-1,m);
                }
            }
        }

        void CrownRoot(Vector3 seat, Vector3 side, float width, float height, float growth, float energy, float age, int seed)
        {
            if (growth <= .01f) return;
            var axis = Unit(Cross(side,up),across);
            var curl = side * (height * (.293f+.168f*R(seed)));
            var end = seat + up*height + curl*.731f + axis*(.15f*height);
            var stem = new Limb(seat-up*(.341f*height), seat+up*(.677f*height)-curl*(.69f+.364f*R(seed+7)),
                end-curl*(1.02f+.29f*R(seed+82))+up*(.036f*height), end, axis);
            float girth = width * S(0,.57f,growth);
            Trunk(stem,girth,.054f*RootScale,growth,seed,energy*.84f,31,23);
            for (int j=0;j<5;j++)
            {
                float v = 1.25664f*j+seed;
                float l = Min(growth,.75f+.22f*R(seed+j+9));
                Trunk(stem,girth*(.167f+.132f*R(seed+137+j)),.003f,l,seed+32+j,energy*.92f,16,8,
                    .96f*girth,0,v,2.91f+j*.339f);
                float t = .27f+j*.107f;
                if (growth <= t) continue;
                var p = stem.At(t,out var tangent,out var x,out var y);
                var outward = x*Cos(v)+y*Sin(v);
                p += outward * girth*(1-t)*.63f;
                var b = p + outward * width*.74f + tangent*(.19f*RootScale);
                var c = b + (tangent+outward*.77f)*((.092f+.143f*R(seed+j+128))*height);
                var tip = c + (tangent-side*.57f)*(.106f*height);
                var twig = new Limb(p,b,c,tip,Cross(tangent,outward));
                Trunk(twig,.26f*girth,.005f,S(t,t+.25f,growth),seed+53+j,energy*.92f,9,7);
                for (int h = 0; h < 3; h++)
                {
                    var at = twig.At(.41f+h*.16f,out var f,out var r,out var s);
                    if (growth<t+.20f) continue;
                    Leaf(at,r*((h&1)==0?.74f:-.74f)+f*.69f,s,.178f*girth*(1.18f-.16f*h),seed+9*h+j,.3f*energy);
                }
            }
            BarkDetail(stem,girth,growth,energy,seed);
            Resin(stem,girth,growth,energy*.92f,S(.014f,.637f,age),seed,false);
        }

        // The elbows and wrists turn independently throughout the attack. Keep
        // the bark locked to each forearm so the palms can actually close.
        Vector3 Gauntlet(Transform left, Transform right, float u)
        {
            Vector3 centre = (left.position+right.position)*.5f;
            float end = S(1.424f,1.091f,u);
            float swell = S(.071f,.593f,u)*end;
            float heat = S(.139f,.689f,u)*end;
            for (int j=0;j<2;j++)
            {
                var hand = j==0 ? left : right;
                var wrist = hand.position;
                var elbow = hand.parent.position;
                var axis = Unit(wrist-elbow,up);
                var side = Unit(Cross(axis,hand.forward),across);
                var other = Cross(axis,side);
                var knuckle = wrist+axis*.494f;
                int seed = j*311+513;
                var arm = new Limb(elbow-axis*.58f,elbow-axis*.12f,wrist,knuckle,side);
                float size = swell*(.83f+.081f*Sin(u*6.3f+j));
                Trunk(arm,.547f*size,.79f*size,1,seed,1.319f*heat,12,15);
                for(int k=0;k<9;k++)
                {
                    int id=seed+k*31;
                    float angle=k*2.39996f+R(id+7)*.198f;
                    var d=side*Cos(angle)+other*Sin(angle);
                    var cross=Cross(axis,d);
                    float weight=S(.068f+.152f*R(id),.452f+R(id+1)*.213f,u);
                    float start=.27f+.29f*R(id+12);
                    float cap=S(.45f,.729f,u);
                    var a=elbow-axis*start+size*(d*.42f+cross*.33f);
                    var b=elbow+axis*.49f+size*(d*(.891f+.193f*R(id+4))+cross*.47f);
                    var c=knuckle-axis*.091f+size*(d*(1.019f+.31f*R(id+3))-cross*.45f);
                    var f=knuckle + axis*size*(.41f+R(id+31)*.34f) + size*(d*(.875f-.61f*cap)-cross*.341f);
                    var shell=new Limb(a,b,c,f,cross);
                    float energy = heat*(1.12f+R(id+2)*1.34f);
                    Trunk(shell,size*(.192f+.184f*R(id+8)),.008f,weight,id+3,energy,15,9);
                    float scale=weight*size;
                    if(scale<=.097f)continue;
                    var p=shell.At(.4f,out var along,out var acrossShell,out _);
                    var shoot=new Limb(p,p+d*scale*.32f,p+(d*.44f-axis*.594f)*scale,
                        p+(d*.72f-axis*(.731f+.54f*R(id+42))+cross*.37f)*scale,acrossShell);
                    Trunk(shoot,.18f*scale,.008f,weight,id+1,energy,7,6);
                    for(int i=1;i<4;i++)
                    {
                        var q=shell.At(.22f+i*.149f,out along,out acrossShell,out _);
                        var hit=q+d*scale*(.166f+.095f*R(id+i));
                        Slab(hit,along,d,.34f*scale,.147f*scale,.081f*scale,heat,id*7+i,true);
                        if(i!=2)continue;
                        Leaf(hit,d*.42f-along*.74f+cross*.51f,acrossShell,.41f*scale,id+7,heat*.41f);
                        if(k%3==0) Gleam(hit+d*.191f,.247f*scale,j==0?Heart:Spring,.641f*energy);
                    }
                }
                Resin(arm,size,1,heat*2.17f,S(.205f,.814f,u),seed,true);
                var light=wrist+Unit(camera.transform.position-wrist,up)*(.88f*size);
                Gleam(light,1.39f*size,Spring,heat*.315f);
                Gleam(light,.57f*size,Heart,heat*.398f);
            }
            var face = centre+Unit(camera.transform.position-centre,up)*.741f;
            float seal = S(.537f,.724f,u)*end;
            Gleam(face,1.64f,Heart,seal*.344f);
            Gleam(face,.73f,Spring,seal*.896f);
            return centre;
        }
    }
}
