using UnityEngine;
using UnityEngine.Rendering;
using Move = OZGL4.Monsters.EncounterSet.Move;

namespace OZGL4.Monsters
{
    // 같은 메시와 재질의 물보라, 흙먼지와 잔상은 한 묶음으로 그린다.
    internal sealed class FishmanEffects
    {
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
            public bool Trace(ref Vector3 position, ref Vector3 size, ref Quaternion rotation, float travel, float since, float band, bool lit)
            {
                if (thickness <= 0) return true;
                bool water = style == Move.Drain;
                bool rock = style == Move.Stone;
                bool line = size.y > size.x * 3 && size.y < .85f;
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
            Vector3 adjustment, bool impactOnly = false, Flight flight = default, bool waterShot = false)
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
                    var rotation = Quaternion.Lerp(a.rotation, b.rotation, t);
                    if (!part.impact && !flight.Trace(ref position, ref size, ref rotation, travel, frame - take.contact,
                        (k + .5f) / parts.Length, lit)) continue;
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
