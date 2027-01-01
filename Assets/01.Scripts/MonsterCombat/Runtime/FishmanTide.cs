using UnityEngine;
using UnityEngine.Rendering;

namespace OZGL4.Monsters
{
    // 지팡이의 보석과 아군의 흉곽 좌표를 받아 치유 동작의 시간 안에서만 그린다.
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(220)]
    public sealed class FishmanTide : MonoBehaviour
    {
        // 다음 순번의 동료도 80에서 자체 보정을 마친 뒤에야 같은 프레임의 가슴 위치가 확정된다.
        int queued = -1;
        float clock, size;
        Transform heart, facing, staff;
        internal static Vector3 Jewel(Transform rod) => rod.TransformPoint(0, .462f, -.009f);
        FishmanHands hand;
        Camera eye;
        Material art;
        FishmanMotion receiver;
        bool settling;

        internal void Schedule(Material material, Camera camera, float time, FishmanHands hands, Transform rod,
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
            staff = rod;
            receiver = recipient;
            heart = target;
            facing = look;
        }

        void LateUpdate()
        {
            if (queued == Time.frameCount && heart && facing && heart.gameObject.activeInHierarchy)
                Draw(art, eye, clock, staff ? Jewel(staff) : hand.SendPoint, heart.position, facing.forward, size);
        }

        void OnDisable()
        {
            queued = -1;
            heart = facing = staff = null;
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
        readonly Matrix4x4[] poses = new Matrix4x4[40];
        readonly Vector4[] colors = new Vector4[40];
        readonly Vector4[] changes = new Vector4[40];
        Vector3 origin, right, up, front, lastSource;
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

        void Draw(Material art, Camera camera, float time, Vector3 jewel, Vector3 heart,
            Vector3 facing, float scale)
        {
            if (!quad) quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            if (!quad || !camera || !art) return;
            const float release = -19;
            if (time < -76 || time >= 38)
            {
                previous = float.PositiveInfinity;
                return;
            }
            var view = camera.transform;
            up = view.up;
            right = view.right;
            front = view.forward;
            count = 0;
            // 지팡이가 내려와도 이미 떠난 물은 발사 지점에서 이어진다.
            if (time < release || time < previous) origin = jewel;
            else if (previous < release)
                origin = Vector3.Lerp(lastSource, jewel, Mathf.InverseLerp(previous, time, release));
            lastSource = jewel;
            previous = time;
            var shore = heart + scale * (facing * .14f - Vector3.up * .045f - front * .31f);
            var spring = origin - front * (.085f * scale);
            var route = shore - spring;
            float life = (time + 76) / 114f;
            var deep = new Vector3(.04f, .30f, .255f);
            var pearl = new Vector3(.86f, 1.46f, 1.07f);
            var foam = new Vector3(.24f, .93f, .639f);
            var sun = new Vector3(1.35f, 1.15f, .595f);
            var socket = jewel - .112f * scale * front;
            float draw = Ease(-76, -32, time) * Ease(1, -18, time);
            if (draw > 0)
            {
                // 안개와 물방울은 장식의 바깥에서 안으로 모이고, 떠나는 한순간에만 금빛이 비친다.
                float charge = Ease(-71, -21, time);
                float glint = Ease(-33, -19, time) * Ease(-9, -18, time);
                float spin = (time + 76) * .074f;
                Mist(socket, .83f*scale, .73f*scale, 0, deep, .79f*draw, 3, life);
                Mist(socket, .33f*scale, .31f*scale, spin, foam, .84f*draw, 3, life);
                Mist(socket, .142f*scale, .127f*scale, spin, pearl, 1.16f*draw, 3, life);
                Mist(socket, (.51f+.39f*glint)*scale, .041f*scale, .18f, sun, 1.3f*glint, 3, life);
                for (int j=0; j<3; j++)
                {
                    float a = spin + j * 2.19f;
                    float r = scale * (.24f - .137f*charge + j*.026f);
                    var p = socket + right * (Mathf.Cos(a)*r) + up * (Mathf.Sin(a)*r*.52f);
                    Mist(p, (.43f-.061f*j)*scale, .15f*scale, a+1.58f, foam, .96f*draw, 2, life+.23f*j);
                }
                for (int j=0; j<9; j++)
                {
                    float t = Mathf.Clamp01((time+75-j*2.5f)/(51-j*1.85f));
                    float a = j*2.39f + t*2.36f;
                    float r = scale * (.11f + .36f*(1-t));
                    var p = socket + right * (Mathf.Cos(a)*r) + up * (Mathf.Sin(a)*r*.61f - .25f*(1-t)*scale);
                    float d = scale * (.032f + .015f*(j%3));
                    Mist(p, d*1.75f, d, a+1.58f, j%4==0 ? sun : pearl, 1.07f*Arc(t), 3, life);
                }
            }
            if (time >= release && time < 8 && route.sqrMagnitude > .02f)
            {
                float p = Mathf.Clamp01((time-release)/-release);
                float journey = p * (.57f + .43f*p);
                float reach = journey + Mathf.Max(0,time)*.083f;
                float dissolve = Ease(8, 0, time);
                var line = route.normalized;
                var lift = Vector3.Cross(front, line).normalized;
                if (Vector3.Dot(lift,up) < 0) lift = -lift;
                float span = route.magnitude;
                float size = Mathf.Min(1.07f*scale, span*.60f);
                float bend = .232f * size;
                // 굵은 물길과 좁게 갈라진 한 가닥을 같은 포물선의 머리에 맞춘다.
                var mid = spring + route*.5f;
                Sheet(mid,line,lift,span,size,foam,.98f*dissolve,0,reach,life,bend/size);
                Sheet(mid,line,lift,span,size*.73f,pearl,.72f*dissolve,0,reach,life+.42f,(bend-.081f*size)/(size*.73f));
                var head = spring + route*journey + lift*(bend*Arc(journey));
                var tangent = route + lift*(4*bend*(1-2*journey));
                float tilt = Mathf.Atan2(Vector3.Dot(tangent, up), Vector3.Dot(tangent, right));
                Mist(head,.77f*scale,.51f*scale,tilt,deep,.63f*dissolve,3,life);
                Mist(head,.38f*scale,.167f*scale,tilt,pearl,1.35f*dissolve,1,life);
                Mist(head,.155f*scale,.118f*scale,tilt,pearl,1.17f*dissolve,3,life);
                for (int j=0; j<10; j++)
                {
                    float x = reach - (j+1)*.052f;
                    if (x <= 0 || x >= 1) continue;
                    float spray = Mathf.Sin(j*2.37f + x*4.1f);
                    var pos = spring + route*x + lift*((bend + spray*.151f*scale)*Arc(x));
                    float d = scale*(.041f + .016f*Mathf.Cos(j*3f));
                    Mist(pos, 1.95f*d, d, tilt, j==4 ? sun : pearl, dissolve*1.08f, 3, life);
                }
            }
            if (time >= 0)
            {
                if (receiver && receiver.Playing) settling = true;
                // 곧장 공격할 동료에게 잔광이 꼬리처럼 따라붙지 않게 한다.
                float settle = settling ? Ease(18, 7, time) : 1;
                float hit = Ease(-1, 3, time) * Ease(28, 6, time) * settle;
                Mist(shore,1.33f*scale,1.09f*scale,0,deep,hit*.77f,3,life);
                Mist(shore,.58f*scale,.47f*scale,0,pearl,hit*.65f,3,life);
                for (int j=0; j<3; j++)
                {
                    float p = Mathf.Clamp01((time-j*2.2f)/26f);
                    float t = 1-(1-p)*(1-p);
                    float rise = .68f*t-.41f;
                    float shift = Mathf.Sin(j*2.54f+t*4)*.115f;
                    float angle = (j%2==0 ? 1 : -1) * (.36f-.55f*t);
                    var axis = right*Mathf.Cos(angle)+up*Mathf.Sin(angle);
                    var pt = shore + scale * (up*rise + right*shift - front*.13f);
                    float gain = Mathf.Sin(p*Mathf.PI)*settle;
                    Sheet(pt,axis,Vector3.Cross(front,axis),(.82f+.4f*gain)*scale,.51f*scale,
                        j==1 ? pearl : foam,1.17f*gain,2,0,t+j*.25f,-.225f);
                }
                for (int j=0; j<12; j++)
                {
                    float p = Mathf.Clamp01((time-j*.65f)/(19f+.88f*j));
                    float t = 1-(1-p)*(1-p);
                    float a = j*2.39f;
                    float radius = (.215f+.21f*t)*Mathf.Sin(a+.92f*t);
                    var pt = shore+scale*(right*radius + up*(-.41f+t*(.84f+.23f*Mathf.Cos(a))) - front*.16f);
                    float d = scale * (.046f+.015f*Mathf.Cos(a));
                    Mist(pt,d*1.72f,d,1.32f-.3f*Mathf.Sin(a),j%4==0 ? sun : pearl,
                        1.21f*settle*Mathf.Sin(p*Mathf.PI),3,life);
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
