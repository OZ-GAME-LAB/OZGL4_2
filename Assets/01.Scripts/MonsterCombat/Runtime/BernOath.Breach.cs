using UnityEngine;
using static UnityEngine.Mathf;

namespace OZGL4.Monsters
{
    internal sealed partial class BernOath
    {
        // Keep the two raised banks separate from stones ejected by the impact.
        // All coordinates are relative to the same contact point as the descending tip.
        const float GroundEnd = 3.68f;
        float groundAge = -1;
        internal bool Settling => groundAge >= 0;
        readonly Vector3[] block = new Vector3[8];

        static float SplitLine(float z) =>
            .148f*Sin(z*2.73f+.513f)+.084f*Sin(z*5.739f+.12f)+.044f*Sin(z*11.31f);

        void Banks(Vector3 hero, float t)
        {
            if(t > 2.85f) return;
            for(int bank=0;bank<2;bank++)
            {
                float sign=bank==0?1:-1;
                var across=side*sign;
                float end=-8.359f+.162f*bank;
                for(int j=0;end<3.72f&&j<32;j++)
                {
                    int key=1291+bank*137+16*j;
                    float r=Seed(key), v=Seed(key+1), q=Seed(key+2);
                    float length=.302f+.626f*q;
                    float z=end+.5f*length;
                    end+=length;
                    float age=t-.031f*Abs(z)-.073f*v-.011f;
                    if(age<0)continue;
                    float margin=Gate(-8.847f,-6.71f,2.08f,4.177f,z);
                    float rebound=Gate(.01f,.127f+.056f*q,.192f,.561f+.193f*v,age);
                    float keep=1-Rise(1.714f+r*.477f,2.52f+.262f*v,t);
                    float rise=Rise(0,.22f+.076f*r,age)*keep;
                    float sink=Rise(.914f+.396f*v,1.722f+.356f*q,t);
                    float lift=((.781f-.151f*sink)*rise+.423f*rebound)*margin;
                    if(lift<.005f)continue;
                    // Keep a small breach in the near bank around the adventurer's feet.
                    float clear=1-.422f*(1-Rise(.379f,1.217f,Abs(z)));
                    float splinter=Seed(key+4);
                    float heel=Seed(key+5);
                    float open=(.431f+.264f*r+.119f*Sin(2.776f*z))*lift;
                    float width=.609f+.574f*v+.126f*r;
                    float high=.359f+.594f*r+.233f*v;
                    // Some stones break inwards instead of staying upright in the bank.
                    float topple=splinter<.26f?.41f+.49f*heel:1;
                    float h=high*lift*clear*topple;
                    float bottom=(1-rise)*-.176f;
                    var at=hero+axis*z+side*SplitLine(z)+across*open;
                    var span=axis*(length*.521f);
                    var skew=across*(.327f*(q-.543f)+.175f*Sin(z*3.71f));
                    var up=Vector3.up*h;
                    // Break the stone into unequal facets. The inner edge lifts from
                    // below, while the foot of the slab stays buried in the paving.
                    block[0]=at-span-skew+up*(.387f+.819f*heel);
                    block[1]=at+span*(.31f-.92f*q)-across*(.092f+.137f*v)+up*(.738f+.394f*splinter);
                    block[2]=at+span*(.767f+.209f*r)+skew+up*(1.039f-.644f*heel);
                    block[3]=at+span*(1.06f+.217f*v)+across*(width*.49f)+up*(.261f+.491f*Seed(key+3));
                    block[4]=at+span*(.39f+.568f*r)+across*width+up*(.041f+.349f*Seed(key+7));
                    block[5]=at+span*(.211f-.674f*v)+across*(width*(1.143f-.291f*q))+up*(.026f+.088f*r);
                    block[6]=at-span*(.681f+.319f*r)+across*(width*.862f)+up*(.163f+.12f*v);
                    block[7]=at-span*(.826f+.339f*q)+across*(width*.379f)+up*(.051f+.553f*heel);
                    var middle=(block[0]+block[2]+block[4]+block[6])*.25f;
                    float tip=sign*(.31f+.817f*rise)*lift;
                    var yaw=Quaternion.AngleAxis((splinter-.49f)*31.3f*tip,Vector3.up);
                    var lean=Quaternion.AngleAxis((11.2f*rebound-13.81f*sink+.26f)*(r+heel-.85f),axis);
                    int start=vertices.Count;
                    float fire=keep*Gate(.012f,.163f,.876f,2.431f,age);
                    var tint=new Color(r,fire,rise,1);
                    for(int ring=0;ring<3;ring++)
                    for(int i=0;i<8;i++)
                    {
                        var p=block[i];
                        float chip=Seed(key+i+8);
                        if(ring==0)
                        {
                            p=Vector3.Lerp(p,middle,.047f+.161f*chip);
                            p.y+=h*(.022f+.198f*chip);
                        }
                        if(ring==2)
                        {
                            p+=across*(.147f-.24f*q+.127f*chip)+axis*((chip-.53f)*.229f);
                            p.y=hero.y-.279f;
                        }
                        p=middle+yaw*(lean*(p-middle));
                        p.y+=bottom;
                        Vertex(p,new Vector3(i<3?1:0,ring==2?0:1,ring==0?0:1),15,tint);
                    }
                    for(int i=1;i<7;i++) Face(start,start+i,start+i+1);
                    for(int i=0;i<16;i++)
                    {
                        int a=start+i, b=i%8==7?a-7:a+1;
                        Face(a,b,b+8);
                        Face(a,b+8,a+8);
                    }
                    // Rubble at the foot of the broken slab masks its contact with the floor.
                    for(int k=0;k<(splinter<.26f?5:3);k++)
                    {
                        float u=Seed(key+227+k), w=Seed(key+154+k);
                        var p2=at+across*(width*(.547f+.928f*u))+axis*((.433f-w)*.871f);
                        float size=(.112f+.24f*w+.081f*heel)*(k==0?1.013f:.733f);
                        p2.y+=size*(.613f*lift-1.317f*(1-rise));
                        var rot=Quaternion.LookRotation(axis)*Quaternion.Euler(51*u,176*w,-sign*lift*(17+39*v));
                        Chip(p2,rot,size,size*(.178f+.201f*r),.727f+q*.71f,key+35+k,.683f*fire);
                    }
                }
            }
        }
    }
}
