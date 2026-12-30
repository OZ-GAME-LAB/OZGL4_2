using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class BagRelief
    {
        const float Tau=2*PI;
        readonly Vector4[] spheres=new Vector4[2];
        readonly Vector2[] rope=new Vector2[16];
        readonly Vector4[] flutter=new Vector4[3];
        float crystalRise,release,water,dia,altar,arrival;
        static float Seed(int j)
        {
            uint x=unchecked((uint)(j+319)*0x9e3779b9u);
            x=unchecked((x^(x>>16))*0x21f0aaadu);
            return ((x^(x>>16))&0x00ffffffu)/16777216f;
        }

        void Settle()
        {
            release=Smooth(p,.36f,.872f);
            arrival=f[17];altar=142-f[14];
            if(id!="cosmos")return;
            float cycle=t*Tau/13.2f;
            f[12]=(-26.14f+8.37f*Cos(cycle))*(1-Smooth(p,.41f,.873f))+
                Smooth(p,.873f,.995f)*(.45f+15.64f*Sin(cycle+.64f));
            f[13]=.223f*t+f[15]*1.49f;
        }

        // Effects sample the actual rig after composition. This also handles an
        // interrupted action when the wing or thread has only moved halfway.
        void TrackMount(Hinge h,Matrix4x4 m)
        {
            float x=m.m03,y=-m.m13;
            switch(h.kind){
            case 81: hourSize=new Vector2(m.m00,-m.m10).magnitude;hourCenter=new Vector2(x,y);hourRight=new Vector2(m.m00,-m.m10).normalized;break;
                case 82: oldLamp=new Vector2(x,y);break;
                case 83: oldBell=new Vector2(x-59*m.m01,y+59*m.m11);break;
                case 85: castleBirds[h.index]=new Vector3(x,y,m.m23);break;
                case 86: {
                    var d=castleWindows[h.index];
                    actualWindows[h.index]=WindowAt(m,d.x,d.y);
                    break;
                }
                case 87:case 88:{
                    int k=6+2*h.index+(h.kind-87);
                    var d=castleWindows[k];actualWindows[k]=WindowAt(m,d.x,d.y);
                    break;
                }
                case 89: townDial=new Vector2(x,y);break;
                case 91: hangingLamp[h.index]=WindowAt(m,0,18);break;
                case 92: bargeLamp[h.index]=WindowAt(m,0,9);break;
                case 84: lampPos[h.index]=new Vector2(x-12*m.m01,y+12*m.m11);break;
                case 18:crystalRise=141-y;break;
            case 20:altar=y-46;break;
            case 23:water=m.m33<.5f?altar:y;dia=m.GetColumn(0).magnitude;break;
            case 31:case 32:
                spheres[h.kind-31]=new Vector4(x,y,m.m23,(h.kind==31?58.2f:63.7f)*m.GetColumn(0).magnitude);
                break;
            case 54:
                rope[h.index]=new Vector2(x,y);
                if(h.index==14)rope[15]=new Vector2(x-22f*m.m01,y+22f*m.m11);
                break;
            case 19:case 56:
                flutter[h.index]=new Vector4(x,y,m.m23,m.GetColumn(0).magnitude);
                break;
            }
        }

        // A single orbital clock is independent of the state of the clasps. It keeps
        // both moons tangent to their paths across rest, fold, and rapid reversals.
        void Orbit(Hinge h,ref Vector3 pos,ref Quaternion rot,ref Vector3 scale)
        {
            float hinge=Ease(p,.048f,.373f),arm=.866f+.134f*hinge;
            float retract=Ease(p,.193f,.847f),lift=Pulse(p,.12f,.44f,.96f);
            float clock=t*Tau/13.2f,tilt=Sin(.476f*t+.24f);
            Hinge parent=h.parent<0?default:joints[h.parent];
            int d=h.kind==32||parent.kind==32?1:-1;
            switch(h.kind){
            case 36:
                rot=Y(.075f*Sin(1.428f*t)+.145f*lift)*Turn(.016f-.151f*hinge+.101f*tilt-.114f*lift);
                scale=Vector3.one*arm;
                break;
            case 37:
                pos=new Vector3(0,-15+51*hinge+27*lift-4.3f*Sin(.951f*t),10+29*hinge);
                break;
            case 31:case 32:
                float a=.085f+PI*retract+clock+(d>0?0:PI);
                float x=Mix(d*249,(249+38*hinge)*Cos(a),hinge);
                float y=Mix(d*8,(57+12*lift)*Sin(a),hinge);
                pos=new Vector3(x,-y,132+67*Sin(a))/arm;
                scale=Vector3.one*((1+.11f*Sin(a)*hinge+.085f*lift)/arm);
                rot=Turn(d*(-.234f-.066f*Cos(.95f*t))-.123f*lift+.145f*hinge);
                break;
            case 33:
                float beat=Pulse(Repeat(t+1.82f,13.2f),6.73f,7.57f,8.44f)*Smooth(p,.61f,.963f);
                rot=Z(d*.157f+.218f*tilt+.169f*Sin(1.428f*t+d))*
                    X(1.249f+.139f*Sin(1.428f*t+.8f*d)+.334f*lift+d*.11f*beat);
                break;
            case 34:case 35:
                if(h.kind==35&&parent.kind!=34){
                    if(parent.kind==31||parent.kind==32)
                        rot=Y(d*(.477f*t*(d>0?1:2)+4.43f*retract))*Z(d*.183f);
                    break;
                }
                int satellite=h.kind==35?parent.index:h.index;
                int j=satellite==1?1:0;
                d=satellite==2?1:-1;
                float v=-clock*(d>0?3:4+j)+2.57f*j+.83f*d-3.62f*retract;
                float r=d>0?134:j!=0?111:98;
                if(h.kind==35)rot=Y(-v);
                else pos=new Vector3(r*Cos(v),-r*.45f*Sin(v),r*.8f*Sin(v));
                break;
            }
        }

        // The tips breathe independently. The knuckle and sector gear keep the authored trajectory.
        void Feather(Hinge h,ref Vector3 pos,ref Quaternion rot)
        {
            if(h.kind==1){pos.y+=.84f*f[10]*Sin(t*1.219f);return;}
            int j=h.index%(h.kind==2?7:20);
            float a=Sin(t*1.45f+j*.23f)*.012f+Cos(t*.73f-j*.39f)*.005f;
            a+=.035f*Bounce(reaction-j*.009f,17,5.6f)*direction;
            if(h.kind==2)rot=Turn(q*a*(.48f+.073f*j))*rot;
            else rot=Turn((.18f+.82f*p)*a*(j%4+1)*.72f)*rot;
        }

    }
}
