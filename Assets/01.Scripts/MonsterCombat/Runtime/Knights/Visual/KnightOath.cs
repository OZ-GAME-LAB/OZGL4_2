using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace OZGL4.Monsters.Knights.Visual
{
    // 대상 선택과 체력은 전투 슬롯을 유지한다. 발밑 표시는 실제 자세를 따른다.
    public sealed partial class NativeActor
    {
        internal readonly KnightArsenal arsenal;
        internal readonly KnightSpec spec;
        internal KnightPose stance;
        internal KnightArsenal.Take take;
        internal NativeActor partner;
        internal bool warding, pendingBreak, parried;
        internal NativeActor helped;
        internal bool drained;
        internal Vector3 crown, focus;

        // 발목과 발가락 관절 사이의 밑창 중심을 양발에서 구한다.
        // 갑옷이 흩어지면 혼이 떠 있는 자리로 모으되 불꽃의 흔들림을 따라가지 않는다.
        internal Vector3 StanceCenter
        {
            get
            {
                // 기사의 장화 밑창은 발목에서 발가락 관절 쪽으로 약 60% 지점이 중심이다.
                const float sole = .6f;
                var left = Vector3.Lerp(rig[3].position, rig[4].position, sole);
                var right = Vector3.Lerp(rig[7].position, rig[8].position, sole);
                var center = (left + right) * .5f;
                return soulFrame >= 0 ? Vector3.Lerp(center, room.spot, free) : center;
            }
        }

        internal float crack = -1, highlight, mending = -1, claimedAt = -10;
        internal bool reducedMotion;
        // 맞은 위치와 결과를 한 타에만 유지한다. 일반 피격, 방어 관통, 완전 방어, 무효를 분리한다.
        internal enum Result { Flesh, Breach, Stop, None }
        int lastBeat=-1;
        Result contact;
        internal Result At(int beat) => beat==lastBeat ? contact : Result.None;
        internal void Land(int beat,bool hurt,bool guard)
        {
            lastBeat=beat;
            contact=hurt ? guard ? Result.Breach : Result.Flesh : guard ? Result.Stop : Result.None;
            if (soulFrame<0 && hero && take!=null) RefreshCameraFx();
        }

        // 마지막 발이 닿은 뒤에는 맞은 대상이 움직여도 그 자리에서 검을 회수한다.
        Vector3 landingTarget;
        bool planted;
        internal Vector3 StrikePoint => (planted ? landingTarget : destination ?
            destination.position : room.spot+Face.forward*3f)+Vector3.up*1.12f;
        internal bool UnderCover => stance == KnightPose.Intercept;
        internal Vector3 Buckler => props.TryGetValue("L_weapon",out var plate) ?
            plate.transform.TransformPoint(data.shieldBar) + fit.Shield.forward*.134f : fit.Shield.position;
        internal Vector3 Channel => stance==KnightPose.Benediction ?
            LeftFist+Vector3.up*.091f+Face.forward*.094f : Point;
        internal Vector3 Point => carried ? carried.transform.TransformPoint(Vector3.up*edgeLength) : Tip;

        readonly MaterialPropertyBlock lightBlock = new();
        MeshRenderer carried, flecks;
        Transform hitSocket;
        Vector3 hitRest, lastThroat, strikeHips, hipTrack;
        Quaternion[] strikeStart, relaxed;
        Vector2 bend;
        float edgeLength, elapsedFire, lastChange, impactLevel;
        bool lit, closing;
        int pulseFrame = -1;

        MeshRenderer Mount(Transform owner, Mesh mesh, Material material)
        {
            var node = new GameObject(mesh.name,typeof(MeshFilter),typeof(MeshRenderer));
            node.transform.SetParent(owner,false);
            node.GetComponent<MeshFilter>().sharedMesh=mesh;
            var surface=node.GetComponent<MeshRenderer>();
            surface.sharedMaterial=material;
            surface.renderingLayerMask=cinder.renderingLayerMask;
            return surface;
        }

        // 무기의 홈은 처음부터 같은 밝기다. 예고와 타격은 별도 동작과 효과가 맡는다.
        Vector4 Inlay(Weapon arm)
        {
            var motif=arm switch {
                Weapon.Sword => 1, Weapon.Greatsword => 2, Weapon.Spear => 3, _ => 4
            };
            return new Vector4(motif,1f,spec.Elite?1:0,0);
        }

        // 베른의 원본 메시와 표면 결을 그대로 가져와 기사 무기에만 문양을 새긴다.
        Material ForgedBlade(Material source)
        {
            var steel=new Material(data.iron);
            owned.Add(steel);
            steel.SetTexture("_BaseMap",source.GetTexture("_BaseMap"));
            steel.SetTexture("_BumpMap",source.GetTexture("_BumpMap"));
            steel.SetTexture("_MetallicGlossMap",source.GetTexture("_Metal"));
            steel.SetTexture("_GrainMap",grain);
            steel.SetFloat("_BumpScale",.94f);
            steel.SetFloat("_Cull",source.GetFloat("_Cull"));
            steel.SetFloat("_Cutoff",source.GetFloat("_Cutoff"));
            steel.SetVector("_BaseColor",new Vector4(.754f,.754f,.754f,1));
            steel.SetVector("_Wear",new Vector4(.378f,1,1.024f,0));
            var mark=Inlay(spec.Arm);
            mark.w=1;
            steel.SetVector("_Inlay",mark);
            steel.SetColor("_Oath",source.GetColor("_Oath"));
            steel.SetVector("_Alloy",new Vector4(.622f,.651f,.718f,1));
            // 기존 한손검용 문양과 폭 보정은 빼고 금속 표면의 결만 남긴다.
            steel.SetVector("_Panel",new Vector4(.49f,0,0,0));
            steel.SetFloat("_Visibility",1);
            steel.SetFloat("_Phase",0);
            return steel;
        }

        void Equip()
        {
            cinder.sharedMaterial=arsenal.heart;
            // 베른의 불꽃과 불티는 목깃 아래에 나란히 붙는다.
            flecks=Mount(cinder.transform.parent,arsenal.motes,arsenal.wisps);
            flecks.shadowCastingMode=ShadowCastingMode.Off;
            flecks.receiveShadows=false;
            var arm=spec.Arm;
            if (arm!=Weapon.Sword || arsenal.sword.mesh)
            {
                var part=arm switch {
                    Weapon.Sword => arsenal.sword,
                    Weapon.Staff => arsenal.staff, Weapon.Spear => arsenal.spear,
                    _ => arsenal.greatsword
                };
                carried=Mount(fit.Sword,part.mesh,ForgedBlade(part.surface));
                carried.transform.localPosition=barR;
                // 장검만 칼끝이 로컬 -Y다. 손잡이와 날의 축을 베른의 오른손과 같이 맞춘다.
                if (arm==Weapon.Sword) carried.transform.localRotation=Quaternion.Euler(180,0,0);
                var size=arm switch {
                    Weapon.Sword => new Vector3(1.48f,spec.Elite?1.175f:1.061f,1.47f),
                    Weapon.Spear => new Vector3(.94f,spec.Elite?1.056f:1.013f,.935f),
                    Weapon.Staff => new Vector3(.89f,.93f,.89f),
                    _ => new Vector3(spec.Elite?.92f:.815f,.821f,.951f)
                };
                carried.transform.localScale=size;
                edgeLength=part.tip;
                slotMats["Equipped"]=new[]{carried.sharedMaterial};
                skins["Sword"].enabled=false;
            }
            hitSocket=Face.Find("HitPoint");
            if (hitSocket) hitRest=hitSocket.localPosition;
            strikeStart=new Quaternion[rig.Length];
            relaxed=new Quaternion[rig.Length];
            Clip(data.Clip("GotHit"),0);
            for(int j=0;j<rig.Length;j++) relaxed[j]=rig[j].localRotation;
            Clip(data.Clip("Idle"),60);
            // 새 클립은 손가락과 소켓의 원래 파지 자세를 유지한다.
            for(int j=0;j<rig.Length;j++)
            {
                if(arm==Weapon.Staff && j>=24 && j<=38)
                    rig[j].localRotation=Quaternion.Slerp(angles[j],rig[j].localRotation,.16f);
                rest[j]=rig[j].localPosition;
                angles[j]=rig[j].localRotation;
            }
            SetPose((KnightPose)arm);
        }

        internal void SetPose(KnightPose pose, NativeActor other=null)
        {
            partner=other;
            if(pose==KnightPose.Intercept)parried=false;
            if(take!=null && stance==pose) return;
            bool entering=take!=null;
            // 구슬이 깨지며 숙였던 자세에서 바로 잇는다. 같은 반동을 대기 자세의 골반에 다시 얹지 않는다.
            if(entering && stance==KnightPose.Falter && reacting && Time.time-hitStart>.06f)
                EndHit();
            stance=pose;
            take=arsenal[pose];
            swing = pose switch
            {
                KnightPose.Slice => firstCut,
                KnightPose.Cross => returnCut,
                KnightPose.Flurry => tripleCut,
                KnightPose.Thrust => lance,
                KnightPose.ShieldRush => afterShield,
                KnightPose.Cleave => portcullis,
                KnightPose.Spark => ignition,
                KnightPose.Lift => risingCut,
                KnightPose.Short => crossingCut,
                _ => null
            };
            focus=Vector3.zero;
            planted=false;
            lastBeat=-1;
            drained=false;
            if (take.reach>0)
            {
                // 출발과 귀환은 발이 땅을 떠나고 다시 닿는 구간만 쓴다.
                pressed=returned=false;
                StampAt=0;
                while (StampAt<take.contacts[0] && take.stride[StampAt].x<.999f) StampAt++;
                liftOff=0;
                while (liftOff<take.End && take.stride[liftOff+1].x<=0) liftOff++;
                backOff=take.contacts[^1];
                while (backOff<take.End && take.stride[backOff+1].z<=0) backOff++;
                home=backOff;
                while (home<take.End && take.stride[home].z<1) home++;
                liftOff=StepTime(liftOff);
                StampAt=StepTime(StampAt);
                backOff=StepTime(backOff);
                home=StepTime(home);
            }
            System.Array.Clear(cutPose,0,cutPose.Length);
            if(take.contacts.Length>0) RestoreGuard();
            if(entering) BlendFromHere();
        }

        void BlendFromHere()
        {
            lastChange=Time.time;
            closing=true;
            strikeHips=hipTrack;
            foreach(int j in arsenal.bones) strikeStart[j]=rig[j].localRotation;
        }

        // 각 무기의 대기 자세에서 기존 KnightGroggy로 넘어간다. 발과 두 손의 파지는 그대로 둔다.
        // 기절은 실제 명중할 때 시작한다. 엄호 복귀와 구슬이 깨지는 반동은 먼저 마친다.
        bool lowered;
        float lowering=-1, rising=-1;
        const float Stoop=48, Stand=228;

        internal void LowerGuard()
        {
            lowered=true;
            lowering=rising=-1;
        }

        internal void RestoreGuard()
        {
            lowered=false;
            lowering=rising=-1;
        }

        bool StaggerPose(KnightSlot slot)
        {
            if (!lowered) return false;
            var bent=(KnightPose)((int)KnightPose.StaggerSpear+(int)spec.Arm);
            if ((int)bent>=arsenal.takes.Length) { RestoreGuard(); return false; }
            if (lowering<0) lowering=Time.time;
            SetPose(bent);
            float elapsed=(Time.time-lowering)*60;
            float at;
            if (slot.Stunned || elapsed<Stoop)
                at=elapsed<Stoop ? elapsed : Stoop+Repeat(elapsed-Stoop,Stand-Stoop);
            else
            {
                if (rising<0) { rising=Time.time; BlendFromHere(); }
                at=Stand+(Time.time-rising)*60;
                if (at>=take.End) { RestoreGuard(); return false; }
            }
            Frame(at);
            return true;
        }

        internal void AtRest(KnightSlot slot,float clock)
        {
            warding=!lowered && slot.Intent==Move.Cover && !slot.Spent && slot.Cancel.Length==0;
            var pose=slot.Charged || pendingBreak ? KnightPose.Charged : (KnightPose)spec.Arm;
            if(crack>=0 && Time.time-crack<.46f)
            {
                SetPose(KnightPose.Falter);
                Frame((Time.time-crack)*60);
                return;
            }
            if (StaggerPose(slot)) return;
            SetPose(pose);
            Frame(Repeat(clock*60,take.End));
        }

        internal Vector3 CoreAtGuard => Vector3.Lerp(Hilt,Point,.241f);
        internal Vector3 BrokenAt { get; private set; }

        internal void Shatter()
        {
            BrokenAt=CoreAtGuard;
            pendingBreak=false;
            crack=Time.time;
        }

        void Recoil()
        {
            float elapsed=Time.time-hitStart;
            float release=Ease(elapsed,hitRelease,hitRelease+.16f);
            if(release>=1){EndHit();return;}
            float time=PlayerHitStop.PoseTime(elapsed,hitHold,.045f);
            float at=Min(hitCurve?.Evaluate(time)??time,hitClip.length-.001f);
            float force=(1-release)*(1-Ease(time,.37f,.87f));
            Remember();
            // GotHit의 이동 트랙은 골반의 상위 root에도 있다. 접지는 현재 자세와 의상의 반동이 담당한다.
            // 피격이 도중에 끝나도 다음 동작과 원형 표식 사이에 이동량이 남지 않게 한다.
            var origin=rig[0].parent;
            var local=origin.localPosition;
            var facing=origin.localRotation;
            Clip(hitClip,at*60);
            origin.SetLocalPositionAndRotation(local,facing);
            for(int j=0;j<rig.Length;j++)
            {
                var bone=rig[j];
                var rotation=saveQ[j];
                // 2점 파지인 대검은 팔을 따로 꺾지 않고 흉갑의 반동을 두 손에 전달한다.
                float weight=j switch {
                    0 when take.contacts.Length==0 && stance!=KnightPose.Falter && !lowered => 1f,
                    19 or 42 or 43 => UnderCover?.46f:1f,
                    21 or 22 or 23 or 47 or 48 or 50 when spec.Arm!=Weapon.Greatsword =>
                        spec.Arm==Weapon.Spear?.32f:spec.Arm==Weapon.Staff?.41f:.57f,
                    _ => 0
                };
                if(weight>0)
                {
                    var offset=bone.localRotation*Quaternion.Inverse(relaxed[j]);
                    var target=Quaternion.Slerp(Quaternion.identity,offset,weight*force)*rotation;
                    rotation=Quaternion.Slerp(hitFrom[j],target,Ease(time,0,.052f));
                }
                bone.SetLocalPositionAndRotation(saveP[j],rotation);
            }
            // 엄호와 돌진 중에는 피격 직전 위치에 두 발을 고정하지 않는다.
            if(take.contacts.Length!=0 || stance==KnightPose.Falter || lowered)
                wardrobe.Recoil(-1,0);
            else
                wardrobe.Recoil(at/hitClip.length,force*Ease(time,0,.06f)*.69f);
        }

        // 가로축은 전투 프레임, 세로축은 원본 자세 프레임이다. 기울기가 구간별 재생 배율이다.
        // 두 베기 모두 45에서 칼날과 피해가 만난다. 직후의 짧은 감속을 지나면 검의 관성으로 이어진다.
        static readonly AnimationCurve risingCut = new(
            new Keyframe(0, 0, 0.84f, 0.84f),
            new Keyframe(9f, 8.11f, 1.03f, 1.03f),
            new Keyframe(22f, 24.51f, 1.32f, 1.32f),
            new Keyframe(29f, 32.49f, 0.681f, 0.681f),
            new Keyframe(35f, 35.22f, 0.358f, 0.358f),
            new Keyframe(39f, 37.27f, 0.784f, 0.784f),
            new Keyframe(42f, 40.51f, 1.296f, 1.296f),
            new Keyframe(45f, 45f, 1.566f, 0.119f),
            new Keyframe(47.55f, 45.581f, 0.414f, 0.414f),
            new Keyframe(52f, 48.73f, 0.896f, 0.896f),
            new Keyframe(58f, 54.34f, 0.882f, 0.882f),
            new Keyframe(67f, 62.24f, 0.974f, 0.974f),
            new Keyframe(82f, 80.12f, 1.287f, 1.287f),
            new Keyframe(96f, 96.73f, 0.996f, 0.996f),
            new Keyframe(108f, 108f, 0.906f, 0.906f));

        static readonly AnimationCurve crossingCut = new(
            new Keyframe(0, 0, 0.916f, 0.916f),
            new Keyframe(12f, 11.45f, 1.14f, 1.14f),
            new Keyframe(24f, 26.63f, 1.1f, 1.1f),
            new Keyframe(31f, 32.12f, 0.524f, 0.524f),
            new Keyframe(37f, 35.15f, 0.564f, 0.564f),
            new Keyframe(40f, 37.56f, 1.095f, 1.095f),
            new Keyframe(45f, 45f, 1.639f, 0.138f),
            new Keyframe(47.66f, 45.74f, 0.481f, 0.481f),
            new Keyframe(55f, 52.11f, 0.891f, 0.891f),
            new Keyframe(63f, 57.75f, 0.786f, 0.786f),
            new Keyframe(75f, 70.22f, 1.158f, 1.158f),
            new Keyframe(90f, 89.41f, 1.19f, 1.19f),
            new Keyframe(99f, 99.34f, 1.033f, 1.033f),
            new Keyframe(107f, 107f, 0.93f, 0.93f));

        // 베른의 Outward, Inward, Jab을 옮긴 자세에 원본의 가속과 회수 리듬을 맞춘다.
        // 칼이 닿는 33, 69, 104프레임은 고정하고 되베기 직후에는 어깨가 칼을 따라갈 시간을 둔다.
        static Keyframe AtSpeed(float frame, float sample, float speed)
            => new(frame, sample, speed, speed);

        static AnimationCurve SwordStroke(int cuts)
        {
            var timing = new AnimationCurve(
                AtSpeed(0, 0, 1.14f), AtSpeed(12, 13.16f, 1.046f),
                AtSpeed(23, 22.42f, .705f), AtSpeed(27, 25.92f, 1.068f),
                new Keyframe(33, 33, 1.047f, .491f),
                AtSpeed(37, 35.98f, .941f), AtSpeed(44, 43.66f, 1.122f));
            if (cuts == 1)
            {
                timing.AddKey(AtSpeed(88, 88, .905f));
                return timing;
            }
            timing.AddKey(AtSpeed(52, 52, .986f));
            timing.AddKey(AtSpeed(59, 58.19f, .86f));
            timing.AddKey(AtSpeed(65, 64.58f, 1.169f));
            timing.AddKey(new Keyframe(69, 69, .93f, .52f));
            timing.AddKey(AtSpeed(73, 72.31f, 1.04f));
            timing.AddKey(AtSpeed(78, 76.53f, .72f));
            timing.AddKey(AtSpeed(86, 85, 1.22f));
            if (cuts == 2)
            {
                timing.AddKey(AtSpeed(96, 96, 1));
                timing.AddKey(AtSpeed(122, 122, 1));
            }
            else
            {
                timing.AddKey(AtSpeed(96, 96.78f, .937f));
                timing.AddKey(AtSpeed(100, 99.71f, .736f));
                timing.AddKey(new Keyframe(104, 104, 1.203f, .528f));
                timing.AddKey(AtSpeed(110, 109, 1.094f));
                timing.AddKey(AtSpeed(122, 122, 1));
                timing.AddKey(AtSpeed(157, 157, 1));
            }
            return timing;
        }

        static readonly AnimationCurve firstCut = SwordStroke(1);
        static readonly AnimationCurve returnCut = SwordStroke(2);
        static readonly AnimationCurve tripleCut = SwordStroke(3);

        // 베른의 찌르기는 겨눈 다음에 전진한다. 방패를 드는 동안은 원래 시각을 쓴다.
        static readonly AnimationCurve lance = new(
            AtSpeed(0,0,1.03f), AtSpeed(17,18.27f,1.06f), AtSpeed(29,29.16f,.81f),
            AtSpeed(38,36.88f,.88f), new Keyframe(45,45,1.19f,.49f),
            AtSpeed(49,47.98f,1.011f), AtSpeed(59,58.97f,1.026f), AtSpeed(104,104,1));
        static readonly AnimationCurve afterShield = new(
            AtSpeed(0,0,1), AtSpeed(52,52,1), AtSpeed(64,64.94f,.84f), AtSpeed(71,69.86f,.903f),
            new Keyframe(78,78,1.19f,.49f), AtSpeed(82,80.98f,1.011f),
            AtSpeed(92,92,1), AtSpeed(132,132,1));

        // Portcullis의 무게는 어깨에서 내려오는 구간과 바닥에서 날을 다시 드는 구간에 나눈다.
        static readonly AnimationCurve portcullis = new(
            AtSpeed(0,0,.84f), AtSpeed(16,17.45f,1.25f), AtSpeed(29,30.32f,.73f),
            AtSpeed(38,36.24f,.761f), AtSpeed(44,42.37f,1.245f),
            new Keyframe(49,49,1.336f,.29f), AtSpeed(54,51.843f,.795f),
            AtSpeed(62,59.02f,1.036f), AtSpeed(84,84,1.056f), AtSpeed(122,122,1));
        // 불이 지팡이에서 떨어지는 시점과 모험가에게 닿는 시점은 유지한다.
        static readonly AnimationCurve ignition = new(
            AtSpeed(0,0,1), AtSpeed(19,21.1f,1.062f), AtSpeed(33,33.66f,.736f),
            AtSpeed(42,40.82f,.96f), AtSpeed(53,53,1.11f), AtSpeed(61,61.55f,.99f),
            AtSpeed(68,68,1), AtSpeed(103,103,1));

        AnimationCurve swing;
        int StepTime(int sample)
        {
            // 검을 빼고 다시 딛는 소리와 흙먼지도 같은 곡선에 맞춘다.
            if (swing == null) return sample;
            int a = 0, b = take.End;
            while (a < b)
            {
                int middle = (a + b) / 2;
                if (swing.Evaluate(middle) < sample) a = middle + 1;
                else b = middle;
            }
            return a;
        }

        int liftOff, backOff, home;
        internal int LiftOff => liftOff;
        internal int BackOff => backOff;
        internal int Home => home;
        internal int StampAt { get; private set; }
        internal Vector3 Heel { get; private set; }
        internal Vector3 HomeHeel { get; private set; }
        bool pressed, returned;

        // 발이 닿은 첫 지점을 기억한다. 다음 발이나 몸의 반동이 흙먼지를 끌고 가지 않게 한다.
        void Footprint()
        {
            if (take.reach<=0 || reducedMotion || !effects || UnderCover) return;
            if ((!pressed && frame>=StampAt) || (!returned && frame>=home))
            {
                var boot=rig[3].position.y<=rig[7].position.y ? rig[3] : rig[7];
                var at=boot.position;
                if (spec.Arm==Weapon.Greatsword && frame<home)
                {
                    // 두 발이 모두 닿을 때에는 앞쪽 장화의 코에서 흙이 밀린다.
                    int first=Vector3.Dot(rig[3].position-rig[7].position, Face.forward)>0 ? 3 : 7;
                    at=Vector3.Lerp(rig[first].position,rig[first+1].position,.69f);
                }
                at.y=room.Alt(at);
                if (frame>=home) { HomeHeel=at; returned=true; }
                else { Heel=at; pressed=true; }
            }
        }
        internal float smokeAge;
        internal float smokeSize;
        internal Vector3 smokePoint;
        internal bool returning;

        // 갑옷 아래에서만 안개가 풀린다. 칼이 닿기 전과 두 발이 돌아온 뒤에는 전신이 보여야 한다.
        void StepSmoke(Vector3 step)
        {
            fade=smokeAge=0;
            if (!effects || reducedMotion || take.reach<=0 || step.sqrMagnitude<.49f) return;

            returning=frame>=backOff-2;
            float air=InverseLerp(backOff,home,frame);
            if (returning)
            {
                fade=.287f*Window(air,.025f,.344f,.472f,.897f);
                smokeAge=InverseLerp(backOff-2,home+3,frame);
                smokePoint=room.spot+step-Face.forward*.119f;
                smokePoint.y=room.Alt(smokePoint);
                smokeSize=veilScale*.963f;
            }
            else
            {
                smokeAge=InverseLerp(liftOff-1,Min(liftOff+21,take.contacts[0]-6),frame);
                smokePoint=room.spot;
                smokePoint.y=room.Alt(smokePoint);
                smokeSize=veilScale*.809f;
            }
        }

        // 발이 떨어질 때 동료를 보고, 두 발이 닿기 전에 방패 면을 공격자 쪽으로 세운다.
        // 발을 딛고 기다리는 구간에는 움직이는 공격자를 따라 골반을 다시 돌리지 않는다.
        void CoverTurn(Vector3 gap,Vector3 front,Vector3 side)
        {
            if (gap.sqrMagnitude<.01f) return;
            var toAlly=Quaternion.LookRotation(gap);
            var look=Quaternion.Slerp(room.heading,toAlly,.79f);
            var brace=Quaternion.Slerp(Quaternion.LookRotation(front),toAlly,.452f);
            var outStep=Quaternion.Slerp(room.heading,look,Ease(frame,1.5f,7.22f));
            var planted=Quaternion.Slerp(outStep,brace,Ease(frame,7.22f,11.85f));
            Face.rotation=Quaternion.Slerp(planted,room.heading,Ease(frame,22,40.55f));

            var up=Vector3.up;
            float raised=Window(frame,5.3f,11.33f,22,36);
            var normal=front-side*.398f;
            float aim=Vector3.SignedAngle(Face.forward,normal,up)*raised;
            rig[21].rotation=Quaternion.AngleAxis(aim*.27f,up)*rig[21].rotation;
            rig[23].rotation=Quaternion.AngleAxis(aim*.73f,up)*rig[23].rotation;
        }

        void Present(float value)
        {
            frame=Clamp(value,0,take.End);
            // 판정과 효과가 보는 시계는 그대로 둔다. 전신과 양손, 이동은 같은 시간의 자세를 쓴다.
            float at = swing == null || reducedMotion ? frame : Clamp(swing.Evaluate(frame),0,take.End);
            int a=Min((int)at,take.End-1), b=a+1;
            float t=at-a;
            var stride=Vector3.Lerp(take.stride[a],take.stride[b],t);
            bool moving=take.contacts.Length>0;
            float blend=closing ? Ease(Time.time-lastChange,0,UnderCover?.052f:.105f) : 1;
            if(blend>=1)closing=false;
            // 대기 방향은 전투에 들어올 때의 위치로 고정한다. 모험가의 이동은 따라보지 않는다.
            Face.SetLocalPositionAndRotation(restPos,restRot);
            hipTrack=Vector3.Lerp(strikeHips,Vector3.Lerp(take.hips[a],take.hips[b],t),blend);
            // 베른처럼 동작 줄이기에서는 발과 두 손의 파지를 고정한다. 각 타격의 상체 자세만 살짝 취한다.
            bool quiet = reducedMotion && moving && (take.reach > 0 || UnderCover);
            int sample = 0;
            float accent = 0;
            if (quiet)
            {
                hipTrack = strikeHips;
                foreach (int beat in take.contacts)
                {
                    float weight = Window(frame, beat - 17, beat, beat + 2, beat + 18);
                    if (weight <= accent) continue;
                    accent = weight;
                    sample = beat;
                }
            }
            int width=arsenal.bones.Length;
            for(int index=0;index<width;index++)
            {
                int j=arsenal.bones[index];
                Quaternion q;
                if (quiet)
                {
                    q = strikeStart[j];
                    if (accent > 0 && j is 19 or 42 or 43)
                    {
                        var target = take.joints[sample * width + index];
                        float angle = Min(j == 19 ? 7f : 3f, Quaternion.Angle(q, target) * .125f);
                        q = Quaternion.RotateTowards(q, target, angle * accent);
                    }
                }
                else q=Quaternion.Slerp(take.joints[a*width+index],take.joints[b*width+index],t);
                rig[j].SetLocalPositionAndRotation(j==0?hipTrack:rest[j],
                    closing ? Quaternion.Slerp(strikeStart[j],q,blend) : q);
            }
            Vector3 step=Vector3.zero;
            if (destination && moving && !reducedMotion)
            {
                if (UnderCover && partner!=null)
                {
                    var aim=partner.room.spot;
                    // 무기의 사거리만큼 앞으로 나오는 모험가와 겹치지 않도록 대열을 기준으로 선다.
                    var front=partner.room.heading*Vector3.forward;
                    var right=Vector3.Cross(Vector3.up,front);
                    var side=right*Sign(Vector3.Dot(room.spot-aim,right));
                    var gap=Vector3.ProjectOnPlane(aim-room.spot,Vector3.up);
                    float lane=InverseLerp(3.17f,5.69f,gap.magnitude);
                    // 검을 올려 둔 동료의 구슬을 가리지 않도록 방패가 대열보다 반 보 먼저 나간다.
                    float blade=partner.spec.Arm==Weapon.Greatsword ? Ease(stride.x,.16f,.91f) : 0;
                    step=gap+side*(1.073f+.079f*blade)+front*(.501f+.184f*blade+lane*4.72f*(1-stride.x));
                    CoverTurn(gap,front,side);
                }
                else if(take.reach>0)
                {
                    if (!planted && stride.x>=.974f)
                    {
                        landingTarget=destination.position;
                        planted=true;
                    }
                    var delta=Vector3.ProjectOnPlane((planted?landingTarget:destination.position)-room.spot,Vector3.up);
                    float reach=take.reach*(spec.Elite?1.05f:1);
                    float bash=stance==KnightPose.ShieldRush ? 1-Ease(frame,46,65) : 0;
                    reach-=1.073f*bash;
                    step=delta.normalized*Max(0,delta.magnitude-reach)+Face.right*(.192f*bash);
                }
            }
            Face.position+=step*stride.x;
            rig[0].position-=Vector3.ProjectOnPlane(model.transform.position-Face.position,Vector3.up);
            var leading=(rig[3].position+rig[7].position)*.5f;
            float floor=room.Alt(leading);
            baseHere.y=floor;
            Face.position+=Vector3.up*(floor-model.transform.position.y+(reducedMotion?0:stride.y));
            if(hitSocket)
            {
                hitSocket.localPosition=hitRest;
                if(UnderCover)hitSocket.position=Vector3.Lerp(hitSocket.position,fit.Shield.position,stride.x);
            }
            impactLevel=0;
            foreach(int beat in take.contacts)
                impactLevel=Max(impactLevel,Window(frame,beat-7,beat,beat+1,beat+11));
            if(UnderCover && !parried)impactLevel*=.27f;
            StepSmoke(step);
            attackSample=!quiet && stride.x>0 ? (stride.z>0?112+stride.z*28:stride.x*62) : -1;
            skillSample=-1;
            skillForce=light=impactLevel;
            swordPhase=0;
            if (reacting && soulFrame<0)
            {
                // 발을 고정하며 옮긴 골반만큼 다음 자세의 출발점도 옮긴다.
                var oldHips=rig[0].localPosition;
                Recoil();
                hipTrack+=rig[0].localPosition-oldHips;
            }
            if (spec.Arm==Weapon.Staff && moving && focus==Vector3.zero &&
                frame>=(stance==KnightPose.Spark?53:52))
                focus=Channel;
            int ix=FloorToInt(frame);
            if(moving && ix<cutPose.Length)
                cutPose[ix]=new CutPose{grip=Hilt,tip=Point,edge=fit.Sword.right,valid=true};
            soleLow=Min(rig[3].position.y,rig[7].position.y)-floor;
            Refresh(frame);
            if (moving) Footprint();
            if (soulFrame<0) RefreshCameraFx();
        }

        // 베른이 쓰는 혼불 원본 두 장을 그대로 쓴다. 동작에 따라 기울기와 목깃의 반사광만 조절한다.
        void Hearth(float opacity, bool loose=false)
        {
            var plume=cinder.transform;
            var throat=rig[19];
            var neck=throat.TransformPoint(gear.mouth);
            var q=throat.rotation*gear.collar;
            var upright=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(q*Vector3.up,Vector3.up),.63f)*q;
            if(pulseFrame!=Time.frameCount)
            {
                pulseFrame=Time.frameCount;
                elapsedFire+=Time.deltaTime;
                var delta=lit ? Quaternion.Inverse(upright)*(throat.position-lastThroat) : Vector3.zero;
                lit=true;
                lastThroat=throat.position;
                var lean=Vector2.ClampMagnitude(-new Vector2(delta.x,delta.z)*1.4f,.169f);
                bend=reducedMotion?Vector2.zero:Vector2.Lerp(bend,lean,1-Exp(-Time.deltaTime*12));
            }
            float hot=Clamp01(Max(highlight,impactLevel*.49f));
            if(!loose && lowered && lowering>=0)
                opacity*=1-.226f*Window(frame,3,28,Stand+2,take.End);

            // 베른의 평상시 DrawHeart와 동일한 불꽃, 깃의 기준점과 광량을 사용한다.
            // 각성·소환 동작은 보스만 쓰고, 쓰러진 뒤에는 영혼 연출에서 위치를 받는다.
            float flame=1.065f+.195f*hot;
            const float mouthY=.299f-.428f*.627f;
            var hipScale=wardrobe.Scale;
            // KnightCinder.Show에서 목깃을 맞춘 뒤 기준 크기를 계산해야 첫 프레임부터 불티가 줄어들지 않는다.
            float collarScale=plume.parent.lossyScale.y;
            flecks.transform.localScale=Vector3.one*(hipScale/collarScale);
            if(!loose)
            {
                var size=new Vector3(.567f*(1.06f+.081f*hot),.627f*1.08f,.567f)*(hipScale*flame);
                plume.localScale=size/collarScale;
                plume.SetPositionAndRotation(neck+upright*Vector3.up*(.428f*size.y),upright);
            }
            var hearthBase=loose ? plume.position-upright*Vector3.up*(.428f*plume.lossyScale.y) : neck;
            flecks.transform.SetPositionAndRotation(hearthBase+q*Vector3.up*((.029f-mouthY)*hipScale),q);
            crown=plume.position;
            lightBlock.Clear();
            lightBlock.SetVector("_Lift",new Vector4(bend.x*.35f,bend.y*.35f,bend.x,bend.y));
            lightBlock.SetFloat("_Heat",hot);
            lightBlock.SetFloat("_Veil",0);
            lightBlock.SetFloat("_Fade",opacity);
            lightBlock.SetFloat("_SampleTime",elapsedFire);
            cinder.SetPropertyBlock(lightBlock);
            lightBlock.Clear();
            lightBlock.SetFloat("_SampleTime",elapsedFire);
            lightBlock.SetFloat("_Intensity",opacity*(.795f+.22f*hot));
            flecks.SetPropertyBlock(lightBlock);
            flecks.enabled=cinder.enabled && opacity>0;
            if(lamp)
            {
                lamp.color=new Color(1,.574f,.19f);
                float shimmer=reducedMotion ? 0 : .5f+.5f*Sin(elapsedFire*3.67f+Sin(1.871f*elapsedFire));
                lamp.intensity=(1.15f+.295f*shimmer+.376f*hot)*flame*opacity;
                lamp.range=loose ? hipScale*1.16f : .64f;
                lamp.transform.position=hearthBase+q*(new Vector3(0,.136f-mouthY,.015f)*hipScale);
            }
        }
    }
}
