using UnityEngine;
using UnityEngine.Rendering;

namespace OZGL4.Monsters
{
    // 실제 손과 아군의 흉곽 좌표를 받아 치유 동작의 시간 안에서만 그린다.
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(220)]
    public sealed class FishmanTide : MonoBehaviour
    {
        // 다음 순번의 동료도 80에서 자체 보정을 마친 뒤에야 같은 프레임의 가슴 위치가 확정된다.
        int queued = -1;
        float clock, size;
        Transform heart, facing;
        FishmanHands hand;
        Camera eye;
        Material art;
        FishmanMotion receiver;
        bool settling;

        internal void Schedule(Material material, Camera camera, float time, FishmanHands hands,
            Transform target, Transform look, float scale, FishmanMotion recipient)
        {
            if (queued != Time.frameCount-1 || heart != target || time < clock)
            {
                previous = float.PositiveInfinity;
                settling = false;
            }
            queued = Time.frameCount;
            art = material;
            eye = camera;
            clock = time;
            size = scale;
            hand = hands;
            receiver = recipient;
            heart = target;
            facing = look;
        }

        void LateUpdate()
        {
            if (queued == Time.frameCount && heart && facing && heart.gameObject.activeInHierarchy)
                Draw(art,eye,clock,hand.SendPoint,heart.position,facing.forward,size);
        }

        void OnDisable()
        {
            queued = -1;
            heart = facing = null;
            hand = null;
            receiver = null;
            eye = null;
            previous = float.PositiveInfinity;
        }

        static readonly int Tint = Shader.PropertyToID("_Tint");
        static readonly int Pulse = Shader.PropertyToID("_Pulse");
        static Mesh quad;
        MaterialPropertyBlock values;
        void Awake() => values = new MaterialPropertyBlock();
        readonly Matrix4x4[] poses = new Matrix4x4[24];
        readonly Vector4[] colors = new Vector4[24];
        readonly Vector4[] changes = new Vector4[24];
        Vector3 origin, right, up, front, previousFinger;
        float previous = float.PositiveInfinity;
        int count;

        static float Ease(float a, float b, float f) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,f));
        static float Arc(float p) => 4*p*(1-p);

        void Sheet(Vector3 center, Vector3 axis, Vector3 rising, float width, float height, Vector3 tint,
            float alpha, int type, float progress, float age, float curve = 0f)
        {
            if (alpha < .002f || width < .001f || height < .001f) return;
            var normal = Vector3.Cross(axis,rising);
            if (normal.sqrMagnitude < .000001f) return;
            poses[count] = Matrix4x4.TRS(center, Quaternion.LookRotation(normal,rising),new Vector3(width,height,1));
            colors[count] = new Vector4(tint.x,tint.y,tint.z,alpha);
            changes[count++] = new Vector4(type,progress,age,curve);
        }

        void Mist(Vector3 center, float length, float height, float angle, Vector3 tint, float gain, int type, float t)
        {
            float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
            Sheet(center, right*c+up*s, up*c-right*s, length,height,tint,gain,type,0,t);
        }

        void Draw(Material art, Camera camera, float time, Vector3 finger, Vector3 heart,
            Vector3 facing, float scale)
        {
            if (!quad) quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            if (!quad || !camera || !art) return;
            if (time < -44f || time >= 35f)
            {
                previous = float.PositiveInfinity;
                return;
            }
            var view = camera.transform;
            up = view.up; right = view.right; front = view.forward;
            count = 0;
            // 손이 뒤로 접힐 때 물결도 손을 따라 되감기지 않도록 이탈 순간을 보간한다.
            if (time < -8 || time < previous)
                origin = finger;
            else if (previous < -8)
                origin = Vector3.Lerp(previousFinger,finger,Mathf.InverseLerp(previous,time,-8));
            previousFinger = finger;
            previous = time;
            var shore = heart + scale*(facing*.17f - Vector3.up*.015f - front*.34f);
            var spring = origin-front*(.16f*scale);
            var route = shore-spring;
            float life = (time+44f)/79f;
            var deep = new Vector3(.067f,.37f,.281f);
            var pearl = new Vector3(.61f,1.02f,.713f);
            var foam = new Vector3(.213f,.694f,.462f);

            float draw = Ease(-44,-29,time)*Ease(-7,-14,time);
            if (draw > 0)
            {
                float spin = (time+44f)*.103f;
                Mist(spring,.61f*scale,.5f*scale,0,deep,.42f*draw,3,life);
                Mist(spring,.174f*scale,.16f*scale,spin,pearl,.85f*draw,1,life);
                for (int j=0;j<3;j++)
                {
                    float t = spin + j*2.24f + .24f*Mathf.Sin(spin + j);
                    float rad = scale*(.143f-.076f*Ease(-40,-17,time))*(1f+.19f*Mathf.Sin(j*3.1f+spin));
                    var offset = right*Mathf.Cos(t)*rad + up*Mathf.Sin(t)*rad;
                    float w = .319f - j*.043f;
                    Mist(spring+offset,w*scale,.095f*scale,t+1.82f,foam,(.76f-.13f*j)*draw,1,life);
                }
            }

            if (time >= -11f && time < 7f && route.sqrMagnitude > .02f)
            {
                float p = Mathf.Clamp01((time+11f)/11f);
                float journey = p*p*(1.6f-.6f*p);
                float reach = journey+Mathf.Max(0,time)*.067f;
                float dissolve = Ease(7f,0f,time);
                var line = route.normalized;
                var lift = Vector3.Cross(front,line).normalized;
                if (Vector3.Dot(lift,up)<0) lift = -lift;
                float size = Mathf.Min(1.21f*scale,route.magnitude*.72f);
                float bend = .103f * size;
                Sheet(spring+route*.5f,line,lift,route.magnitude,size,foam,1.02f*dissolve,0,reach,life,bend/size);
                var head = spring+route*journey+lift*(bend*Arc(journey));
                float tilt = Mathf.Atan2(Vector3.Dot(route+lift*(4*bend*(1-2*journey)),up),
                    Vector3.Dot(route,right));
                Mist(head,.54f*scale,.34f*scale,tilt,deep,.53f*dissolve,3,life);
                Mist(head,.36f*scale,.145f*scale,tilt,pearl,1.16f*dissolve,1,life);
                for (int j=0;j<5;j++)
                {
                    float x = reach-(j+1)*.057f;
                    if (x <= 0 || x >= 1) continue;
                    float spread = Mathf.Sin(j*2.37f+x*3.9f);
                    var location = spring+route*x+lift*((bend+spread*.111f*scale)*Arc(x));
                    float d = scale*(.025f+.014f*Mathf.Cos(j*3f));
                    Mist(location,1.8f*d,d,tilt,pearl,dissolve*.91f,3,life);
                }
            }

            if (time >= 0)
            {
                // 치유 직후 바로 돌진하는 동료에게는 몸이 앞으로 쏠리기 전에 수신 잔광을 걷는다.
                if (receiver && receiver.Playing) settling = true;
                float settle = settling ? Ease(16f,7f,time) : 1f;
                float hit = Ease(0,4,time)*Ease(27,6,time)*settle;
                Mist(shore,1.07f*scale,.87f*scale,0,deep,hit*.63f,3,life);
                Mist(shore,.45f*scale,.37f*scale,0,pearl,hit*.48f,3,life);
                for (int j=0;j<3;j++)
                {
                    float p = Mathf.Clamp01((time-j*2.8f)/28f);
                    float t = Ease(0,.98f,p);
                    float lift = .56f*t-.29f;
                    float shift = Mathf.Sin(j*2.54f+t*4f)*.11f;
                    float angle = (j%2==0 ? 1 : -1) * (.4f-.51f*t);
                    var axis = right*Mathf.Cos(angle)+up*Mathf.Sin(angle);
                    var binormal = Vector3.Cross(front,axis);
                    var pnt = shore + scale*(up*lift+right*shift-front*.09f);
                    float gain = Mathf.Sin(p*Mathf.PI)*settle;
                    Sheet(pnt,axis,binormal,(.66f+.25f*gain)*scale,.33f*scale,
                        j==1 ? pearl : foam,.85f*gain,2,0,t+j*.25f,-.214f);
                }
                for (int j=0;j<9;j++)
                {
                    float p = Mathf.Clamp01((time-j*.74f)/(20f+j));
                    float t = 1-(1-p)*(1-p);
                    float a = j*2.39f;
                    float radius = (.17f+.16f*t)*Mathf.Sin(a+.52f*t);
                    var pnt = shore+scale*(right*radius+up*(-.29f+t*(.56f+.22f*Mathf.Cos(a)))-front*.14f);
                    float width = scale*(.025f+.012f*Mathf.Cos(a));
                    Mist(pnt,width*1.57f,width,1.32f-.3f*Mathf.Sin(a),pearl,.93f*settle*Mathf.Sin(p*Mathf.PI),1,life);
                }
            }

            if (count==0) return;
            var rp = new RenderParams(art) { camera=camera, receiveShadows=false,
                shadowCastingMode=ShadowCastingMode.Off, lightProbeUsage=LightProbeUsage.Off, matProps=values };
            if (SystemInfo.supportsInstancing && art.enableInstancing)
            {
                values.SetVectorArray(Tint,colors);
                values.SetVectorArray(Pulse,changes);
                Graphics.RenderMeshInstanced(rp,quad,0,poses,count);
            }
            else
            {
                for (int i=0;i<count;i++)
                {
                    values.SetVector(Tint,colors[i]);
                    values.SetVector(Pulse,changes[i]);
                    Graphics.RenderMesh(rp,quad,0,poses[i]);
                }
            }
        }
    }
}
