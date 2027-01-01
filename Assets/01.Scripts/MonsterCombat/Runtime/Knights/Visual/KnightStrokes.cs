using UnityEngine;
using static UnityEngine.Mathf;

namespace OZGL4.Monsters.Knights.Visual
{
    // 한 번에 한 무기, 한 대상. 군단에는 베른의 광역 문양·잔상 분신·무기 소환을 사용하지 않는다.
    sealed partial class UmbralCast
    {
        // 혼불의 푸른 외곽, 옅은 속빛, 닿는 순간의 핀 조명만 쓴다.
        // 엄호, 흡마, 회복은 방패의 형태와 결정, 손으로 모이는 움직임으로 구별한다.
        internal static readonly Color OathBlue = new(.142f,.287f,1.084f);
        static readonly Color glacier = new(.242f,.442f,1.067f);
        static readonly Color spark = new(.893f,1.075f,1.226f);
        static readonly Color glint = new(.568f,.749f,1.141f);
        static readonly Color pearl = new(.304f,.601f,1.061f);
        static readonly Color sunlitSoil = new(1.08f,.856f,.566f);

        void OathEffects()
        {
            var take=unit.take;
            if(take==null)return;
            var pose=take.pose;
            var aim=unit.StrikePoint;
            float tick=Time.time;
            if(unit.spec.Arm==Weapon.Staff) StaffLight(pose);
            if(unit.mending>=0)
            {
                float t=(tick-unit.mending)*60;
                if(t<=40) Balm(Chest(unit),t);
            }
            if(take.contacts.Length==0)
            {
                if(pose==KnightPose.Charged) Jewel(1);
                if(pose==KnightPose.Falter) Sunder(f);
                if(unit.warding)
                {
                    if (unit.helped != null) WatchShield();
                }
                else if (unit.helped != null && unit.spec.Arm == Weapon.Staff)
                    WaitingForBalm(unit.helped, tick);
                return;
            }
            if (pose==KnightPose.Spark || pose==KnightPose.Benediction)
            {
                Spell(pose==KnightPose.Benediction,aim);
                return;
            }
            if (pose==KnightPose.Intercept)
            {
                Wall(unit.parried?f-13:Min(-2,f-15),unit.Buckler);
                return;
            }
            if(pose==KnightPose.Lift && f>=65) Jewel(E(f,65,92));
            if (pose == KnightPose.Cleave)
            {
                int contact = take.contacts[0];
                if (f <= contact) Jewel(E(f, contact, contact - 6));
                if (unit.drained) TakeMana(f - contact, aim);
            }

            if (!unit.reducedMotion) Footfall(take);
            for(int i=0;i<take.contacts.Length;i++)
            {
                int beat=take.contacts[i];
                float age=f-beat;
                if (age<-13 || age>25) continue;
                if (unit.reducedMotion)
                {
                    bool shield = pose == KnightPose.ShieldRush && i == 0;
                    if (shield) Wall(age, unit.Buckler);
                    QuietHit(aim, beat, age, shield);
                    continue;
                }
                if (pose==KnightPose.ShieldRush && i==0)
                {
                    Wall(age,unit.Buckler);
                    continue;
                }
                bool stab=pose==KnightPose.Thrust || pose==KnightPose.Flurry && i==2 || pose==KnightPose.ShieldRush;
                bool great=unit.spec.Arm==Weapon.Greatsword;
                WeaponTrace(beat,stab,great);
                if (age<0) continue;
                ContactSparks(aim,beat,stab);
                if(great) GroundImpact(beat,aim);
            }
        }

        // 동작 줄이기에서는 무기와 타점에만 옅은 색을 남긴다. 잔상과 이동 입자는 생략한다.
        void QuietHit(Vector3 aim, int beat, float age, bool shield)
        {
            var result = unit.At(beat);
            bool great = unit.spec.Arm == Weapon.Greatsword;
            var tint = great || shield ? glint : silver;
            if (!shield)
            {
                var blade = Vector3.Lerp(unit.Hilt, unit.Point, great ? .68f : .92f);
                float power = E(age, -11, 0) * E(age, 14, 1);
                Soft(blade, .49f, tint, .42f * power);
            }
            if (age < 0 || age > 16 || result == NativeActor.Result.None) return;
            bool blocked = result == NativeActor.Result.Stop;
            float glow = E(age, 0, 3) * E(age, 16, 4);
            Soft(aim + facing * .212f, blocked ? .47f : .56f, blocked ? glacier : tint, .41f * glow);
        }

        // 짧은 섬광과 쇳가루가 타점에서 날이 움직인 방향으로 퍼진다.
        void ContactSparks(Vector3 aim,int beat,bool thrust)
        {
            int age=f-beat;
            var result=unit.At(beat);
            if (result==NativeActor.Result.None) return;
            bool hard=result==NativeActor.Result.Stop;
            bool breach=result==NativeActor.Result.Breach;
            bool crushing=unit.stance==KnightPose.Cleave;
            float weight=hard?.568f : crushing?1.14f : unit.stance==KnightPose.Lift?.893f :
                thrust?.704f : .798f;
            if (breach) weight*=.784f;

            var trace=unit.cutPose;
            var then=trace[beat];
            if(!then.valid) return;
            var edge=then.tip-then.grip;
            float u=Clamp(Vector3.Dot(aim-then.grip,edge)/Max(edge.sqrMagnitude,.01f),.45f,1);
            var touch=Vector3.Lerp(then.grip,then.tip,u);
            var p=Vector3.Lerp(aim,touch,hard?.32f:.726f)+facing*.137f;
            var velocity=then.tip-then.grip;
            if (!thrust)
            {
                for(int j=beat-1;j>=Max(0,beat-7);j--)
                {
                    if(!trace[j].valid) continue;
                    velocity=touch-Vector3.Lerp(trace[j].grip,trace[j].tip,u);
                    if(velocity.sqrMagnitude>.0025f)break;
                }
            }
            var kind=crushing ? BernBurst.Kind.Stone : thrust ? BernBurst.Kind.Point : BernBurst.Kind.Cut;
            Touch(p,velocity,age,kind,weight*.876f,hard);
        }

        // 큰 검이 멈출 때만 지면을 훑는다. 바닥을 따라 옅게 갈라지는 먼지 앞쪽과 뒤의 짧은 그림자를 한 면에서 처리한다.
        static readonly Color loam = new(.302f,.222f,.147f);
        static readonly Color sand = new(.622f,.493f,.349f);

        void PressureFront(Vector3 origin, Vector3 axis0, float radius, float arc, float t, float amount)
        {
            if (amount<.01f) return;
            Vector3 tangent=Vector3.Cross(Vector3.up,axis0);
            Vector3 a=default, b=default;
            float left=0;
            const int parts=21;
            for (int j=0; j<=parts; j++)
            {
                float x=(float)j/parts;
                float angle=(x-.5f)*arc;
                var dir=axis0*C(angle)+tangent*S(angle);
                float edge=radius*(1+.068f*S(17*x+.33f)+.039f*S(31*x));
                float width=Min(.68f*radius,(.245f+.437f*t)*(.93f+.16f*S(21*x)));
                var cur=OnFloor(origin+edge*dir)+Vector3.up*.039f;
                var foot=OnFloor(origin+(edge-width)*dir)+Vector3.up*.043f;
                float endFade=E(x,0,.166f)*E(x,1,.69f);
                float right=amount*endFade*E(.50f+.328f*C(19*x)+.24f*S(37*x)+.179f*C(56*x),.156f,.845f);
                if(j>0)
                {
                    float u=(j-1f)/parts;
                    int z=xyz.Count;
                    V(a,u,0,23,sand,left);
                    V(foot,x,0,23,sand,right);
                    V(cur,x,1,23,sand,right);
                    V(b,u,1,23,sand,left);
                    Quad(Cloud,z);
                }
                a=foot;b=cur;left=right;
            }
        }

        // 갑옷이 디딘 자리와 대검이 휩쓴 자리에는 기존 연무 아틀라스의 밝은 면만 쓴다.
        // 각각 다른 시점에서 시작해 뒤로 밀린 잔먼지가 한 장처럼 굳지 않게 한다.
        void RollingDust(Vector3 p, Vector3 across, float width, float lift, float roll,
            Color color, float alpha, float phase, float mirror)
        {
            if(alpha<.005f)return;
            int start=xyz.Count;
            Card(Fog,24,p,across*width,up*lift,color,alpha,roll);
            var sample=new Vector4(phase,mirror,0,0);
            for(int i=start;i<xyz.Count;i++) aux[i]=sample;
        }

        // 지면에 모래가 먼저 밀리고 자갈이 뒤따라 떨어진다.
        void Soil(Vector3 origin, Vector3 dir, float age, float radius, float arc, int count, float strength)
        {
            var wing=Vector3.Cross(Vector3.up,dir);
            for(int j=0;j<count;j++)
            {
                int seed=unit.id*23+47*j;
                float t=U(age-2.63f*R(seed+1),16+R(seed+2)*10);
                if(t<=0 || t>=1)continue;
                float angle=arc*((j+.143f+.716f*R(seed+3))/count-.5f);
                var along=dir*C(angle)+wing*S(angle);
                float travel=radius*(.659f+.469f*R(seed+4));
                float span=.113f+travel*t*(2.13f-1.24f*t);
                float size=(.413f+.637f*t)*(.81f+.45f*R(seed+5))*Sqrt(strength);
                float lift=(.068f+.174f*t+.158f*S(PI*t))*(.64f+.53f*R(seed+6));
                var p=OnFloor(origin+along*span)+Vector3.up*lift;
                float fade=E(t,0,.17f)*E(t,1,.21f)*strength;
                var drift=side*.87f+along*.39f*Sign(Vector3.Dot(side,along));
                var tone=Color.Lerp(loam,sand,.26f+.33f*R(seed+7));
                float skew=.248f*(R(seed+8)-.5f);
                float phase=40*R(seed+14)+t*21.1f;
                RollingDust(p,drift,size*1.143f,size*.829f,skew,tone,.713f*fade,phase,j&1);
                if((j&1)==0)
                    Card(Cloud,20,p-Vector3.up*lift*.54f,drift*size*1.46f,up*size*.461f,loam,.363f*fade,skew);

                if(t>.68f)continue;
                float u=t/.68f;
                var soil=OnFloor(origin+along*(.088f+travel*u*.763f));
                float high=(.124f+.245f*R(seed+9))*strength*(4*u*(1-u));
                float chip=(.035f+.057f*R(seed+10))*strength;
                float tumble=R(seed+11)*4.31f+u*3.72f;
                var rock=soil+Vector3.up*(high+.022f);
                Card(Cloud,20,rock,side*chip*1.61f,up*chip,loam,.946f*E(u,1,.8f),tumble);
                Card(Cloud,20,rock+Vector3.up*(chip*.24f),side*chip,up*(chip*.56f),sunlitSoil,.884f*E(u,.923f,.24f),tumble);
            }
        }

        void GroundImpact(int beat, Vector3 aim)
        {
            var result=unit.At(beat);
            if (result==NativeActor.Result.None) return;
            bool slam=unit.stance==KnightPose.Cleave;
            float age=f-beat-(slam?2:1);
            if(age<0 || age>25)return;
            var edge=unit.cutPose[beat];
            if(!edge.valid)return;
            var travel=unit.Face.forward;
            if(!slam)
            {
                // 칼날이 지나간 쪽으로 퍼진다. 이전 프레임이 생략된 경우 바로 앞의 유효한 표본까지 찾는다.
                for(int j=beat-1;j>=Max(0,beat-7);j--)
                {
                    var prior=unit.cutPose[j];
                    if(!prior.valid) continue;
                    var delta=Vector3.ProjectOnPlane(edge.tip-prior.tip,Vector3.up);
                    if(delta.sqrMagnitude>.0001f)
                        travel=(travel*.795f+delta.normalized).normalized;
                    break;
                }
            }
            float force=slam ? 1.134f : unit.stance==KnightPose.Lift ? .894f : .817f;
            if(result==NativeActor.Result.Stop) force*=.58f;
            else if(result==NativeActor.Result.Breach) force*=.86f;
            var contact=OnFloor(Vector3.Lerp(unit.Heel,aim,slam?.867f:.733f));
            float span=slam ? 1.642f : 1.412f;
            float t=U(age,slam?17:14);
            float front=.119f+span*(1-(1-t)*(1-t)*(1-t))*Sqrt(force);
            float arc=slam ? 4.57f : 3.42f;
            float fade=E(t,0,.126f)*E(t,1,.228f);
            PressureFront(contact,travel,front,arc,t,force*.946f*fade);
            Soil(contact,travel,age,span*.981f,arc,slam?12:10,force);
        }

        static readonly Color grit = new(.369f,.294f,.215f);
        void Footfall(KnightArsenal.Take take)
        {
            if(take.reach<=0) return;
            bool back=f>=unit.Home;
            int age=f-(back ? unit.Home : unit.StampAt);
            if(age<0 || age>22) return;
            var sole=back ? unit.HomeHeel : unit.Heel;
            float size=unit.spec.Arm==Weapon.Greatsword ? 1.16f :
                unit.spec.Arm==Weapon.Spear ? 1 : .819f;
            if (back) size*=.714f;
            if (!back && unit.spec.Arm==Weapon.Greatsword)
            {
                Soil(sole,-unit.Face.forward,age,.756f,3.57f,7,.871f);
                return;
            }
            Scuff(sole,age,size,back ? 1 : -1);
        }

        // 갑주가 실린 발 옆에서 낮게 퍼진다. 이동용 검은 연기와 시간, 높이를 나눈다.
        void Scuff(Vector3 sole,float age,float size,float sign)
        {
            var flight=unit.Face.forward*sign;
            var across=unit.Face.right;
            var dust=sole+Vector3.up*.057f;
            for (int j=0;j<4;j++)
            {
                float t=U(age-j*.916f,14+5*R(j+3));
                if (t<=0 || t>=1) continue;
                float spread=size*t*(1.66f-.763f*t);
                var dir=across*(j%2==0 ? .294f : -.227f)+flight*(.435f*R(84+j)-.045f);
                var c=dust+dir*(.163f+spread)+Vector3.up*(t*(.107f+.06f*R(12+j)));
                float u=(.242f+.273f*t)*size;
                float a=E(t,0,.129f)*E(t,1,.172f);
                Card(Cloud,20,c,side*u*1.46f,up*u*.638f,grit,size*.497f*a,j*1.337f);
            }
            for(int j=0;j<7;j++)
            {
                float u=U(age-1.83f*R(j+48),8+9*R(j+64));
                if(u<=0 || u>=1) continue;
                float rise=4*u*(1-u);
                var dir=across*(.83f*R(j+502)-.386f)+flight*(.422f*R(j+71)-.08f);
                var p=sole+dir*(size*u*(1.43f-u*.52f))+
                    Vector3.up*(.02f+(.033f+.155f*R(j+67))*rise*size);
                float w=(.018f+.024f*R(j+82))*size;
                Card(Cloud,20,p,side*w*1.58f,up*w,sunlitSoil,.655f*E(u,1,.38f),j*2.459f+4.5f*u);
            }
        }

        // 베른과 같은 재질과 궤적을 쓴다. 기사 한 명이 한 번에 쓰는 효과만 소유한다.
        // 공격이 끝나면 렌더러를 끄고 다음 공격에서 다시 쓴다. 독립된 시계나 보스 객체는 없다.
        MeshRenderer sheen, flare, glints, globe, coil;
        BernRibbon ribbon;
        readonly MaterialPropertyBlock ink = new();
        float recorded = -1;
        int stroke;
        bool litBlade, litHit, litSpell;

        MeshRenderer Part(Mesh mesh, Material mat)
        {
            var node=new GameObject(mat.name,typeof(MeshFilter),typeof(MeshRenderer));
            node.transform.SetParent(draw.transform,false);
            node.layer=draw.gameObject.layer;
            node.GetComponent<MeshFilter>().sharedMesh=mesh;
            var r=node.GetComponent<MeshRenderer>();
            r.enabled=false;
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows=false;
            r.lightProbeUsage=UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage=UnityEngine.Rendering.ReflectionProbeUsage.Off;
            r.sharedMaterial=mat;
            return r;
        }

        void EquipLight(KnightArsenal kit)
        {
            sheen=Part(kit.blade,kit.sheen);
            flare=Part(kit.panel,kit.strike);
            glints=Part(kit.spray,kit.sparks);
            if(unit.spec.Arm==Weapon.Staff)
            {
                globe=Part(kit.panel,kit.comet);
                coil=Part(kit.braid,kit.spiral);
            }
            else ribbon=Part(null,kit.trail).gameObject.AddComponent<BernRibbon>();
        }

        void FinishLight()
        {
            if(!sheen)return;
            if(!litBlade)
            {
                if(sheen.enabled)sheen.enabled=false;
                if(recorded>=0)
                {
                    ribbon.Clear();
                    recorded=-1;
                }
            }
            if(!litHit)
            {
                if(flare.enabled)flare.enabled=false;
                if(glints.enabled)glints.enabled=false;
            }
            if(!litSpell && globe)
            {
                if(globe.enabled)globe.enabled=false;
                if(coil.enabled)coil.enabled=false;
            }
            litBlade=litHit=litSpell=false;
        }

        // 검 손잡이 쪽은 비우고 창은 날 부분만 남긴다. 창끝이 모험가에게 닿으면
        // 돌아오는 궤적을 새로 그리지 않는다. 한 턴에 여러 번 베어도 각각 끊어서 기록한다.
        void WeaponTrace(int beat, bool thrust, bool heavy)
        {
            if(!ribbon)return;
            float now=unit.frame;
            float age=now-beat;
            if(age>14 || age< -13)return;
            litBlade=true;
            if(recorded<0 || stroke!=beat || now<recorded)
            {
                stroke=beat;
                ribbon.Clear();
                recorded=now-1;
            }
            float intensity=unit.spec.Elite?1.05f:1;
            var root=unit.Hilt;
            var edge=unit.Point;
            float phase=E(age,-12,-4)*E(age,thrust?7:9,1);
            int slot=unit.spec.Arm==Weapon.Spear?1:heavy?2:0;
            // 명중 직전 창날이 상대의 몸에 가려지면 같은 빛을 자루 앞으로 잠깐 늘린다.
            float drive=slot==1 && thrust ? E(age,-7,-1)*E(age,5,1) : 0;
            float size=thrust?.143f+.044f*drive:heavy?.202f:.132f;
            var cap=Vector3.Lerp(root,edge,thrust?.57f-.319f*drive:heavy?.213f:.151f);
            var span=BernInk.Axis(sheen,cap,edge,size);
            BernInk.Write(sheen,ink,now/60,phase*intensity*(thrust?.624f:heavy?.364f:.409f),phase,slot,span);
            if(now<=recorded)return;

            float fade=E(age,thrust? -11:-10,heavy?-6:-4)*E(age,thrust?2:heavy?4:6,thrust?0:2);
            float power=thrust?.306f:heavy?.486f:.702f;
            var inside=Vector3.Lerp(root,edge,thrust?.746f:heavy?.405f:.237f);
            ribbon.Stroke((now-recorded)/60,inside,edge,thrust?.103f:heavy?.148f:.126f,
                fade*power*intensity,0);
            recorded=now;
        }

        // 번쩍이는 중심과 부스러기는 같은 접점을 쓴다. 완전히 막힌 타격은 금속 가루를 생략한다.
        void Touch(Vector3 p, Vector3 direction, int age, BernBurst.Kind style, float size, bool blocked)
        {
            if(age>22 || !flare)return;
            litHit=true;
            if(direction.sqrMagnitude<.0001f)direction=unit.Face.forward;
            var attitude=Quaternion.LookRotation(direction,Abs(direction.normalized.y)>.96f ? side : Vector3.up);
            flare.transform.SetPositionAndRotation(p,attitude);
            glints.transform.SetPositionAndRotation(p,attitude);
            bool slam=style==BernBurst.Kind.Stone;
            float fade=Clamp01(age/(slam?13f:10f));
            int arm=style switch {
                BernBurst.Kind.Point=>1, BernBurst.Kind.Stone=>2, BernBurst.Kind.Fire=>3, _=>0
            };
            float force=blocked?.37f:slam?.737f:.594f;
            float pulse=blocked?(int)BernBurst.Kind.Block:(int)style;
            BernInk.Write(flare,ink,fade,fade<1?force:0,pulse,arm,size);
            float scatter=Clamp01(age/(slam?22f:17f));
            BernInk.Write(glints,ink,scatter,blocked||scatter>=1?0:force*.88f,pulse,arm,size*.971f);
            if(!blocked)Reflect(p,OathBlue,force*.54f*(1-fade),size);
        }

        // 방패의 손잡이 축에서 앞면까지의 거리는 기존 장비별 값을 쓴다.
        Vector3 ShieldFace
        {
            get
            {
                var plate=unit.fit.Shield;
                float depth=unit.P.shieldSet==2?.152f:.121f+.0008f*unit.P.depth;
                return plate.TransformPoint(Vector3.forward*depth)+facing*.052f;
            }
        }

        // 엄호 예고는 실제 방패 테에 스치는 빛만 남긴다. 보호받는 대상은 명패의 방패 아이콘으로 확인한다.
        void WatchShield()
        {
            // 엄호할 동료가 있을 때만 방패 윗단에 고정된 빛을 둔다.
            var shield = unit.fit.Shield;
            var radius = (.401f + unit.P.shield * .0021f) * (unit.spec.Elite ? 1.05f : 1);
            var p = ShieldFace + radius * shield.up;
            Soft(p, .138f, silver, .402f);
            Soft(p, .049f, glint, .88f);
        }

        void WaitingForBalm(NativeActor ally, float tick)
        {
            bool soul = ally.soulFrame >= 0;
            if (soul && ally.free < .42f) return;
            float beat = unit.reducedMotion ? .53f : .5f + .5f * S(tick * 3.41f);
            // 대기 자세에서 Channel은 오른손 지팡이다. 주문을 내보낼 왼손에 빛을 준비한다.
            var palm = unit.LeftFist + facing * .285f + up * .07f;
            var point = (soul ? ally.core : Chest(ally)) + facing * .51f;
            if (soul) point += side * .208f + up * .042f;
            HealingLight(palm, .83f, beat);
            HealingLight(point, soul ? .942f : 1, beat);
            if (unit.reducedMotion) return;
            for (int i = 0; i < 3; i++)
            {
                float progress = Repeat(tick * .696f + i * .333f, 1);
                var bud = point + side * (S(i * 2.322f + .93f) * .197f) + up * ((progress - .5f) * .416f);
                Gleam(bud, .136f, pearl, .94f * S(progress * PI), .072f);
            }
        }

        void HealingLight(Vector3 centre, float scale, float beat)
        {
            float strength = .656f + .239f * beat;
            float span = (.432f + .083f * beat) * scale;
            Soft(centre, span * 1.18f, pearl, .651f * strength);
            Sprite(Heal, 1, centre, span * .912f, pearl, .88f * strength);
            Gleam(centre, span * .53f, pearl, .784f * strength, .164f);
        }

        void ShieldEmblem(float power,float impact)
        {
            var plate=unit.fit.Shield;
            var p=ShieldFace;
            float size=unit.spec.Elite ? .512f : .463f;
            Card(Crest,18,p,plate.right*size,plate.up*size,silver,
                power*.628f+impact*.736f,.07f);
            Soft(p,.345f,glacier,power*.183f);
            if (impact<=.002f) return;
            Card(Banner,18,p,plate.right*.501f,plate.up*.501f,glint,impact*.886f,-.06f);
            Gleam(p,.41f,glint,.88f*impact,.105f);
        }

        void Wall(float age,Vector3 at)
        {
            float w=E(age,-10,-1)*E(age,17,1);
            if(w<=0)return;
            bool intercept=unit.UnderCover;
            bool parry=intercept || unit.At(unit.take.contacts[0])!=NativeActor.Result.None;
            float snap=age>=0 && parry ? E(age,8,1) : 0;
            ShieldEmblem(.82f*w,unit.reducedMotion ? .23f*snap : snap);
            if(unit.reducedMotion)return;

            var shield=unit.fit.Shield;
            var p=ShieldFace;
            float size=(.401f+unit.P.shield*.0021f)*(unit.spec.Elite?1.05f:1);
            var rim=unit.spec.Elite ? glint : silver;
            // 테두리에 닿은 빛이 양옆으로 갈라진다. 팔이 돌아설 때도 방패의 두 축을 따라간다.
            float angle=Atan2(Vector3.Dot(up,shield.up),Vector3.Dot(up,shield.right))+.474f;
            float t=age<0 ? E(age,-10,0) : 1;
            for (int wing=0;wing<2;wing++)
            {
                float last=0;
                var prev=p+size*(shield.right*C(angle)+shield.up*S(angle));
                for(int i=1;i<=15;i++)
                {
                    float g=t*i/15;
                    float turn=angle+(wing==0?1:-1)*g*3.119f;
                    var q=p+size*(shield.right*C(turn)+shield.up*S(turn));
                    float light=(.334f*w+.706f*snap)*(.66f+.34f*C(2.523f*g));
                    Strip(Grad,4,prev,q,.039f,.039f,rim,1,last,light);
                    Strip(Cloud,3,prev,q,.113f,.113f,glacier,.296f,last,light,(i-1)/15f,i/15f);
                    last=light;
                    prev=q;
                }
                if (age<0) Soft(prev,.081f,rim,.67f*w);
            }
            if(age<0 || !parry)return;
            var strike=intercept ? p : Vector3.Lerp(p,at,.205f);
            if(snap>0)
            {
                Card(Glint,1,strike,shield.right*.814f,shield.up*.26f,rim,1.133f*snap,-.197f);
                Sprite(Flash,1,strike,.491f,silver,.56f*snap,-.19f);
                Reflect(strike,glacier,.6f*snap,1.082f);
            }
            Pebbles(strike,age,glint,intercept?7:9,.551f);
        }

        void Pebbles(Vector3 at,float age,Color colour,int total,float radius)
        {
            if(age<=0 || age>26)return;
            for(int j=1;j<=total;j++)
            {
                float seed=R(97*j+13);
                float t=U(age-2*seed,10+14*R(j+1));
                if(t<=0 || t>=1)continue;
                var dir=Arc(j*2.4f+seed*.46f);
                var pos=at+dir*((.12f+radius*seed)*(t*(2-t)))-up*(.25f*t*t);
                var end=pos-(dir-up*t*.66f)*((1-t)*(.032f+.103f*seed));
                Strip(Glint,1,end,pos,.002f,.013f,j%3==0?glint:colour,E(t,1,.23f)*.87f,.58f,1);
            }
        }

        static Vector3 Chest(NativeActor actor) =>
            Vector3.Lerp(actor.rig[0].position,actor.rig[43].position,.593f);

        void Jewel(float power)
        {
            if (power<.002f) return;
            bool falling=unit.stance==KnightPose.Cleave;
            float send=falling && !unit.reducedMotion ? .32f*E(f,4,19)+.68f*E(f,27,47) : 0;
            var tip=unit.Point;
            var guard=unit.CoreAtGuard;
            var p=Vector3.Lerp(guard,tip,.736f*send)+facing*.22f;
            float s=power*(unit.spec.Elite?.343f:.31f)*(1-.241f*send);
            float turn=send*2.34f;
            Orb(p,s,OathBlue,power,turn,false);
            if (unit.spec.Elite)
            {
                // 근위 대검사의 구슬 가운데에는 빼앗을 마나 한 칸의 마름모를 남긴다.
                Sprite(Stars, 22, p + facing * .164f, s * .73f, ether, power, -.065f);
                Sprite(Shard, 1, p, s * 1.14f, ether, .45f * power, .416f - turn * .146f);
            }
            Sprite(Crest,1,p,s*1.063f,OathBlue,.54f*power,-.01f);
            if (unit.reducedMotion || !falling)return;
            var blade=Vector3.Lerp(guard,tip,.974f)+facing*.106f;
            Strip(Cloud,3,p,blade,.084f,.012f,OathBlue,(.34f+.391f*send)*power,1,.04f);
            if (falling)
            {
                var root=Vector3.Lerp(guard,tip,Max(0,.736f*send-.384f))+facing*.061f;
                Strip(Cloud,3,root,p,.048f,.141f,OathBlue,power*.826f*send,.0f,1);
                Strip(Grad,4,root,p,.013f,.064f,glint,power*.956f*send,.0f,1);
            }
        }

        static readonly Color ether = new(.265f,.541f,1.248f);

        // 방패로 전부 막아도 마나를 잃었다면 불꽃이 가라앉을 때 결정 한 개가 검으로 들어간다.
        void TakeMana(float age, Vector3 aim)
        {
            if (age < 3 || age > 35) return;
            float t = U(age - 4, 22);
            float glow = E(age, 15, 25) * E(age, 35, 26);
            var blade = Vector3.Lerp(unit.Hilt, unit.Point, .205f) + facing * .36f;
            var origin = aim + facing * .436f - side * .131f + up * .028f;
            var crest = Vector3.Lerp(origin, blade, .294f) + up * 1.08f + side * .091f;
            float life = E(age, 3, 10) * E(age, 26, 22);
            var p = unit.reducedMotion ? origin : B(origin, crest, blade, t);
            if (life > .002f)
            {
                float turn = unit.reducedMotion ? 0 : .141f * S(t * 4.09f);
                float size = .261f * (.647f + .353f * life);
                Soft(p, size * 2.37f, ether, .461f * life);
                Sprite(Stars, 22, p + facing * .021f, size, ether, life, turn);
                if (!unit.reducedMotion)
                {
                    Gleam(p + up * .072f - side * .031f, .224f, ivory, .842f * life * E(t, .608f, .412f), .16f);
                    for (int i = 0; i < 2; i++)
                    {
                        float v = t - .165f - .125f * i;
                        if (v <= 0) continue;
                        var chip = B(origin, crest, blade, v) + side * (i == 0 ? .093f : -.105f);
                        Facet(chip, v * 2.54f + i, .042f, v, ether, .83f * life);
                    }
                }
            }
            Soft(blade, .614f, ether, .837f * glow);
            if (!unit.reducedMotion) Sprite(Halo, 1, blade, .42f * glow, ether, .54f * glow, -.12f);
            Reflect(blade, ether, .587f * glow, .843f);
        }

        void Facet(Vector3 p, float angle, float span, float spin, Color tone, float power)
        {
            var y = Arc(angle) * span;
            var x = Vector3.Cross(facing, y) * (.49f + .087f * S(5.71f * spin));
            var fold = x * (.347f * C(spin * 4.047f));
            int index = xyz.Count;
            V(p - y, .0f, .575f, 4, tone, power);
            V(p - x, .5f, .527f, 4, tone, .769f * power);
            V(p + y, 1f, .5f, 4, spark, 1.26f * power);
            V(p + fold, .5f, .5f, 4, tone, .864f * power);
            Quad(Grad, index);
            index = xyz.Count;
            V(p - y, .0f, .547f, 4, tone, power);
            V(p + fold, .5f, .506f, 4, spark, 1.137f * power);
            V(p + y, 1f, .5f, 4, tone, .948f * power);
            V(p + x, .5f, .575f, 4, tone, .886f * power);
            Quad(Grad, index);
        }

        void Sunder(float age)
        {
            // 검을 거둬도 조각은 구슬이 실제로 깨진 자리에서 떨어진다.
            var at = unit.BrokenAt + facing * .258f;
            float burst = E(age, 9, 0);
            Gleam(at, .524f, glint, .85f * burst, .36f);
            if (unit.reducedMotion) return;
            float pulse = E(age, 16, 1);
            Sprite(Shard, 1, at, .31f + .29f * (1 - pulse), OathBlue, pulse * 1.117f);
            Reflect(at, OathBlue, burst * .416f, .883f);
            // 첫 타격의 검광이 지난 뒤에도 큰 조각의 면이 보이도록 수명을 나눈다.
            for (int i = 0; i < 8; i++)
            {
                bool large = i < 4;
                float t = U(age - 1.88f * R(461+i), (large ? 24 : 15) + R(i+12) * 4.84f);
                if (t <= 0 || t >= 1) continue;
                float energy = E(t, 1, large ? .514f : .352f);
                float spin = i * 2.391f + .18f;
                var direction = Arc(spin);
                float distance = (.441f + .275f * R(318+i)) * t * (1.98f - .98f*t);
                var pos = at + direction * distance + Vector3.up * ((.465f+.255f*R(i+114))*t - 1.163f*t*t);
                float span = ((large ? .056f : .029f) + .031f*R(13+i)) * (.47f + .53f * energy);
                var tone = unit.spec.Elite && (i == 1 || i == 5) ? ether : OathBlue;
                Facet(pos, spin + t * 6.17f, span, t + spin, tone, energy * 1.12f);
                float flash = 1 - E(Abs(t - (.387f+.162f*R(i+64))), .014f, .137f);
                Soft(pos, span * 2.836f, tone, .71f * energy);
                if (large) Gleam(pos, .175f, glint, flash * .867f, spin);
            }
        }

        void Orb(Vector3 p,float span,Color tone,float power,float angle,bool glimmer=true)
        {
            if(power<=0)return;
            Soft(p,span*1.17f,tone,.722f*power);
            Sprite(Iris,2,p,span,tone,.923f*power,angle*.34f);
            Soft(p+facing*.008f,span*.415f,glint,.886f*power);
            Sprite(Halo,1,p,span*1.169f,glint,.484f*power,-angle*.23f);
            Soft(p,span*1.79f,tone,.267f*power);
            if(glimmer)Gleam(p+Arc(angle)*span*.37f,span*.617f,glint,.59f*power,-angle);
            Reflect(p,tone,.427f*power,.827f);
        }

        // 지팡이의 작은 보석에 맺힌 빛이 공격 때는 끝에, 회복 때는 왼손에 모인다.
        void StaffLight(KnightPose pose)
        {
            bool aid = pose == KnightPose.Benediction;
            bool bolt = pose == KnightPose.Spark;
            if (!aid && !bolt) return;
            float charge = E(f, 7, 32) * E(f, 63, 51);
            var tip = Vector3.Lerp(unit.Point, unit.Hilt, .049f) + facing * .077f;
            Soft(tip, .159f, aid ? pearl : mageFire, charge * .438f);
            if (aid && !unit.reducedMotion && f > 9 && f < 43)
            {
                var hand = unit.Channel + facing * .091f;
                var middle = (tip + hand) * .5f + unit.Face.forward * .34f;
                float v = E(f, 9, 43);
                Wisp(tip, middle, hand, pearl, .42f, .025f, Max(0, v - .168f), v);
            }
        }

        static readonly Color mageFire = OathBlue;
        static readonly Color spellCore = glint;

        void Spell(bool aid, Vector3 aim)
        {
            if (aid && unit.partner==null) return;
            int give=aid?52:53;
            int hit=unit.take.contacts[0];
            Vector3 start=(unit.focus==Vector3.zero ? unit.Channel : unit.focus)+facing*.092f;
            var ally=unit.partner;
            bool soul=aid && ally.free>.1f;
            var end=aid ? (soul?ally.core:Chest(ally)+facing*.36f) : aim+facing*.083f;
            var colour=aid ? pearl : mageFire;
            float charge=E(f,aid?10:19,give-1);
            float glow=charge*E(f,give+5,give);
            float travel=Clamp01((f-give)/(float)(hit-give));

            if (glow>.001f)
            {
                if(!unit.reducedMotion)
                {
                    for (int i=0;i<4;i++)
                    {
                        float v=Repeat(f*.033f+.25f*i,1);
                        float angle=i*1.571f+f*.058f;
                        var reach=start+Arc(angle)*(.311f+.138f*R(i+32));
                        var curl=start+Arc(angle+.98f)*.297f;
                        Wisp(reach,curl,start,colour,.738f*glow,.032f,Max(0,v-.67f),v);
                    }
                }
                if(aid)
                {
                    float size=.19f+.21f*charge;
                    Sprite(Crest,18,start,size,pearl,.874f*glow,unit.reducedMotion?0:f*.028f);
                    Soft(start,size*.99f,pearl,.742f*glow);
                    Gleam(start,size*.65f,spellCore,.927f*glow,.29f);
                }
                else if(f<give) Orb(start,.114f+.143f*charge,mageFire,glow,f*.095f);
            }
            if(f<give || f>hit+39)return;
            if(aid)
            {
                if (f < hit + 7) Bestow(start, end, travel, f - hit);
                if(soul && f>=hit) Balm(end,f-hit);
            }
            else Shot(start,end,give,hit,travel);
        }

        // 손바닥에서 빛이 풀린 뒤 같은 색 불티가 받는 이의 갑옷에 맺힌다.
        void Bestow(Vector3 palm, Vector3 chest, float travel, int age)
        {
            float send = E(travel, .58f, 0);
            float receive = E(travel, .42f, 1) * E(age, 7, 1);
            Soft(palm, .481f, pearl, .66f * send);
            Soft(chest, .587f, pearl, .431f * receive);
            if (unit.reducedMotion) return;
            Gleam(palm, .233f, ivory, .911f * send, .133f);
            for (int i = 0; i < 6; i++)
            {
                float angle = i * 2.395f;
                var dir = Arc(angle);
                var p = palm + dir * (.077f + .253f * travel) + up * (travel * .286f);
                Soft(p, .042f + .073f * R(318 + i), pearl, send * E(travel, 0, .21f));
                float t = E(travel, .51f + .133f * R(489 + i), 1);
                var mote = chest + dir * (.031f + (1 - t) * .372f);
                Gleam(mote, .089f + .064f * R(712 + i), i % 2 == 0 ? ivory : pearl,
                    S(t * PI) * 1.23f, angle);
            }
        }

        // 베른의 Ignition에서 발사와 가속, 꼬리를 가져온다. 붉은 불과 큰 지면 예고는 쓰지 않는다.
        void Shot(Vector3 start,Vector3 end,int give,int hit,float t)
        {
            int age=f-hit;
            var site=end+facing*.072f;
            float flight=E(f,hit+2,hit-1);
            if(unit.reducedMotion || !globe)
            {
                if(flight>0)Orb(Vector3.Lerp(start,end,t),.259f,mageFire,flight,0,false);
                if(age>=0 && age<9 && unit.At(hit)!=NativeActor.Result.None)
                    Gleam(site,.526f,spellCore,.91f*E(age,9,0),.227f);
                return;
            }

            float s=t*(.52f+.48f*t);
            var velocity=end-start;
            var arc=Vector3.up*.292f+Vector3.Cross(velocity.normalized,Vector3.up)*.054f;
            var centre=start+velocity*s+arc*Sin(PI*s);
            float time=unit.frame/60;
            float span=E(s,0,.32f)*E(s,1,.871f);
            float intensity=E(f,give,give+4);
            if(flight>0)
            {
                litBlade=litSpell=true;
                float radius=Lerp(.258f,.392f,intensity);
                BernInk.Point(globe,centre,radius);
                BernInk.Write(globe,ink,time,flight*(.74f+.117f*intensity),s,3);
                var tangent=velocity+arc*(PI*Cos(PI*s));
                var tail=centre-tangent.normalized*Min(1.081f*span,(centre-start).magnitude);
                float inner=BernInk.Axis(sheen,tail,centre,.219f);
                float outer=BernInk.Axis(coil,tail,centre,.495f);
                BernInk.Write(sheen,ink,time,span*.681f,s,3,inner);
                BernInk.Write(coil,ink,time,span*.707f,s,3,outer);
            }
            if(age<0 || unit.At(hit)==NativeActor.Result.None)return;
            bool hard=unit.At(hit)==NativeActor.Result.Stop;
            Touch(site,velocity,age,BernBurst.Kind.Fire,hard?.389f:.679f,hard);
        }

        void Balm(Vector3 p,float age)
        {
            float w=E(age,0,3)*E(age,39,13);
            if(w<=.01f)return;
            var pt=p+facing*.416f;
            float pulse=E(age,12,1);
            Soft(pt,.724f,pearl,(.349f+.36f*pulse)*w);
            Sprite(Heal,1,pt,.523f+.114f*w,pearl,.987f*w);
            Gleam(pt+up*.031f,.264f,spellCore,(.617f+.342f*pulse)*w,.134f);
            if(unit.reducedMotion)return;
            // 흉갑 아래에서 양옆으로 올라와 쇄골 앞에서 끝나는 작은 치유광.
            for (int i=0;i<2;i++)
            {
                float hand=i==0 ? -1 : 1;
                var root=pt-up*.544f+side*(.061f*hand);
                var mid=pt+side*(.749f*hand)-up*.273f;
                var collar=pt+up*.136f+side*(.148f*hand);
                float t=U(age-i*1.9f,19);
                float rear=Max(0,t-.618f+.618f*E(age,17,31));
                Wisp(root,mid,collar,pearl,.76f*w,.148f,rear,t);
                Wisp(root,mid+side*hand*.083f,collar,ivory,.832f*w,.041f,rear,t);
                if (t>0 && t<1)
                    Gleam(B(root,mid,collar,t),.161f,spellCore,.91f*w,.131f+hand*.246f);
                for (int j=0;j<4;j++)
                {
                    int seed=j*4+27+i;
                    float u=U(age-7*R(seed),22+R(seed+11)*8);
                    var v=pt+side*hand*(.23f+.218f*R(seed+51))+up*(u*.649f-.493f);
                    Gleam(v,.064f+.068f*R(9+seed),pearl,.935f*S(u*PI)*w);
                }
            }
            Reflect(pt,pearl,.517f*w,.908f);
        }
    }
}
