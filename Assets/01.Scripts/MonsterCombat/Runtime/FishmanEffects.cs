using UnityEngine;
using UnityEngine.Rendering;
using Move = OZGL4.Monsters.EncounterSet.Move;

namespace OZGL4.Monsters
{
    // 같은 메시와 재질의 물보라, 흙먼지와 잔상은 한 묶음으로 그린다.
    internal sealed class FishmanEffects
    {
        // 같은 개체의 잔상과 파편은 공격 시계만 읽고 한 번에 그린다.
        // 풀에 반환할 이펙트 오브젝트나 별도 코루틴이 없어 공격 중단 즉시 함께 사라진다.
        Spray spray;
        internal void ResetSpray() => spray?.Reset();
        internal Spray BeginSpray(Camera lens)
        {
            spray ??= new Spray();
            spray.Begin(lens);
            return spray;
        }

        internal sealed class Spray
        {
            static readonly int LightId = Shader.PropertyToID("_WakeLight");
            static readonly int ShapeId = Shader.PropertyToID("_WakeShape");
            const int Capacity = 48;
            const int Edge = 0, Wash = 1, Drop = 2, Flake = 3, Mist = 4, Glint = 5;
            readonly MaterialPropertyBlock batch = new();
            readonly Matrix4x4[] poses = new Matrix4x4[Capacity];
            readonly Vector4[] tints = new Vector4[Capacity], shapes = new Vector4[Capacity];
            static readonly Vector3 Ivory = new(1.71f, 1.45f, .88f);
            static readonly Vector3 Brass = new(1.21f, .64f, .26f);
            static readonly Vector3 Pearl = new(1.16f, 1.62f, 1.77f);
            static readonly Vector3 Foam = new(.46f, 1.01f, 1.10f);
            static readonly Vector3 Silver = new(.83f, 1.08f, 1.31f);
            static readonly Vector3 Flint = new(.31f, .24f, .16f);
            static readonly Vector3 Clay = new(.77f, .53f, .28f);
            Camera lens;
            Vector3 right, up, forward;
            int count;

            public void Begin(Camera camera)
            {
                lens = camera;
                var look = camera.transform;
                right = look.right;
                up = look.up;
                forward = look.forward;
                count = 0;
            }

            public void Flush(Material surface)
            {
                if (count == 0) return;
                if (!quad) quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                if (!quad) return;
                var rp = new RenderParams(surface)
                {
                    camera = lens, shadowCastingMode = ShadowCastingMode.Off,
                    lightProbeUsage = LightProbeUsage.Off, receiveShadows = false, matProps = batch
                };
                if (surface.enableInstancing && SystemInfo.supportsInstancing)
                {
                    batch.SetVectorArray(LightId, tints);
                    batch.SetVectorArray(ShapeId, shapes);
                    Graphics.RenderMeshInstanced(rp, quad, 0, poses, count);
                }
                else
                {
                    for (int i = 0; i < count; ++i)
                    {
                        batch.SetVector(LightId, tints[i]);
                        batch.SetVector(ShapeId, shapes[i]);
                        Graphics.RenderMesh(rp, quad, 0, poses[i]);
                    }
                }
            }

            void Put(int form, Vector3 p, Vector3 dir, float length, float width, Vector3 tint,
                float gain, float age, float curve, float seed)
            {
                if (count >= Capacity || gain < .005f || length < .001f || width < .001f) return;
                var across = Vector3.Cross(forward, dir);
                if (across.sqrMagnitude < .00001f) return;
                var turn = Quaternion.LookRotation(Vector3.Cross(dir, across), across);
                poses[count] = Matrix4x4.TRS(p, turn, new Vector3(length, width, 1));
                tints[count] = new Vector4(tint.x, tint.y, tint.z, gain);
                shapes[count++] = new Vector4(form, age, curve, seed);
            }

            void Strip(int form, Vector3 from, Vector3 to, float width, Vector3 tint,
                float gain, float age, float curve, float seed)
            {
                var segment = to - from;
                float length = segment.magnitude;
                if (length < .005f) return;
                var axis = segment / length;
                float angle = Vector3.Cross(axis, forward).magnitude;
                Put(form, (from+to)*.5f, axis, length, width, tint,
                    gain*Mathf.SmoothStep(0,1,angle*3.2f), age, curve, seed);
            }

            void Fleck(int form, Vector3 p, Vector3 axis, float length, float width, Vector3 tint,
                float gain, float age, float seed = 0)
            {
                var screen = Vector3.ProjectOnPlane(axis, forward);
                Put(form, p, screen.sqrMagnitude > .00001f ? screen.normalized : right,
                    length, width, tint, gain, age, 0, seed);
            }

            // 황동 날을 따라 가느다란 빛이 모였다가 창끝을 지나면서 갈라진다.
            internal void Land(Vector3 point, float t, float width, float seed)
            {
                float a = FishmanMotion.Beat(t, -.1f, .16f, 1f);
                var center = point + up * width * (.10f + .34f * t);
                Fleck(Mist, center, right, width * (1 + t), width * (.41f + .52f * t),
                    Vector3.Lerp(Flint, Clay, .42f), a * .52f, t, seed);
            }

            // 빛의 중심은 손목이 아니라 실제 방패 테두리를 따라간다.
            internal void Buckler(Vector3 center, Vector3 facing, float radius, float frame, bool hit)
            {
                float t = hit ? frame / 12f : Mathf.InverseLerp(5, 26, frame);
                if (radius <= 0 || t < 0 || t >= 1) return;
                var normal = (facing - .62f * forward).normalized;
                var side = Vector3.Cross(Vector3.up, normal).normalized;
                if (Vector3.Dot(side, right) * Vector3.Dot(facing, right) < 0) side = -side;
                var basePoint = center + radius * (.18f * facing - .48f * forward);
                float crest = hit ? 1 - t : FishmanMotion.Beat(t, 0, .43f, 1);
                float light = hit ? 1.21f : .86f;
                int segments = hit ? 10 : 8;
                float sweep = Mathf.SmoothStep(-1.1f, 1.26f, t);
                float reach = hit ? 1 + .38f * t : .97f;
                float start = hit ? -1.82f : sweep - 1.05f;
                float step = (hit ? 3.52f : 1.56f) / segments;
                Vector3 Arc(float a) => basePoint + (up * Mathf.Sin(a) + side * Mathf.Cos(a)) * (radius * reach);
                var end = Arc(start);
                for (int i = 0; i < segments; i++)
                {
                    var next = Arc(start + step * (i + 1));
                    float k = (i + .5f) / segments;
                    float power = crest * light * Mathf.Sin(k * Mathf.PI);
                    var delta = (next - end) * .29f;
                    Strip(Edge, end - delta, next + delta, radius * (hit ? .32f : .21f),
                        Vector3.Lerp(Brass, Ivory, k), power, t, .06f, .3f);
                    end = next;
                }
                var point = hit ? basePoint + radius * (.69f * side + .29f * up) : Arc(sweep);
                Fleck(Glint, point, up - .42f * right, radius * (hit ? 2.8f : 1.16f),
                    .82f * radius, Ivory, crest * light, t);
                Fleck(Wash, point, right, 2.1f * radius, 1.15f * radius, Brass, crest * .53f, t);
                if (!hit) return;
                for (int i = 0; i < 7; i++)
                {
                    float a = -.39f + i * .38f;
                    var axis = up * Mathf.Sin(a) + side * Mathf.Cos(a);
                    float speed = 1.41f + .39f * (i * 3 % 5);
                    var now = point + radius * (axis * (speed * t + .11f) - up * (t * t * .97f));
                    Fleck(Flake, now, axis - up * t, (.72f - .49f * t) * radius,
                        .10f * radius, i % 2 == 0 ? Ivory : Brass, crest, t, i * .11f);
                }
            }

            internal void Slipstream(Vector3 ground, Quaternion facing, float frame, float size, bool escape = false)
            {
                if (frame < 4 || frame > 29) return;
                var side = facing * Vector3.right;
                var back = facing * Vector3.back;
                for (int i = 0; i < 2; i++)
                {
                    float t = Mathf.InverseLerp(4 + i * 3, 25 + i * 4, frame);
                    float reveal = FishmanMotion.Beat(t, 0, .43f, 1);
                    float k = i == 0 ? 1 : -1;
                    var axis = (back + side * k * .58f).normalized;
                    var ankle = ground + size * (side * (.19f * k) + up * (.09f + .24f * t) - forward * .072f);
                    if (escape) ankle += size * (up * (.12f + .23f * t) + back * (.20f * t));
                    var end = ankle + axis * size * (.35f + .5f * t);
                    var begin = ankle - axis * size * (.54f - .34f * t);
                    Strip(Edge, begin, end, size * .19f, Pearl, reveal * .89f, t, k * .52f, i * .3f);
                    Strip(Wash, begin, end, size * .42f, Foam, reveal * .42f, t, k * .41f, i * .4f);
                    // 부드러운 물결이 뒷발로 모였다가 실제로 피할 때 더 길게 풀린다.
                    var lip = ankle + size * (side * (.16f * k) + up * (.23f + .29f * t));
                    var trail = lip - size * (axis * (escape ? .79f : .51f) + up * (.38f - .2f * t));
                    Strip(Edge, trail, lip, size * .13f, Foam, reveal * .8f, t, -.48f * k, i * .38f);
                    Fleck(Glint, lip, axis, .26f * size, .13f * size, Pearl, reveal * .76f, t);
                    for (int j = 0; j < 4; j++)
                    {
                        float lag = Mathf.Clamp01(t * 1.29f - j * .13f);
                        var point = ankle + axis * size * (lag * .79f - .14f)
                            + size * (up * (.26f + .127f * (j % 3)) * Mathf.Sin(lag * Mathf.PI) + side * ((j - 2) * .074f));
                        Fleck(Drop, point, axis + up * (1 - 2 * lag), size * .122f, size * .066f,
                            j % 2 == 0 ? Foam : Pearl, reveal * .85f, lag, j * .21f);
                    }
                }
            }

            internal void Thrust(Vector3 point, Vector3 axis, float time, float size, bool guard, bool heavy)
            {
                float t = Mathf.InverseLerp(-11, 5, time);
                float drive = FishmanMotion.Beat(time,-11,-1,5);
                if (drive <= 0) return;
                var normal = Vector3.ProjectOnPlane(Vector3.up, axis).normalized;
                var head = point - (.32f*(1-t)+.04f)*size*axis;
                float length = (.38f+1.01f*t)*size*(guard?.86f:1);
                var edge = head+.066f*size*normal;
                var lip = head-(.102f*axis+.064f*normal)*size;
                float strength = heavy ? 1.12f : .88f;
                Strip(Edge, edge-length*axis, edge, .17f*size, Ivory, drive*strength, t, .29f, .23f);
                Strip(Edge, lip-.76f*length*axis, lip, .14f*size, Brass, drive*.83f, t, -.32f, .72f);
                Strip(Wash, head-length*1.16f*axis, head, .39f*size, Ivory, drive*.34f, t, .08f, .34f);
                Fleck(Glint, edge-.034f*normal*size, axis, .47f*size, .21f*size, Ivory, .82f*drive, t);
            }

            // 투사체의 실제 포물선에서 짧은 구간만 뽑아 잔상을 만든다.
            internal void Cast(Vector3 start, Vector3 delta, float hump, Vector3 axis, float fraction,
                float size, bool spear)
            {
                float flight = fraction*(.88f+.12f*fraction);
                float fade = Mathf.SmoothStep(0,1,fraction*6f)*(1-Mathf.SmoothStep(0,1,(fraction-.88f)/.12f));
                if (fade < .001f) return;
                float distance = Mathf.Max(.1f,delta.magnitude);
                float step = (spear ? 1.9f : 1.02f)*size/distance;
                Vector3 Path(float back)
                {
                    float u = Mathf.Max(0, flight-step*back);
                    return start+delta*u+Vector3.up*(4*u*(1-u)*hump);
                }
                var normal = Vector3.ProjectOnPlane(Vector3.up, axis).normalized;
                var lip = Path(.095f);
                var tail = Path(1f);
                if (spear)
                {
                    // 창끝은 한 번만 번쩍인다. 양쪽 물살은 자루 뒤쪽에서 흩어진다.
                    var a = lip+.067f*size*normal;
                    var b = lip-(.10f*axis+.073f*normal)*size;
                    Strip(Wash, tail+.14f*size*normal, a, .36f*size, Foam, .92f*fade, flight, .22f, .06f);
                    Strip(Edge, Path(.82f)-.086f*size*normal, b, .18f*size, Pearl, .86f*fade, flight, -.25f, .4f);
                    Strip(Edge, Path(.66f)+.11f*size*normal, a, .105f*size, Silver, .87f*fade, flight, -.24f, .7f);
                    Fleck(Glint, Path(.035f), axis, .59f*size, .26f*size, Pearl, .75f*fade, flight);
                    for (int i=0; i<5; ++i)
                    {
                        float s = (i+.35f)/5f;
                        float side = (i&1)==0 ? 1 : -1;
                        var dew = Path(.42f+s*.64f)+normal*(side*(.11f+s*.072f)*size);
                        Fleck(Drop, dew, axis, (.085f-.04f*s)*size, .032f*size, Pearl,
                            .74f*fade*Mathf.Clamp01((flight-step*s)*7), flight);
                    }
                }
                else
                {
                    // 물에 젖은 흙가루가 돌의 궤도에서 조금씩 아래로 떨어진다.
                    Strip(Wash, tail, lip, .31f*size, Clay, .51f*fade, flight, -.09f, .27f);
                    Strip(Edge, Path(.74f)+.055f*normal*size, lip+.047f*normal*size, .15f*size,
                        Ivory, .46f*fade, flight, .27f, .54f);
                    for (int i=0; i<6; ++i)
                    {
                        float s = i/6f;
                        float drag = s*.68f+.28f;
                        float offset = .052f*Mathf.Sin(i*7.8f+.95f+flight*2.7f)-s*s*.15f;
                        var dust = Path(drag)+normal*(offset*size);
                        float opacity = (.94f-.48f*s)*fade*Mathf.Clamp01((flight-step*drag)*8);
                        if ((i&1)==0)
                            Fleck(Mist, dust,axis,.39f*size,.24f*size,Clay,opacity*.53f,flight,s);
                        Fleck(Flake, dust,axis,.066f*size,.043f*size,i%3==0?Clay:Flint,opacity,flight,s);
                    }
                }
            }

            // 돌진이 아닌 동작에는 이 배열이 필요 없다. 물방울은 가시 끝에서 떨어진 뒤 지면을 기준으로 움직인다.
            const int BeadCount = 18;
            struct Bead
            {
                public Vector3 origin, speed;
                public float born;
            }
            Bead[] beads;
            int active;
            internal void Reset()
            {
                active = 0;
                incoming = Vector3.zero;
                lens = null;
            }

            internal void Rush(Vector3 center, Vector3 heading, float pitch, float time, float size)
            {
                if (time < -29 || time > 7) return;
                float drive = FishmanMotion.Beat(time,-29,-10,1);
                var side = Vector3.Cross(Vector3.up,heading).normalized;
                if (drive > .01f)
                {
                    // 구르는 등판의 곡률을 따라 짧은 두 조각이 지나간다.
                    for (int i=0; i<2; ++i)
                    {
                        float phase = pitch + (i == 0 ? .87f : 4.04f);
                        var normal = Vector3.up*Mathf.Cos(phase)+heading*Mathf.Sin(phase);
                        var tangent = heading*Mathf.Cos(phase)-Vector3.up*Mathf.Sin(phase);
                        float air = Mathf.SmoothStep(0,1,(normal.y+.83f)*1.24f);
                        var p = center+size*(normal*(i==0?.566f:.538f) + side*(i==0?.238f:-.193f));
                        float curve = Mathf.Sign(Vector3.Dot(Vector3.Cross(forward,tangent),normal));
                        var a = p-size*.322f*tangent;
                        var b = p+size*.245f*tangent;
                        Strip(Wash,a,b,.238f*size,Silver,drive*air*.52f,drive,curve*.55f,i*.66f);
                        Strip(Edge,a+.09f*size*tangent,b,.158f*size,Pearl,drive*air*.36f,drive,curve*.60f,i*.78f);
                    }
                }
                beads ??= new Bead[BeadCount];
                for (int i=0; i<BeadCount; ++i)
                {
                    float seed = Mathf.Repeat(.618034f*i+.22f,1);
                    float birth = -27f + 1.28f*i + seed;
                    float life = 8.5f+seed*5.4f;
                    if (time < birth || time >= birth+life+3.1f) continue;
                    ref var bead = ref beads[i];
                    if ((active & (1<<i)) == 0)
                    {
                        // 배속을 바꾸거나 효과를 다시 켜도 이미 지난 물방울은 새로 만들지 않는다.
                        if (time > birth+3.1f) continue;
                        float phase = -.22f-.88f*seed;
                        var normal = Vector3.up*Mathf.Cos(phase)+heading*Mathf.Sin(phase);
                        float sideStep = Mathf.Sin(i*2.73f+.4f);
                        bead.origin = center+size*(normal*(.48f+seed*.10f)+side*(.35f*sideStep));
                        bead.speed = size*(heading*(.011f+.025f*seed)+Vector3.up*(.019f+.031f*seed)+side*(.026f*sideStep));
                        bead.born = time;
                        active |= 1<<i;
                    }
                    float age = time-bead.born;
                    float f = age / life;
                    if (f >= 1) continue;
                    var gravity = Vector3.up*(.0044f*age*size);
                    var pos = bead.origin+age*(bead.speed-gravity);
                    float r = (.03f+.026f*seed)*(1-.42f*f)*size;
                    float fade = FishmanMotion.Beat(f,-.025f,.22f,1f);
                    Fleck(Drop,pos,bead.speed-2*gravity,r*1.39f,r,Silver,fade*.87f,f,seed);
                }
            }

            // 가시를 펼칠 때 물방울이 바깥으로 빠져나간다. 반격을 한 번 소모할 때만 두 번째로 튄다.
            internal void Spines(Vector3 center, Vector3 heading, float tick, float size, bool counter)
            {
                float life = counter ? 16f : 27f;
                var lateral = Vector3.Cross(Vector3.up,heading).normalized;
                for (int i=0; i<16; ++i)
                {
                    float seed = Mathf.Repeat(.618034f*i+.37f,1);
                    float age = (tick - (counter?0:seed*7f)) / (life*(1f-seed*.36f));
                    if (age < 0 || age >= 1) continue;
                    float phi = i*2.39996f;
                    float y = .84f-1.37f*i/15f;
                    float xz = Mathf.Sqrt(1-y*y);
                    var normal = heading*(xz*Mathf.Cos(phi))+lateral*(xz*Mathf.Sin(phi))+Vector3.up*y;
                    var root = center+size*(normal*(.42f+seed*.085f)+heading*.053f);
                    float travel = (1-(1-age)*(1-age))*(counter?.46f:.34f);
                    var edge = root+size*(normal*travel+Vector3.up*(.12f*age-.31f*age*age));
                    float fade = FishmanMotion.Beat(age,-.05f,.21f,1f);
                    if (i%2==0 && age<.48f)
                        Strip(Edge,root,edge,.09f*size,counter?Ivory:Silver,.85f*fade*(1-age/.48f),age,.16f,seed);
                    float r = (.027f+seed*.023f)*size;
                    Fleck(Drop,edge,normal-Vector3.up*age,r*(1.7f-age*.68f),r,Silver,fade*.92f,age,seed);
                }
            }

            // 접촉점을 한 번만 잡아 반동으로 밀려난 방패나 회수하는 무기를 따라가지 않게 한다.
            Vector3 strike, incoming;
            internal void Impact(Move style, Vector3 center, Vector3 axis, float tick, float size, bool guard, bool heavy)
            {
                if (tick < 0 || tick > 25) return;
                if (tick == 0)
                {
                    strike = center;
                    incoming = axis.normalized;
                }
                if (incoming.sqrMagnitude < .5f) return;
                bool rock = style == Move.Stone, roll = style == Move.Spike, lance = style == Move.Spear;
                var tint = roll ? new Vector3(.41f,.63f,.77f) : lance ? Foam : rock ? Clay : Brass;
                var gleam = guard ? Pearl : roll ? Silver : lance ? Pearl : Ivory;
                var side = Vector3.Cross(Vector3.up,incoming).normalized;
                var lift = Vector3.Cross(incoming,side);
                var basePoint = strike - size*(guard?.018f:.022f)*incoming;
                size *= (roll?1.06f:rock?.79f:heavy?1.11f:1f)*(guard?.87f:1);
                float flash = 1 - Mathf.SmoothStep(0,1,tick/(roll?8:6));
                float t = tick/21;
                float push = 1-(1-t)*(1-t);
                var rebound = guard ? (-.47f*incoming+.84f*lift).normalized : -incoming;
                var muzzle = basePoint+rebound*size*(.05f+.19f*push);
                // 피격 신호 위에 밝은 원이 겹치지 않게 입사축으로만 빛을 좁힌다.
                var shine = guard ? lift+.33f*rebound : incoming;
                Fleck(Glint,basePoint,shine,(guard?.76f:roll?.96f:1.08f)*size,.41f*size,
                    gleam,(guard?.63f:.76f)*flash,t);
                if (!roll && !rock)
                {
                    float reach = size*(lance?1.12f:.91f);
                    Strip(Edge,basePoint-incoming*reach,basePoint,.21f*size,
                        gleam,.92f*flash,t,.12f,.15f);
                }
                for (int i=0; i<3; ++i)
                {
                    float f = (i+1)/3f;
                    float veil = FishmanMotion.Beat(tick,-2f,4+i*.8f,14+i*4);
                    if (veil<=0) continue;
                    var drift = rebound*(.22f+f*.25f)+side*(i-1)*.52f+lift*(.38f-.41f*i);
                    var p = muzzle+size*push*drift;
                    Fleck(Mist,p,drift,(.34f+push*.82f)*size,(.27f+push*.47f)*size,
                        rock ? (i==1?Clay:Flint) : tint,veil*(rock?.69f:roll?.23f:.21f),t,f);
                }
                // 투창은 좁고 길게, 박치기는 낮고 넓게, 돌은 조각마다 다른 무게로 흩어진다.
                int pieces = rock ? 8 : roll ? 18 : heavy ? 12 : 9;
                for (int i=0; i<pieces; ++i)
                {
                    float seed = Mathf.Repeat((i+1)*.618034f+(heavy?.12f:.43f),1f);
                    float age = (tick - (i%3)*.82f) / (12f+(rock?12:9)*seed);
                    if (age<0 || age>=1) continue;
                    float angle = i*2.39996f+(heavy?.7f:.2f);
                    var radial = side*Mathf.Cos(angle)+lift*Mathf.Sin(angle);
                    float cone = (lance?.47f:roll?1.03f:.74f)*(.58f+.67f*seed);
                    var dir = (radial*cone+rebound*(.35f+.59f*(1-seed))).normalized;
                    float reach = (roll?.8f:lance?.96f:rock?.85f:.67f)*(.57f+.52f*Mathf.Repeat(i*.38f,1));
                    float travel = (1-(1-age)*(1-age))*reach;
                    var fall = Vector3.up*(age*age*(rock?.84f:.48f));
                    var p = basePoint+size*(dir*(.038f+travel)-fall);
                    var v = dir*(1-age)-Vector3.up*(age*(rock?1.06f:.69f));
                    float fade = FishmanMotion.Beat(age,-.03f,.19f,1);
                    if (i%3!=1 && !rock && age<.62f)
                    {
                        var start = basePoint+size*(dir*Mathf.Max(0,travel*(.16f+age*1.15f))-.54f*fall);
                        Strip(roll||lance ? Wash : Edge,start,p,size*(roll?.18f:.12f),gleam,
                            (1-age/.62f)*fade*(roll?.64f:1f),age,(i%2==0?.3f:-.37f),seed);
                    }
                    float radius = size*((rock?.057f:.027f)+seed*(rock?.073f:.028f))*(1-.43f*age);
                    if (rock)
                    {
                        float spin = angle+age*(4.8f+seed*5.6f);
                        var tangent = right*Mathf.Cos(spin)+up*Mathf.Sin(spin);
                        Fleck(Flake,p,tangent,radius*1.11f,radius,i%3==0?Clay:Flint,fade,age,seed);
                    }
                    else
                        Fleck(Drop,p,v,radius*(2.22f-1.18f*age),radius,
                            i%3==1?tint:gleam,fade*.93f,age,seed);
                }
            }
        }

        // 던진 돌의 메시와 재질로 납작하게 깨진 조각을 그린다. 새 투척이 시작돼도
        // 이전 조각은 맞은 자리에서 두 번 튕긴 뒤 가라앉는다.
        internal sealed class StoneChips
        {
            const int PerHit = 7, Limit = PerHit * 3;
            struct Chip
            {
                public Vector3 point, velocity, dimensions, axis;
                public float age, life, spin, floor, yaw, landed;
                public Vector3 firstContact;
                public int bounces;
            }

            readonly Chip[] chips = new Chip[Limit];
            readonly Matrix4x4[] poses = new Matrix4x4[Limit];
            readonly Mesh stone;
            readonly Material surface;
            int next, serial;
            float remaining;
            internal bool Active => remaining > 0;
            readonly MaterialPropertyBlock fracture = new();
            static readonly int RockColor = Shader.PropertyToID("_BaseColor");

            internal StoneChips(Transform held)
            {
                var tool = held.GetComponentInChildren<MeshFilter>(true);
                if (!tool || !tool.TryGetComponent<MeshRenderer>(out var renderer)) return;
                stone = tool.sharedMesh;
                surface = renderer.sharedMaterial;
                if (surface && surface.HasProperty(RockColor))
                {
                    var tone = surface.GetColor(RockColor);
                    // 깨진 단면에 남는 밝은 돌가루. 원본 돌과 손의 재질은 그대로 둔다.
                    fracture.SetColor(RockColor, tone * new Color(1.35f, 1.29f, 1.19f, 1));
                }
            }

            internal void Break(Vector3 hit, Vector3 incoming, float size, bool guarded)
            {
                if (!stone || !surface || stone.bounds.size.sqrMagnitude < .00001f) return;
                var back = Vector3.ProjectOnPlane(-incoming, Vector3.up).normalized;
                if (back.sqrMagnitude < .01f) back = Vector3.forward;
                float phase = (serial++ % 9) * 37f;
                float width = Mathf.Clamp(size, .80f, 1.12f);
                for (int i = 0; i < PerHit; ++i)
                {
                    float seed = Mathf.Repeat(.23f + .618034f * i + .013f * phase, 1);
                    float angle = phase + i * 137.51f;
                    var radial = Quaternion.AngleAxis(angle, Vector3.up) * back;
                    var heading = (radial + back * (guarded ? .47f : .19f)).normalized;
                    float length = (i == 0 ? .139f : i <= 2 ? .111f : .059f + seed * .025f) * width;
                    var bounds = Vector3.Max(stone.bounds.size, Vector3.one * .001f);
                    chips[next] = new Chip
                    {
                        point = hit + .043f * radial,
                        velocity = heading * ((1.12f + 1.05f * seed) * width)
                                   + Vector3.up * (.3f + 2.7f * Mathf.Repeat(.73f * i + seed, 1)),
                        dimensions = new Vector3(length / bounds.x, length * (.42f + .22f * seed) / bounds.y,
                                                length * (.89f - .27f * seed) / bounds.z),
                        axis = Vector3.Cross(radial, Vector3.up),
                        yaw = angle + 51f * seed, spin = (i % 2 == 0 ? 1 : -1) * (520 + 510 * seed),
                        life = 1.54f + .47f * seed + (i < 3 ? .43f : 0)
                    };
                    remaining = Mathf.Max(remaining, chips[next].life);
                    next = (next + 1) % Limit;
                }
            }

            internal void Draw(ChaTierView ground, Camera lens, float step, FishmanEffects fx, Material wake)
            {
                if (!stone || !surface) return;
                int count = 0;
                var box = stone.bounds;
                remaining -= step;
                Spray puff = null;
                for (int i = 0; i < Limit; ++i)
                {
                    ref var x = ref chips[i];
                    if (x.age >= x.life) continue;
                    x.age += step;
                    if (x.age >= x.life) continue;
                    float radius = x.dimensions.y * box.extents.y;
                    // 고배속에서도 낙하와 첫 충돌을 건너뛰지 않는다.
                    for (float left = step; left > 0 && x.bounces < 3; left -= 1f / 90f)
                    {
                        float dt = Mathf.Min(1f / 90f, left);
                        x.point += x.velocity * dt - Vector3.up * (10.5f * dt * dt);
                        x.velocity.y -= 21f * dt;
                        x.floor = ground.GroundAt(x.point);
                        if (x.point.y > x.floor + radius || x.velocity.y > 0) continue;
                        x.point.y = x.floor + radius;
                        if (++x.bounces == 1)
                        {
                            x.landed = x.age;
                            x.firstContact = x.point;
                        }
                        x.velocity = new Vector3(.54f * x.velocity.x, -.31f * x.velocity.y, .54f * x.velocity.z);
                    }

                    if (lens && i % PerHit < 3 && x.bounces > 0 && x.age - x.landed < .16f)
                    {
                        puff ??= fx.BeginSpray(lens);
                        puff.Land(x.firstContact, (x.age - x.landed) / .16f, box.size.x * x.dimensions.x * 2.15f,
                            Mathf.Repeat(.43f * i, 1f));
                    }
                    float fade = Mathf.SmoothStep(0, 1, (x.life - x.age) / .46f);
                    float roll = x.bounces >= 3 ? 0 : 96f * Mathf.Sin(Mathf.Deg2Rad * x.spin * x.age)
                        * Mathf.SmoothStep(0, 1, (x.point.y - x.floor - radius) / .116f);
                    var turn = Quaternion.AngleAxis(roll, x.axis) * Quaternion.AngleAxis(x.yaw, Vector3.up);
                    var scale = x.dimensions * fade;
                    var center = x.point - Vector3.up * ((1 - fade) * radius);
                    poses[count++] = Matrix4x4.TRS(center - turn * Vector3.Scale(box.center, scale), turn, scale);
                }
                if (count == 0 || !lens) return;
                puff?.Flush(wake);
                var draw = new RenderParams(surface) { camera = lens, shadowCastingMode = ShadowCastingMode.On,
                    receiveShadows = true, lightProbeUsage = LightProbeUsage.BlendProbes, matProps = fracture };
                if (surface.enableInstancing && SystemInfo.supportsInstancing)
                    Graphics.RenderMeshInstanced(draw, stone, 0, poses, count);
                else
                    for (int i = 0; i < count; ++i) Graphics.RenderMesh(draw, stone, 0, poses[i]);
            }
        }


        static readonly int Radiance = Shader.PropertyToID("_Radiance");
        MaterialPropertyBlock filtered;
        Matrix4x4[] instances = System.Array.Empty<Matrix4x4>();

        // 원본 잔상의 분포는 남기고, 시전 거리와 투척 높이가 달라져도 발사체 앞에 뜨지 않게 한다.
        internal readonly struct Flight
        {
            readonly Vector3 start, delta;
            readonly float bend, front;
            readonly float thickness;
            readonly Move style;
            public Flight(Vector3 from, Vector3 to, float height, float progress, float streakSize, Move style)
            {
                this.style = style;
                start = from;
                thickness = streakSize;
                delta = to - from;
                bend = height * Vector3.ProjectOnPlane(delta, Vector3.up).magnitude;
                front = progress * (.88f + .12f * progress);
            }
            public bool Trace(ref Vector3 position, ref Vector3 size, ref Quaternion rotation, float travel, float since, float band, bool lit, bool detailed)
            {
                if (thickness <= 0) return true;
                bool water = style == Move.Drain;
                bool rock = style == Move.Stone;
                bool line = size.y > size.x * 3 && size.y < .85f;
                // 촉을 따라 실제 물살을 그릴 때는 구형 자루 뒤쪽의 흰 선을 이중으로 그리지 않는다.
                if (detailed && style == Move.Spear && line) return false;
                // 손에 묶인 먼지와 물안개는 두되 예전 궤적에 잔상이 따로 뜨지 않게 한다.
                // 물은 두 손 사이의 새 출발점을 기준으로 잔물결까지 옮긴다.
                if (travel < .001f && !line && !water)
                {
                    size *= thickness;
                    return true;
                }
                float u = Mathf.Min(travel, front);
                if (line && !water)
                {
                    // 발사와 동시에 실제 선두에서부터 자란다. 투창은 촉이 아니라 자루 뒤에 남는다.
                    float gap = rock ? .021f : .37f;
                    float span = rock ? .183f : .19f;
                    u = front - gap - span * band;
                    if (u <= 0) return false;
                }
                float lag = front - u;
                float length = water ? .32f : rock ? .34f : .54f;
                if (lag >= length) return false;
                float hold = Mathf.SmoothStep(1, 0, Mathf.InverseLerp(.09f, length, lag));
                var center = start + u * delta + Vector3.up * (4f * u * (1 - u) * bend);
                float drift = water ? .26f : line ? .055f : .31f;
                position = center + Vector3.ClampMagnitude(position - center, drift) * (line ? .22f : .52f);
                if (line && !water)
                {
                    var axis = delta + Vector3.up * (4f * bend * (1 - 2 * u));
                    rotation = Quaternion.FromToRotation(Vector3.up, axis);
                    float spread = rock ? 2.39f*(1 - .47f*band) : 1.68f;
                    size.x *= spread;
                    size.z *= spread;
                    size.y *= rock ? 1.00f + .37f * (1 - band) : 1.20f;
                    if (rock)
                    {
                        // 돌 가장자리는 짧게 모이고, 뒤로 갈수록 먼지만 남긴다.
                        float angle = band * 67f;
                        float radius = (.003f + .036f*band) * Mathf.Clamp01(front * 8f);
                        position += rotation * new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle)) * radius;
                    }
                    hold = Mathf.SmoothStep(0, 1, front * 9f) * (1 - .72f * band)
                         * Mathf.SmoothStep(1, 0, since / 4.5f);
                }
                if (water)
                {
                    // 불투명한 물줄기는 알갱이로 흩고 빛을 반사하는 가장자리는 남긴다.
                    if (lit)
                    {
                        float seed = Mathf.Sin(117f * band);
                        hold *= .22f + .25f * seed * seed;
                        position += (Vector3.right * seed + Vector3.up * Mathf.Cos(71f * band)) * (.021f + .19f * lag);
                    }
                    else hold *= 1.33f;
                    hold *= Mathf.SmoothStep(1, 0, since / 3.5f);
                }
                if (hold < .004f) return false;
                size *= thickness * hold;
                return true;
            }
        }

        internal void Draw(FishmanArt.Take take, float frame, Matrix4x4 localToWorld,
            Vector3 adjustment, bool impactOnly = false, Flight flight = default, bool waterShot = false, bool detailed = false)
        {
            foreach (var stroke in take.effects)
            {
                var parts = stroke.particles;
                if (instances.Length < parts.Length) instances = new Matrix4x4[parts.Length];
                int count = 0;
                bool lit = !stroke.material.HasProperty(Radiance);
                for (int k = 0; k < parts.Length; ++k)
                {
                    var part = parts[k];
                    if (impactOnly && !part.impact) continue;
                    float at = frame - part.start;
                    if (at < 0 || at >= part.frames.Length) continue;
                    int i = (int)at;
                    ref var a = ref part.frames[i];
                    ref var b = ref part.frames[Mathf.Min(i + 1, part.frames.Length - 1)];
                    float t = at - i;
                    var position = Vector3.Lerp(a.position, b.position, t);
                    float travel = Mathf.Lerp(a.travel, b.travel, t);
                    position += adjustment * travel;
                    var size = Vector3.Lerp(a.scale, b.scale, t);
                    if (waterShot && !part.impact)
                    {
                        // 물살의 외곽 파편은 지름을 줄인다. 물거품만 날아가면서 커지고 불투명한 조각은 작게 남는다.
                        float loose = take.release >= 0 ? Mathf.SmoothStep(0,1,Mathf.InverseLerp(take.release-4,take.release+4,frame)) : 0;
                        size *= lit ? Mathf.Lerp(.26f,.49f,loose) : Mathf.Lerp(.77f,1f,loose);
                    }
                    // 쌍타의 둘째 충격과 단타의 강약을 구분한다. 피격 신호는 그대로 유지한다.
                    if (part.impact && take.release < 0 && take.contact >= 0)
                    {
                        bool two = take.second > take.contact;
                        float accent = two ? (part.start >= take.second ? 1.41f : .98f) : 1.19f;
                        size *= Mathf.Lerp(accent, 1, Mathf.InverseLerp(0, 12f, at));
                    }
                    // 기존 피격 신호는 중심에 작게 남기고 재질에 따른 파편이 바깥을 채운다.
                    if (detailed && part.impact)
                        size *= lit ? .84f : .63f;
                    var rotation = Quaternion.Lerp(a.rotation, b.rotation, t);
                    if (!part.impact && !flight.Trace(ref position, ref size, ref rotation, travel, frame - take.contact,
                        (k + .5f) / parts.Length, lit, detailed)) continue;
                    instances[count++] = localToWorld * Matrix4x4.TRS(position, rotation, size);
                }
                Submit(stroke, count);
            }
        }

        // 방패를 닫거나 가시를 펼치는 시점에 기존 돌진용 흙먼지만 발치에서 짧게 흩는다.
        static Mesh quad;
        MaterialPropertyBlock dust;
        Vector3 contactPad;
        float lastAge;
        int lastTick = -2;

        // 한 번 밟은 흙은 다음 자세의 발에 붙어 끌려오지 않는다.
        internal void Silt(Material mask, Camera camera, float frame, Vector3 sole,
            Quaternion facing, float scale, float weight, bool home)
        {
            if (!camera || !mask || frame < 0 || frame >= 25 || scale <= 0f) return;
            if (!quad) quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            if (!quad) return;
            if (lastTick != Time.frameCount-1 || frame <= lastAge) contactPad = sole;
            lastAge = frame;
            lastTick = Time.frameCount;
            const int motes=6;
            if (instances.Length < motes) instances = new Matrix4x4[motes];
            int count = 0;
            var view = camera.transform.rotation;
            for (int i=0;i<motes;i++)
            {
                float u = Mathf.Clamp01((frame-.76f*i)/(19+1.2f*(i%3)));
                if (u <= 0 || u >= 1) continue;
                float sign = (i%2==0 ? -1 : 1);
                float yaw = sign*(32+39*(i/2)) + (home ? 180 : 0);
                var drop = facing * Quaternion.Euler(0,yaw,0);
                float travel = .082f + (.60f+.126f*(i%3))*u*(2-u)*weight;
                float wave = Mathf.Sin(Mathf.PI*Mathf.Sqrt(u));
                float lift = .04f + (.085f+.034f*(i%3))*wave;
                var point = contactPad + (drop*Vector3.forward*travel + Vector3.up*lift)*scale;
                var spin = view*Quaternion.AngleAxis(sign*(8+26*u),Vector3.forward);
                float width = (.56f+.113f*(i%3))*(.55f+.85f*u)*scale*weight;
                instances[count++] = Matrix4x4.TRS(point,spin,new Vector3(width,width*(.39f+.31f*u),1));
            }
            if (count==0) return;
            var tone = mask.GetVector(Radiance);
            tone.w *= weight*Mathf.SmoothStep(0,1,frame/3.5f)*Mathf.SmoothStep(1,0,(frame-4)/15);
            if (tone.w < .002f) return;
            DrawDust(mask, camera, tone, count);
        }

        struct SoilPatch
        {
            public Vector3 position;
            public Quaternion direct;
            public bool hit, step;
            public float frame;
            public float strength;
            public bool live;
        }
        SoilPatch[] soil;
        int patchIndex, soilTick = -1;
        float trailTime, lastMark;
        Vector3 lastPad;

        // 한 번 흩어진 흙은 전장의 좌표에 둔다. 회전하는 뼈나 피격자에는 붙이지 않는다.
        internal void ShellTrace(Material mask, Camera camera, float age, Vector3 under, float gap,
            Quaternion facing, float scale)
        {
            if (!mask || !camera || scale <= 0 || age < -36 || age > 43) return;
            if (!quad) quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            if (!quad) return;
            soil ??= new SoilPatch[6];
            if (soilTick < Time.frameCount - 1 || age < trailTime-.01f)
            {
                System.Array.Clear(soil,0,soil.Length);
                patchIndex=0;lastMark=-60;
            }
            var stride=(under-lastPad).sqrMagnitude;
            bool blow=age>=0 && trailTime<0;
            // 먼저 놓는 왼발과 바닥이 만나는 첫 프레임에만 작은 자국을 찍는다.
            bool land=age>=7.5f && age<11.5f && lastMark<7;
            if ((blow || land || (age < -3 && gap < .105f*scale && age-lastMark>2.85f && (lastMark < -39 || stride > .29f*scale*scale))) && age>lastMark)
            {
                int sequence=patchIndex++;
                soil[sequence%soil.Length] = new SoilPatch
                {
                    position=under, frame=age, live=true, direct=facing,
                    strength=blow ? 1.14f : land ? .59f : sequence==0 ? .83f : 1.03f,
                    hit=blow, step=land
                };
                lastPad=under;lastMark=age;
            }
            soilTick=Time.frameCount;trailTime=age;
            const int dirt=6;
            if(instances.Length<soil.Length*dirt)instances=new Matrix4x4[soil.Length*dirt];
            var view=camera.transform.rotation;
            var tint=mask.GetVector(Radiance);
            // 한 번 떨어진 흙은 그때의 축을 유지한다. 크기를 다시 줄이지 않고 넓어지며 옅어진다.
            int count;
            for(int i=0;i<soil.Length;i++)
            {
                var p=soil[i];
                if(!p.live)continue;
                float t=age-p.frame;
                float life=p.step ? 19f : p.hit ? 27f : 24f+(i*3%6);
                if(t>=life){soil[i].live=false;continue;}
                float reveal=Mathf.SmoothStep(0,1,Mathf.Clamp01((t+1.9f)/4.6f));
                float fade=Mathf.SmoothStep(0,1,Mathf.InverseLerp(p.hit?3.5f:4.8f,life,t));
                float weight=reveal*(1-fade)*(1-fade*.67f)*(p.step ? .59f : p.hit ? .82f : .98f);
                if(weight<.009f)continue;
                var f=p.direct*Vector3.forward;
                var right=p.direct*Vector3.right;
                var flat=Quaternion.LookRotation(Vector3.up,f);
                float crest=p.strength;
                float bias=Mathf.Sin((i+2)*4.32f);
                float bend=p.step ? -.14f : p.hit ? .13f : .085f*bias;
                count=0;
                for(int j=0;j<9;j++)
                {
                    int seed=13*i+7*j+3;
                    float scatter=Mathf.Repeat(seed*.74313f,1);
                    float variation=Mathf.Repeat(seed*.4165f,1);
                    float u=Mathf.Max(0,t+1.1f-(j%4)*.56f);
                    float ease=1-Mathf.Exp(-u*(.083f+.049f*scatter));
                    float unfold=1-Mathf.Exp(-u*(.205f+.071f*variation));
                    float sign=((i+j)%2==0)?-1:1;
                    float fan=(.083f+(.59f+.84f*scatter)*ease)*crest;
                    float back=-.06f-ease*(.36f+1.23f*variation);
                    if(p.step)back*=.21f;
                    else if(p.hit)back=-.11f-ease*(.21f+.88f*variation);
                    float side=sign*fan*(j==2||j==5 ? .48f : 1)+bend*ease;
                    if(p.hit && j>1)side+=sign*.14f*unfold;
                    if(j<2)
                    {
                        float length=crest*(.23f+1.48f*unfold+.56f*ease);
                        var ground=p.position+scale*(f*(back-.32f*j)+right*(.24f*side)+Vector3.up*(.057f+.045f*ease));
                        var axis=flat*Quaternion.AngleAxis(sign*(5+14*scatter),Vector3.forward);
                        instances[count++]=Matrix4x4.TRS(ground,axis,new Vector3(scale*length*(.40f+.28f*scatter),scale*length,1));
                        continue;
                    }
                    float width=scale*crest*(.93f+.119f*((i+2*j)%5))*(.23f+.62f*unfold+.51f*ease);
                    float height=width*(.37f+.17f*variation+.10f*ease);
                    float y=.04f*scale+height*(.17f+.36f*ease+.22f*scatter);
                    var point=p.position+scale*(right*side+f*back)+Vector3.up*y;
                    var spin=view*Quaternion.AngleAxis(sign*(6+seed%22+ease*16),Vector3.forward);
                    instances[count++]=Matrix4x4.TRS(point,spin,new Vector3(width*(.98f+.31f*scatter),height,1));
                }
                float shade=(p.hit?1.22f:p.step?1.12f:1.21f+.121f*bias)+.32f*(1-Mathf.Exp(-.16f*t))+.04f*fade;
                DrawDust(mask,camera,new Vector4(tint.x*shade,tint.y*(shade-.045f),tint.z*(shade-.091f),tint.w*2.16f*weight),count);
            }
            // 큰 흙 알갱이만 낮게 튀긴다. 밀린 먼지보다 먼저 지면에 닿고 잠깐 더 짧게 굴러간다.
            count=0;
            for(int i=0;i<soil.Length;i++)
            {
                var p=soil[i];if(!p.live)continue;
                var f=p.direct*Vector3.forward;
                var right=p.direct*Vector3.right;
                for(int j=0;j<(p.step?3:dirt);j++)
                {
                    int n=(i+1)*23+j*71;
                    float scatter=Mathf.Repeat(n*.36937f,1);
                    float direction=Mathf.Repeat(n*.81587f,1);
                    float u=(age-p.frame-scatter*2.18f+.58f)/(7+4.5f*direction);
                    if(u<=0||u>=1.22f)continue;
                    float sign=((i+j)%2==0)?1:-1;
                    float travel=1-Mathf.Pow(1-Mathf.Min(1,u*.82f),1.48f);
                    float spread=sign*(.08f+(.41f+.76f*direction)*travel)*p.strength;
                    float rise=Mathf.Max(0,(.125f+.22f*scatter)*u*(1-u)*4*p.strength);
                    float radius=(.056f+.068f*Mathf.Repeat(n*.2516f,1))*(1-.28f*u)*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.78f,1.22f,u)))*scale;
                    float drift=(.07f+travel*(.31f+Mathf.Repeat(n*.9169f,1)*1.18f))*(p.step?-.27f:p.hit? .75f:1);
                    var pt=p.position+scale*(right*spread-f*drift+Vector3.up*(.023f+rise));
                    instances[count++]=Matrix4x4.TRS(pt,view*Quaternion.AngleAxis(57*i+j*68+130*u,Vector3.forward),new Vector3(radius,.68f*radius,1));
                }
            }
            if(count==0)return;
            DrawDust(mask,camera,new Vector4(.082f,.059f,.031f,2.06f),count);
        }

        Vector3 tapPoint;

        internal void Knock(Material mask, Camera camera, float age, Vector3 edge,
            Quaternion facing, float scale)
        {
            if (!camera || age < 0 || age >= 15 || scale <= 0f) return;
            if (!quad) quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            if (!quad) return;
            if (lastTick != Time.frameCount-1 || age <= lastAge) tapPoint = edge;
            const int flecks = 5;
            if (instances.Length < 6) instances = new Matrix4x4[6];
            var cameraRot = camera.transform.rotation;
            int count = 0;
            for (int i = 0; i < flecks; i++)
            {
                float u = Mathf.Clamp01((age-i*.48f)/(11+i*.5f));
                if (u <= 0 || u >= 1) continue;
                float arc = u*(2-u);
                float lift = (.80f-.187f*i)*u - .59f*u*u;
                var spread = new Vector3((.44f-.082f*i)*arc,lift,.076f+(.25f+.057f*(i%3))*arc);
                var point = tapPoint + facing * spread * scale;
                float width = (.238f+.063f*(i%3))*(.42f + 1.14f*arc)*scale;
                var spin = cameraRot * Quaternion.AngleAxis(56-26*i+21*u,Vector3.forward);
                instances[count++] = Matrix4x4.TRS(point,spin,new Vector3(width,width*.55f,1));
            }
            if (count == 0) return;
            var tone = mask.GetVector(Radiance);
            tone *= 1.39f;
            tone.w = 1.54f*Mathf.SmoothStep(0,1,age/2.4f)*Mathf.SmoothStep(1,0,(age-3.6f)/11f);
            if (tone.w < .002f) return;
            DrawDust(mask, camera, tone, count);
        }

        void DrawDust(Material mask, Camera camera, Vector4 tone, int count)
        {
            dust ??= new MaterialPropertyBlock();
            dust.SetVector(Radiance,tone);
            var render = new RenderParams(mask)
            {
                camera = camera,
                shadowCastingMode = ShadowCastingMode.Off,
                lightProbeUsage = LightProbeUsage.Off,
                receiveShadows = false, matProps = dust
            };
            if (SystemInfo.supportsInstancing && mask.enableInstancing)
                Graphics.RenderMeshInstanced(render,quad,0,instances,count);
            else for (int i=0;i<count;i++) Graphics.RenderMesh(render,quad,0,instances[i]);
        }

        internal void Plant(FishmanArt.Take attack, float frame, Vector3 a, Vector3 b,
            Quaternion facing, float scale, bool spike)
        {
            if (attack?.effects == null) return;
            foreach (var stroke in attack.effects)
            {
                if (!stroke.mesh || stroke.mesh.bounds.size.y > .001f ||
                    !stroke.material || !stroke.material.HasProperty(Radiance) || !stroke.material.mainTexture) continue;
                const int tufts = 8;
                if (instances.Length < tufts) instances = new Matrix4x4[tufts];
                int count = 0;
                for (int i = 0; i < tufts; i++)
                {
                    bool left = (i & 1) == 0;
                    float s = left ? -1 : 1;
                    float t = (frame - .63f * i - (left ? 0 : 1.5f)) / 14f;
                    if (t <= 0 || t >= 1) continue;
                    float angle = s * (23f + 19f * (i / 2) + (spike ? 28f : 0));
                    var rot = facing * Quaternion.Euler(0, angle, 0);
                    var shift = rot * Vector3.forward * (.071f + .39f * t * (2f - t));
                    var pos = (left ? a : b) + (Vector3.up * .027f + shift) * scale;
                    float width = (.118f + .05f * (i % 3)) * Mathf.Sin(Mathf.PI * Mathf.Sqrt(t)) * scale;
                    instances[count++] = Matrix4x4.TRS(pos, rot, new Vector3(width, 1, width * 1.52f));
                }
                Submit(stroke, count);
                return;
            }
        }

        // 기존 치유의 진주, 바닷빛 파편만 재사용한다. 손에서 모인 물결은 회복 시각에 닿는다.
        internal void Mend(FishmanArt.Take take, float frame, Vector3 hand, Vector3 heart,
            Vector3 facing, float scale)
        {
            float at = frame - take.contact;
            if (at < -43f || at >= 34f) return;
            var up = Vector3.up;
            var target = heart + (facing * .22f - up * .15f) * scale;
            var line = target - hand;
            var side = Vector3.Cross(up, line).normalized;
            float cast = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-43f, -19f, at))
                       * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1f, -12f, at));
            foreach (var stroke in take.effects)
            {
                var parts = stroke.particles;
                if (parts.Length == 0) continue;
                if (instances.Length < parts.Length) instances = new Matrix4x4[parts.Length];
                int count = 0;
                for (int i = 0; i < parts.Length; i++)
                {
                    var part = parts[i];
                    if (part.frames.Length == 0) continue;
                    float phase = i * 2.4f + part.start * .75f;
                    float seed = .5f + .5f * Mathf.Cos(phase);
                    bool receipt = part.frames[0].travel > .5f;
                    Vector3 p, dir;
                    float length, width;
                    if (!receipt)
                    {
                        // 발사 전에 손끝으로 모인다. 끝부분만 길게 늘여 빛줄기가 일자로 연결되지 않게 한다.
                        float t = Mathf.Clamp01((at + 18f - (i == 0 ? 0 : 2f + seed * 7f)) / 18f);
                        float progress = t * t * (1.62f - .62f * t);
                        float wave = Mathf.Sin(progress * Mathf.PI);
                        float curl = phase + at * .10f;
                        var mist = (side * Mathf.Cos(curl) + up * Mathf.Sin(curl)) * (.10f * cast);
                        p = hand + line * progress + scale * (mist + wave * (up * (.27f + .16f * seed)
                          + side * (.13f * Mathf.Sin(phase))));
                        dir = line + up * ((1 - 2 * progress) * scale);
                        width = (.019f * cast + .024f * wave) * (.64f + .42f * seed);
                        length = width + .114f * wave;
                    }
                    else
                    {
                        // 수신 효과는 적중 뒤에만 피어나고 다음 행동이 시작되면 짧게 걷힌다.
                        float t = (at - .31f * (part.start - take.contact)) / (16f + seed * 4f);
                        if (t <= 0 || t >= 1) continue;
                        float life = Mathf.Sin(t * Mathf.PI);
                        float curl = phase + 1.6f * t;
                        var rim = new Vector3(Mathf.Cos(curl), 0, Mathf.Sin(curl));
                        float spread = .16f + .17f * life + .10f * seed;
                        p = target + scale * (rim * spread + up * (-.47f + t * (.78f + .16f * seed)));
                        dir = up + Vector3.Cross(rim, up) * .63f;
                        width = (.014f + .022f * seed) * life;
                        length = width * (1.65f + 1.52f * (1 - seed));
                    }
                    if (width < .001f) continue;
                    instances[count++] = Matrix4x4.TRS(p, Quaternion.FromToRotation(up, dir),
                        scale * new Vector3(width, length, width));
                }
                Submit(stroke, count, true);
            }
        }

        void Submit(FishmanArt.Stroke stroke, int count, bool mend = false)
        {
            if (count == 0) return;
            var render = new RenderParams(stroke.material)
            {
                receiveShadows = false,
                shadowCastingMode = ShadowCastingMode.Off,
                lightProbeUsage = LightProbeUsage.Off
            };
            if (mend && stroke.material.HasProperty(Radiance))
            {
                filtered ??= new MaterialPropertyBlock();
                var tone = stroke.material.GetVector(Radiance);
                filtered.SetVector(Radiance, Vector4.Scale(tone, new Vector4(.36f, .74f, .49f, .69f)));
                render.matProps = filtered;
            }
            if (SystemInfo.supportsInstancing && stroke.material.enableInstancing)
                Graphics.RenderMeshInstanced(render, stroke.mesh, 0, instances, count);
            else
                for (int i = 0; i < count; i++)
                    Graphics.RenderMesh(render, stroke.mesh, 0, instances[i]);
        }
    }
}
