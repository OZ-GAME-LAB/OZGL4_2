using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace GameLab.UI
{
    internal sealed partial class Heartwood
    {
        // Thin veins follow the animated wood in its own local frame. Lift
        // them off the surface at irregular intervals so they tuck back into
        // the bark as the palms rotate or the root bends.
        void Resin(in Limb limb, float size, float reach, float heat, float rise, int seed, bool fist)
        {
            if (size<.02f || reach<.14f || heat<.013f) return;
            const int cuts=32;
            int count=fist?5:4;
            for(int j=0;j<count;j++)
            {
                int key=seed+37*j;
                float turn=(j%2==0?1:-1)*(fist?4.32f:2.96f);
                float spin=2*PI*j/count+R(key+43)*1.07f;
                float span=R(key+17);
                float front=rise*(1.08f+.22f*span)-.16f*R(key+5);
                Color tint=j%3==0?Spring:j%3==1?Heart:Gold;
                var prev=Vector3.zero;
                var last=Vector3.zero;
                for(int k=0;k<=cuts;k++)
                {
                    float v=(float)k/cuts;
                    float u=v*reach;
                    var point=limb.At(u,out var dir,out var x,out var y);
                    float a=spin+turn*u+.21f*Sin(16*u+seed)+.098f*Sin(31*u+j);
                    float radial=fist?(.931f+.396f*u-.84f*S(.761f,1,u)):(1.177f-.984f*u);
                    float ridge=1+.118f*Sin(u*22.38f+key)+.079f*Cos(u*39.3f+key);
                    var d=x*Cos(a)+y*Sin(a);
                    var p=point+d*(size*radial*ridge);
                    var tangent=k==0?dir:Unit(p-prev,dir);
                    var side=Unit(Cross(tangent,camera.transform.forward),x);
                    if(Dot(side,last)<0)side=-side;
                    last=side;
                    float tip=Exp(-88f*(front-u)*(front-u));
                    float live=S(.035f,.211f,v)*S(1,.819f,v)*S(front+.12f,front-.12f,u);
                    float breath=.7f+.3f*Sin(22*u+spin-6.1f*now);
                    float width=(fist?.11f:.098f)*(.53f+.72f*span+.76f*tip)*(.68f+.32f*breath);
                    var c=Tint(tint,live*heat*(.56f*breath+1.85f*tip));
                    int id=air.Count;
                    air.Vertex(p-side*width,default,-1,u,12,span,c);
                    air.Vertex(p+side*width,default,1,u,12,span,c);
                    if(k>0)air.Quad(id-2,id-1,id,id+1);
                    prev=p;
                }
                if(front<=.07f||front>=reach) continue;
                var focus=limb.At(front,out var along,out var right,out var normal);
                float angle=spin+turn*front+.21f*Sin(16*front+seed)+.098f*Sin(31*front+j);
                var ray=right*Cos(angle)+normal*Sin(angle);
                focus+=ray*size*(fist?1.24f:(1.33f-.95f*front));
                float kick=heat*S(.07f,.26f,front)*S(reach,reach-.13f,front);
                Gleam(focus,.42f,tint,.59f*kick);
                Streak(focus-along*.116f,focus+along*.207f,.037f,Heart,1.79f*kick);
            }
        }

        // Broken bark, knots and new growth sit in the trunk's own frame.
        void BarkDetail(in Limb stem, float width, float growth, float energy, int seed)
        {
            for (int j=0;j<108;j++)
            {
                int key=seed+152*j;
                float t=.246f+R(key)*.696f;
                float live=S(t,Min(.999f,t+.09f),growth);
                if(live<=.01f)continue;
                float a=2.39996f*j+seed;
                float w=width*(1-t)+.041f;
                var centre=stem.At(t,out var tangent,out var x,out var y);
                var outward=x*Cos(a)+y*Sin(a);
                var axis=Cross(outward,tangent);
                var point=centre+outward*w*(1.087f+.281f*R(key+4));
                float push=R(key+7);
                var facing=Unit(tangent+axis*(.4f-R(key+5)*.51f)+outward*.25f,tangent);
                float size=width*live*(.18f+.367f*push)*(1-.644f*t);
                Slab(point,facing,outward,size,size*(.217f+.194f*push),size*.252f,energy*.277f,key,true);
                if (j%4==0 && size>.021f)
                {
                    var lift=Unit(facing*.728f+outward*(.344f+R(key)) + axis*(R(key+3)-.5f),facing);
                    var near = point-outward*w*.201f;
                    var middle = near+(outward*.94f+lift*.87f)*size;
                    var tip = middle+lift*(size*(.81f+.693f*R(key+8)));
                    var spur = new Limb(near,point+outward*size,middle+axis*size*.19f,tip,axis);
                    Trunk(spur,size*.411f,.018f,live,key+37,energy*.54f,5,6);
                    for(int k=0;k<4;k++)
                    {
                        int id = key+89*k;
                        float a0=k*2.399963f;
                        var tilt=axis*Sin(a0)+outward*Cos(a0);
                        var sprout = Unit(lift*(.59f+R(id+11)) + tilt,up);
                        var leaf = Vector3.Lerp(middle,tip,R(id)) + tilt*size*.17f;
                        Leaf(leaf,sprout,axis+facing*.61f,size*(.84f+1.11f*R(id+2)),id,.053f*energy);
                    }
                }
                if(j%3==0)
                {
                    var tip=point+(outward*.65f+facing*.77f)*size;
                    Leaf(tip,outward+facing*.31f,axis,size*1.18f,key,energy*.14f);
                    Leaf(tip,outward*.63f-axis,tangent,size*.86f,key+622,energy*.07f);
                }
                if (R(key+3)>.69f)
                {
                    var knot=point+outward*(size*.197f);
                    Streak(knot-facing*.13f,knot+facing*.18f,size*.241f,Honey,energy*.54f);
                    Gleam(knot,size*.79f,Gold,energy*.171f);
                }
            }
        }

        void DrawSap(Vector3 fist, float u, float blend, float peak)
        {
            // Spiral up from the forest floor before the palms touch. The last
            // motes are caught in the bark and thrown off on the way down.
            if(blend<=.001f)return;
            for(int i=0;i<6;i++)
            {
                float alpha=blend*S(.138f,.46f,u);
                float k=i*1.0471976f;
                float a=k+now*.89f;
                float r=2.65f+R(i+9)*1.31f;
                var at=Ground(home+Radial(a)*r);
                var trail=new Limb(at,at+Radial(a+1.78f)*3.65f+up*3.47f,
                    fist+Radial(a+2.16f)*3.8f-up*.46f,fist,across);
                for(int h=0;h<15;h++)
                {
                    float v=Repeat(now*(.49f+R(i+48)*.51f)+h*.06667f,1);
                    float rim=S(0,.17f,v)*S(1,.74f,v);
                    var p=trail.At(v,out var forward,out var right,out var top);
                    var d=Unit(right*Sin(h*7.31f)+top*Cos(h*6.13f),up);
                    p+=d*(.41f*R(i*31+h));
                    var c=Color.Lerp(Mist,Honey,S(.43f,.82f,v));
                    float w=rim*alpha;
                    Streak(p,p-forward*(.16f+peak*.33f),.016f+R(h+i)*.029f,c,w*.89f);
                    Gleam(p,.21f,c,.423f*w);
                    Gleam(p,.084f,c,w);
                }
            }
        }
    }
}
