using System.Collections.Generic;
using UnityEngine;

namespace OZGL4.Monsters
{
    // 부위 크기를 바꿔도 실제 발과 꼬리의 위치를 사용한다. 바닥 높이로 콜라이더를 옮기지 않는다.
    internal sealed partial class FishmanStance
    {
        readonly ChaTierView stage;
        readonly Transform pivot, hips, spine, left, right, tail;
        readonly MonsterEntrance entrance;
        readonly Transform[] joints;
        readonly float ratio, scale, start;
        readonly List<Vector3> vertices = new();
        FootMesh[] soles;
        readonly List<(SkinnedMeshRenderer part, int key, float rest, float guard, float inhale)> inflation = new();
        internal bool Royal;
        internal float SideFan = 1;
        float lastFan;
        float spread, breath, bristle;
        SkinnedMeshRenderer quills;
        MaterialPropertyBlock sheen;
        Color pearl;
        static readonly int Glint = Shader.PropertyToID("_EmissionColor");
        int fillIndex, backIndex, sideIndex;
        Vector3 leftBase, rightBase, hipBase;
        float hipHeading;
        Quaternion leftBasis, rightBasis;
        Quaternion leftThigh, rightThigh, leftKnee, rightKnee;
        bool hasBase;
        internal float Stride { get; set; }
        Transform crest;
        Vector3 crestBase, crestScale;
        float crestRoot;

        // 공통 피격은 재생 그대로 둔다. 피격이 끝난 뒤에만 발을 앞뒤로 다시 짚는다.
        struct Foot
        {
            public Vector3 position;
            public Quaternion rotation;
            public Foot(Transform foot) { position = foot.position; rotation = foot.rotation; }
            public Foot Step(Foot target, float phase, float arc)
            {
                float t = Mathf.SmoothStep(0, 1, phase);
                float travel = Vector3.ProjectOnPlane(target.position-position, Vector3.up).magnitude;
                float lift = arc>0 ? Mathf.Min(arc,travel*.25f)*Mathf.SmoothStep(0,1,Mathf.InverseLerp(arc*1.4f,arc*4.2f,travel)) : 0;
                return new Foot {
                    position = Vector3.Lerp(position, target.position, t) + Vector3.up * (4f*t*(1f-t)*lift),
                    rotation = Quaternion.Slerp(rotation, target.rotation, t)
                };
            }
        }

        // 등장 자세와 기본 자세를 관절마다 섞은 뒤에도 착지점이 땅 밑으로 들어가지 않도록 한다.
        Foot arrivalLeft, arrivalRight;
        bool landing;
        internal void BeforeLanding(float progress)
        {
            landing = hasBase && progress > .20f && progress < .62f;
            if (!landing) return;
            arrivalLeft = new Foot(left);
            arrivalRight = new Foot(right);
        }

        internal void AfterLanding()
        {
            if (!landing) return;
            landing = false;
            Vector3 StepTo(Transform foot, Foot stable)
            {
                var goal = stable.position;
                var height = (foot.position.y - goal.y) / scale;
                float weight = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.001f, .18f, height));
                goal.y = Mathf.Max(goal.y,foot.position.y);
                return Vector3.Lerp(foot.position, goal, weight);
            }
            var a = StepTo(left, arrivalLeft);
            var b = StepTo(right, arrivalRight);
            if ((a-left.position).sqrMagnitude + (b-right.position).sqrMagnitude < 1e-9f) return;
            hips.position -= pivot.up * Mathf.Max(KneeRoom(left,a),KneeRoom(right,b));
            MonsterFooting.Bend(left,a, left.position.y <= arrivalLeft.position.y + .002f ? arrivalLeft.rotation : left.rotation);
            MonsterFooting.Bend(right,b, right.position.y <= arrivalRight.position.y + .002f ? arrivalRight.rotation : right.rotation);
        }

        // 대기 중 받쳤던 뒷다리의 축 비틀림만 풀고, 발 위치와 발등 방향은 공통 피격을 따른다.
        Quaternion lastShin, leftHock, rightHock;
        bool hadSupport;
        float previousSpearBeat = -200;
        Quaternion previousSpearShin;
        internal void ReleaseTwist(bool held, bool lettingGo, float blend)
        {
            if (held)
            {
                hadSupport = true;
                lastShin = right.parent.rotation;
                return;
            }
            if (!lettingGo || blend <= 0) hadSupport = false;
            if (!hadSupport) return;
            var knee = right.parent;
            var sole = right.rotation;
            var axis = right.position - knee.position;
            var rest = lastShin;
            var aligned = Quaternion.FromToRotation(rest * (Quaternion.Inverse(knee.rotation) * axis), axis) * rest;
            knee.rotation = Quaternion.Slerp(knee.rotation, aligned, blend);
            right.rotation = sole;
        }

        Foot plantedLeft, plantedRight, fromLeft, fromRight;
        Quaternion[] lastPose;
        Vector3 fromHip;
        bool standing, recovering;
        float hitTime;

        internal void Recover(bool reacting, bool free, float idle, bool direct = false, bool anchor = false, bool shift = false, bool rush = false)
        {
            if (!free || !hasBase || stage.PlayingEntrances)
            {
                recovering = false;
                return;
            }
            if (reacting)
            {
                // 직접 이어가는 동작은 정지 자세가 한번도 완성되지 않았어도 현재 발과 관절을 보존한다.
                if (!standing && !direct) return;
                lastPose ??= new Quaternion[joints.Length];
                for (int i=0; i<joints.Length; ++i) lastPose[i] = joints[i].localRotation;
                fromHip = hips.position;
                fromLeft = new Foot(left);
                fromRight = new Foot(right);
                recovering = true;
                hitTime = Time.time;
                return;
            }
            float age = Time.time - hitTime;
            if (recovering && age < (shift ? .39f : rush ? .29f : .25f))
            {
                float blend = Mathf.SmoothStep(0, 1, age / .224f);
                // 피격에서 시작할 때만 발을 하나씩 거둔다. 원래 위치에서 출발할 때는 보정하지 않는다.
                var a = rush ? fromLeft.Step(new Foot(left), Mathf.InverseLerp(.005f,.247f,age),.027f*scale) :
                    shift ? ReturnFoot(fromLeft, left, true) : direct ? fromLeft.Step(new Foot(left), age / .179f, anchor ? 0 : .009f * scale)
                    : fromLeft.Step(plantedLeft, age / .123f, .064f * scale);
                var b = rush ? fromRight.Step(new Foot(right),Mathf.InverseLerp(.012f,.253f,age),0) :
                    shift ? ReturnFoot(fromRight, right, false) : direct ? fromRight.Step(new Foot(right), age / .21f, anchor ? .012f * scale : 0)
                    : fromRight.Step(plantedRight, Mathf.InverseLerp(.124f, .25f, age), .056f * scale);
                for (int i=0; i<joints.Length; ++i)
                    joints[i].localRotation = Quaternion.Slerp(lastPose[i],joints[i].localRotation,blend);
                hips.position = Vector3.Lerp(fromHip,hips.position,blend);
                if (UseSteps && measured) return;
                if (rush)
                    hips.position -= pivot.up*(.035f*scale*FishmanMotion.Beat(age,.048f,.150f,.254f));
                if (shift)
                {
                    float settle = FishmanMotion.Beat(age,.068f,.207f,.335f);
                    hips.position -= pivot.up * (.035f * settle * scale);
                }
                hips.position -= pivot.up * Mathf.Max(KneeRoom(left,a.position),KneeRoom(right,b.position));
                MonsterFooting.Bend(left,a.position,a.rotation);
                MonsterFooting.Bend(right,b.position,b.rotation);
                return;
            }
            Foot ReturnFoot(Foot start, Transform end, bool leading)
            {
                float phase = leading ? Mathf.InverseLerp(.026f,.241f,age) : Mathf.InverseLerp(.193f,.382f,age);
                var goal = new Foot(end);
                float travel = Vector3.ProjectOnPlane(goal.position - start.position, pivot.up).magnitude;
                float effort = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.05f, .21f, travel/scale));
                var step = start.Step(goal, phase, (leading ? .042f : .049f) * scale);
                float roll = FishmanMotion.Beat(phase,.12f,.31f,.55f) * 5 - FishmanMotion.Beat(phase,.34f,.56f,.82f) * 3;
                step.rotation = Quaternion.AngleAxis(roll * effort, pivot.right) * step.rotation;
                return step;
            }
            recovering = false;
            if (idle < .999f) return;
            plantedLeft = new Foot(left);
            plantedRight = new Foot(right);
            standing = true;
        }
        static readonly int Tint = Shader.PropertyToID("_BaseColor");
        readonly List<(MeshRenderer part, int index, MaterialPropertyBlock original)> gear = new();

        // 작은 쿼터뷰에서 나뭇결과 무기 면이 지형에 묻힐 때 기존 재질의 노출만 조절한다.
        public void ExposeGear(Transform model, float stops)
        {
            if (stops == 0) return;
            var values = new MaterialPropertyBlock();
            float gain = Mathf.Pow(2, stops);
            foreach (var part in model.GetComponentsInChildren<MeshRenderer>())
            {
                if (!part.enabled || (part.name != "Handguard" && part.name != "Tool" && part.name != "Reef coral")) continue;
                var materials = part.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var mat = materials[i];
                    if (!mat || !mat.HasProperty(Tint)) continue;
                    MaterialPropertyBlock original = null;
                    if (part.HasPropertyBlock())
                    {
                        original = new MaterialPropertyBlock();
                        part.GetPropertyBlock(original, i);
                    }
                    gear.Add((part, i, original));
                    part.GetPropertyBlock(values, i);
                    Color tint = mat.GetColor(Tint).linear;
                    values.SetColor(Tint, new Color(tint.r * gain, tint.g * gain, tint.b * gain, tint.a).gamma);
                    part.SetPropertyBlock(values, i);
                }
            }
        }

        public void ResetDisplay()
        {
            Spread(0);
            foreach (var (part, index, original) in gear)
                if (part) part.SetPropertyBlock(original, index);
            gear.Clear();
        }

        // 호흡과 방어에 맞춰 배와 옷, 목주머니와 가시가 함께 팽창한다.
        // 발 대신 등과 어깨가 닿는 짧은 구간만 사용한다. 충돌과 복귀는 기존의 몸통 동작이다.
        SkinnedMeshRenderer[] shellParts;
        Transform shellChest, shellHead, shellRight, shellLeft;
        readonly Transform[] fin=new Transform[10];
        Vector3[] crestVertices;
        Mesh shellSample;
        internal void BindShell(Transform model)
        {
            // 전복될 때마다 지면을 바꿀 수 있는 부위만 읽는다.
            var all=model.GetComponentsInChildren<SkinnedMeshRenderer>();
            shellParts=System.Array.FindAll(all, skin => skin.name is "Body" or "Nails" or "Skirt" or "Spikes" or "Puffer quills");
            if(shellParts.Length==0) shellParts=all;
            foreach (var bone in model.GetComponentsInChildren<Transform>())
            {
                switch(bone.name)
                {
                    case "Spine2": shellChest=bone; break;
                    case "Head": shellHead=bone; break;
                    case "LeftHand": shellLeft=bone; break;
                    case "RightHand": shellRight=bone; break;
                    case "Tail_base": fin[0]=bone; break;
                }
                if (bone.name.StartsWith("Tail") && int.TryParse(bone.name.Substring(4),out int n) && n>0 && n<fin.Length) fin[n]=bone;
            }
            if (crest && crest.TryGetComponent(out MeshFilter filter) && filter.sharedMesh.isReadable)
                crestVertices=filter.sharedMesh.vertices;
        }

        readonly Vector3[] restFin = new Vector3[9];
        void TailSweep(float age, float brace,Vector3 side,Vector3 up,Vector3 ahead)
        {
            if (brace<=0f) return;
            for (int i=0;i<fin.Length-1;i++)
                if (fin[i] && fin[i+1]) restFin[i]=(fin[i+1].position-fin[i].position).normalized;
            for (int i=0;i<fin.Length-1;i++)
            {
                if (!fin[i] || !fin[i+1]) continue;
                // 짧은 등 위로 꼬리를 세우지 않고 옆구리를 따라 둥글게 만다.
                // 끝마디는 뿌리가 움직인 다음에 풀린다. 꼬리 길이와 비늘의 원래 크기는 유지한다.
                float u=i/8f;
                float follow = Mathf.SmoothStep(0,1,Mathf.InverseLerp(-35.7f-6.8f*u,-24-8.75f*u,age))
                    * Mathf.SmoothStep(0,1,Mathf.InverseLerp(11.8f+11.6f*u,1+9f*u,age));
                float lag = FishmanMotion.Beat(age,-9,-2,6)-FishmanMotion.Beat(age,2,8,16);
                float angle=(10f+i*25.7f+6.3f*u*lag)*Mathf.Deg2Rad;
                var curve = -ahead*Mathf.Cos(angle)+up*Mathf.Sin(angle)
                    -side*(1.17f*Mathf.Max(.024f,1-1.20f*u)+.042f*u*lag);
                var toward = restFin[i];
                var pass = (-side*(.46f+.44f*u)-ahead*.74f + up*(.78f*u-.29f)).normalized;
                var ray=Vector3.Slerp(Vector3.Slerp(toward,pass,follow),Vector3.Slerp(pass,curve.normalized,follow),follow);
                fin[i].rotation=Quaternion.FromToRotation(fin[i+1].position-fin[i].position,ray)*fin[i].rotation;
            }
        }

        Vector3 leftRollHinge, rightRollHinge;
        float lastTuck=float.PositiveInfinity;
        internal Vector3 ShellPad {get;private set;}
        internal float ShellGap {get;private set;}
        internal float ShellPitch {get;private set;}
        internal Vector3 ShellCenter => hips && shellChest
            ? Vector3.Lerp(hips.position,shellChest.position,.48f) : pivot.position+Vector3.up*.63f;
        internal void RollShell(float age, float intensity, float brace, float air)
        {
            if (age<=-44 || age>=21 || !shellChest || !shellHead || !shellRight || !shellLeft || !hips || !shellSample || intensity<=0)
            {
                Spread(brace, air, .81f * brace);
                return;
            }
            var side=pivot.right; var ahead=pivot.forward; var up=Vector3.up;
            float size=Mathf.Abs(pivot.lossyScale.y);
            float Rise(float start, float end) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,age));
            float fold=Rise(-43,-25)*(1-Rise(4,16))*intensity;
            float coil=Rise(-41,-24)*(1-Rise(2,14))*intensity;
            float stride=Mathf.InverseLerp(-34f,0,age);
            float arc=stride*stride*(2.32f-1.32f*stride);
            float hit=FishmanMotion.Beat(age,-5,1.5f,7);
            float pitch=438f*arc + 6*FishmanMotion.Beat(age,-.25f,1.6f,5)
                - 87f*Rise(1.6f,12)+9*Rise(12,21);
            ShellPitch = pitch * Mathf.Deg2Rad;
            // 몸을 먼저 말고 부딪히기 직전까지 가시를 세운다. 땅에 내려설 때는 접혀 있다.
            float swell = Mathf.Clamp01(.66f * fold + .30f * FishmanMotion.Beat(age, -15, 0, 12));
            float spines = Rise(-20, -4) * (1 - Rise(4, 16));
            Spread(Mathf.Max(brace, swell), air, Mathf.Max(.81f * brace, spines));
            var origin=hips.position;
            var target=origin+up*size*.091f+ahead*size*.034f;
            var chestAim=(up*.89f+ahead*.46f+side*.067f*FishmanMotion.Beat(age,-7,1,10)).normalized;
            var point=Quaternion.FromToRotation(shellChest.position-origin,chestAim);
            hips.rotation=Quaternion.Slerp(Quaternion.identity,point,fold)*hips.rotation;
            shellHead.rotation=Quaternion.AngleAxis(49*fold + 4*hit,side)*shellHead.rotation;
            // 몸과 함께 도는 무릎은 서 있는 방향 대신 허벅지에 대한 굽힘 축을 유지한다.
            bool begin=age<lastTuck || age<-40;
            lastTuck=age;
            void Fold(Transform link,Vector3 offset,Vector3 pole,float alpha,bool support=false)
            {
                var top=link.parent.parent; var bottom=link.parent;
                var start=top.localRotation;var next=bottom.localRotation;
                var rest=link.localRotation;
                var a=bottom.position-top.position;
                var b=link.position-bottom.position;
                var origNormal=Vector3.Cross(a,b);
                var originalTop=top.rotation;
                var originalLower=bottom.rotation;
                bool reset=support && (begin || (link==left ? leftRollHinge : rightRollHinge).sqrMagnitude<.01f);
                if(reset && origNormal.sqrMagnitude>.0001f)
                {
                    var normal=top.InverseTransformDirection(origNormal.normalized);
                    if(link==left) leftRollHinge=normal;
                    else rightRollHinge=normal;
                }
                MonsterFooting.Bend(link,origin+offset*size,link.rotation,pole);
                var hinge=link==left ? leftRollHinge:rightRollHinge;
                if(support && hinge.sqrMagnitude>.01f)
                {
                    var stride=bottom.position-top.position;
                    var shin=link.position-bottom.position;
                    var axis=Vector3.Cross(stride,shin);
                    if(axis.sqrMagnitude>.0001f)
                    {
                        var delta=Quaternion.LookRotation(stride,axis)
                            *Quaternion.Inverse(Quaternion.LookRotation(a,originalTop*hinge));
                        var targetLower=Quaternion.FromToRotation(delta*b,shin)*delta*originalLower;
                        var weight=Mathf.SmoothStep(0,1,alpha)*.88f;
                        var saved=bottom.rotation;
                        top.rotation=Quaternion.Slerp(top.rotation,delta*originalTop,weight);
                        bottom.rotation=Quaternion.Slerp(saved,targetLower,weight);
                    }
                }
                top.localRotation=Quaternion.Slerp(start,top.localRotation,alpha);
                bottom.localRotation=Quaternion.Slerp(next,bottom.localRotation,alpha);
                link.localRotation=rest;
            }
            void FoldSide(Transform hand,Transform foot,float sign)
            {
                var flank=sign*side;
                Fold(hand,flank*.182f+ahead*.397f+up*.064f, flank-up*.87f-ahead*.04f,fold);
                float catchUp=FishmanMotion.Beat(age,2,8,14);
                float strideFoot=Mathf.Clamp01(coil+sign*.125f*catchUp);
                Fold(foot,flank*.214f-ahead*.040f-up*.314f, ahead+flank*.497f-up*.13f,strideFoot,true);
            }
            FoldSide(shellLeft,left,-1);
            FoldSide(shellRight,right,1);
            TailSweep(age,Rise(-43,-38)*(1-Rise(20,21)),side,up,ahead);
            hips.RotateAround(target,side,pitch);
            float lean=FishmanMotion.Beat(age,-35,-19,-6)+1.69f*FishmanMotion.Beat(age,-12,1,15);
            hips.RotateAround(target,ahead,16*lean);
            float bottom=float.PositiveInfinity;
            var low=origin;
            void Measure(Matrix4x4 matrix,Vector3 v)
            {
                float h=matrix.m10*v.x+matrix.m11*v.y+matrix.m12*v.z+matrix.m13;
                if (h>=bottom) return;
                low=matrix.MultiplyPoint3x4(v);bottom=h;
            }
            foreach(var skin in shellParts)
            {
                if (!skin || !skin.enabled || !skin.gameObject.activeInHierarchy) continue;
                skin.BakeMesh(shellSample,true);
                shellSample.GetVertices(vertices);
                var matrix=skin.transform.localToWorldMatrix;
                for(int n=0;n<vertices.Count;n++) Measure(matrix,vertices[n]);
            }
            if (crest && crestVertices!=null)
            {
                var matrix=crest.localToWorldMatrix;
                for (int n=0;n<crestVertices.Length;n++) Measure(matrix,crestVertices[n]);
            }
            if (!float.IsFinite(bottom)) return;
            float floor=stage.GroundAt(low);
            // 구르기 구간에는 골반 대신 흉곽과 골반 사이 체적 중심으로 높이를 잡는다.
            float center=.52f*hips.position.y+.45f*shellChest.position.y+.03f*shellHead.position.y;
            float travel=FishmanMotion.Beat(age,-16,-6.6f,0);
            float bounce=FishmanMotion.Beat(age,.4f,8,15);
            float height=(.704f+.052f*travel-.052f*hit+.24f*Rise(.3f,12)+.068f*bounce)*size;
            float arcLift=Mathf.Max(0,height+bottom-center);
            float lunge=(1-Rise(10,14))*Rise(-32,-25);
            arcLift*=lunge;
            ShellPad=Vector3.Lerp(hips.position,low,.34f);
            ShellPad=new Vector3(ShellPad.x,floor,ShellPad.z);
            ShellGap=arcLift;
            // 말아 넣은 다리가 몸보다 먼저 바닥을 긁지 않게 회전 궤적 안에서 발을 띄운다.
            if (UseSteps)
                arcLift += size * (.148f * FishmanMotion.Beat(age,-37,-31,-24)
                    + .101f * FishmanMotion.Beat(age,-10,-5.5f,-1)
                    + .070f * FishmanMotion.Beat(age,4,8,14));
            float correction=floor-bottom+arcLift;
            hips.position+=up*correction;
        }

        public void BindGuard(Transform model)
        {
            // 기존 산호 장식도 밑동을 축으로 천천히 세우고 눕힌다.
            foreach (var part in model.GetComponentsInChildren<MeshFilter>())
                if (part.name == "Reef coral" && part.sharedMesh)
                {
                    crest = part.transform;
                    crestBase = crest.localPosition;
                    crestScale = crest.localScale;
                    crestRoot = part.sharedMesh.bounds.min.y;
                    break;
                }
            foreach (var part in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (part.name == "Puffer quills" && part.sharedMesh)
                {
                    fillIndex = part.sharedMesh.GetBlendShapeIndex("Inflate");
                    backIndex = part.sharedMesh.GetBlendShapeIndex("Back");
                    sideIndex = part.sharedMesh.GetBlendShapeIndex("Sides");
                    if (fillIndex >= 0 && backIndex >= 0 && sideIndex >= 0) quills = part;
                    if (Royal && quills && part.sharedMaterial && part.sharedMaterial.HasProperty(Glint))
                    {
                        sheen = new MaterialPropertyBlock();
                        pearl = part.sharedMaterial.GetColor(Glint);
                    }
                    part.enabled = false;
                    continue;
                }
                if (!part.enabled || !part.sharedMesh) continue;
                var mesh = part.sharedMesh;
                for (int i = 0; i < mesh.blendShapeCount; i++)
                {
                    var key = mesh.GetBlendShapeName(i);
                    string shape = key[(key.LastIndexOf('_') + 1)..];
                    float peak = shape switch
                    {
                        "ShoalFit.Puffer" => Royal ? 99 : 91,
                        "BellySizePlus" => Royal ? 93 : 85,
                        "HeadSpikesPlus" => Royal ? 99 : 84,
                        "ShoulderSpikesPlus" => Royal ? 92 : 78,
                        "ArmSpikesPlus" => 73,
                        "ThroatSize" => 82,
                        "BellySizeMinus" or "HeadSpikesMinus" or "ShoulderSpikesMinus" or "ArmSpikesMinus" => 0,
                        _ => -1
                    };
                    float original = part.GetBlendShapeWeight(i);
                    float rise = shape switch
                    {
                        "ShoalFit.Puffer" => 6.5f,
                        "ThroatSize" => 9,
                        "BellySizePlus" => 10,
                        _ => 0
                    };
                    if (peak >= 0 && original != peak) inflation.Add((part, i, original, peak, rise));
                }
            }
            BindShell(model);
        }

        public void Spread(float progress, float inhale = 0, float spines = 0)
        {
            bool fanMoved = SideFan != lastFan;
            lastFan = SideFan;
            if (spread == progress && breath == inhale && bristle == spines && !fanMoved) return;
            bool raising = spread != progress;
            spread = progress;
            breath = inhale;
            float weight = Mathf.SmoothStep(0, 1, progress);
            if (quills && (raising || bristle != spines || fanMoved))
            {
                // 등에서 옆구리 순으로 펴고 닫는다. 밑동은 부풀어 오른 피부와 같은 뼈를 따른다.
                bool open = spines > 0;
                if (open || quills.enabled)
                {
                    quills.SetBlendShapeWeight(fillIndex, open ? 100 * weight : 0);
                    float sides = SideFan * Mathf.InverseLerp(.12f, 1, spines);
                    quills.SetBlendShapeWeight(backIndex, (Royal ? 118 : 100) * spines);
                    quills.SetBlendShapeWeight(sideIndex, (Royal ? 136 : 100) * sides);
                    if (sheen != null)
                    {
                        // 끝에만 빛이 닿는 원래 발광 지도를 따른다. 두 겹을 세웠을 때 옆 가시가 먼저 보인다.
                        quills.GetPropertyBlock(sheen);
                        var edge = Color.Lerp(pearl, new Color(1.49f,3.23f,3.78f,1), .46f*sides);
                        sheen.SetColor(Glint, edge * (1 + .21f * spines + .47f * sides));
                        quills.SetPropertyBlock(sheen);
                    }
                }
                if (quills.enabled != open) quills.enabled = open;
            }
            bristle = spines;
            if (crest && raising)
            {
                var s = crestScale;
                s.y *= 1 + .19f * weight;
                crest.localScale = s;
                crest.localPosition = crestBase + crest.localRotation * Vector3.up * ((crestScale.y - s.y) * crestRoot);
            }
            foreach (var (part, key, rest, guard, rise) in inflation)
                if (part && (raising || rise > 0))
                    part.SetBlendShapeWeight(key, Mathf.Lerp(rest + inhale * rise, guard, weight));
        }

        sealed class FootMesh
        {
            public readonly SkinnedMeshRenderer skin;
            public readonly List<int> left = new(), right = new(), tail = new();

            public FootMesh(SkinnedMeshRenderer skin, Transform l, Transform r, Transform t)
            {
                this.skin = skin;
                var bones = skin.bones;
                var regions = new List<int>[bones.Length];
                for (int i = 0; i < bones.Length; i++)
                {
                    var bone = bones[i];
                    if (!bone) continue;
                    if (bone.IsChildOf(l)) regions[i] = left;
                    else if (bone.IsChildOf(r)) regions[i] = right;
                    else if (t && bone.IsChildOf(t)) regions[i] = tail;
                }
                var weights = skin.sharedMesh.boneWeights;
                for (int i = 0; i < weights.Length; i++)
                    regions[weights[i].boneIndex0]?.Add(i);
            }
        }

        internal bool TryGetFooting(out Vector3 a, out Vector3 b)
        {
            a = b = default;
            if (!left || !right || !stage) return false;
            a = left.position;
            b = right.position;
            a.y = stage.GroundAt(a);
            b.y = stage.GroundAt(b);
            return true;
        }

        internal FishmanStance(ChaTierView stage, MonsterAppearance view, int slot)
        {
            this.stage = stage;
            pivot = view.Facing;
            var model = view.Model.transform;
            if (!view.TryGetComponent<MonsterSpeedProfile>(out var profile)) return;
            entrance = profile.entrance;
            if (!entrance) return;
            joints = entrance.Bind(model);
            if (joints == null) return;
            hips = joints[0];
            foreach (var bone in joints)
            {
                switch (bone.name)
                {
                    case "LeftFoot": left = bone; break;
                    case "RightFoot": right = bone; break;
                    case "Tail_base": tail = bone; break;
                    case "Spine1": spine = bone; break;
                }
            }
            scale = Mathf.Abs(model.lossyScale.y);
            ratio = scale / entrance.modelScale;
            start = Time.time - slot * .47f;
        }

        // 첫 대기 자세에 잰 발목과 발끝의 중간을 쓴다. 공격·회피 중에 든 발은 따라가지 않는다.
        internal Vector3 StanceCenter
        {
            get
            {
                if (!hasBase) return pivot.position;
                var ankles = pivot.TransformPoint((leftBase + rightBase) * .5f);
                if (!measured || scale <= 0f) return ankles;
                // ReadPads에서 읽은 양발의 평균 길이에서 스킨 배율을 한 번 풀고 절반만 전진한다.
                var toes = (leadPad.toe + rearPad.toe) * (.25f / scale);
                toes.y = 0f;
                return ankles + pivot.rotation * toes;
            }
        }

        // 등장 끝에서 쓰던 손, 발, 골반을 다음 행동의 기준으로 유지한다.
        void Stand(float weight)
        {
            if (weight <= 0) return;
            int last = entrance.samples.Length - 1;
            Vector3 origin = pivot.position - pivot.rotation * (entrance.samples[last].offset * ratio);
            entrance.SamplePose(joints, pivot, origin, ratio, last, weight, out _, out _);
            if (Stride > 0)
            {
                var open = (pivot.forward - pivot.right * .59f) * (Stride * weight * scale);
                MonsterFooting.Bend(left, left.position + open, left.rotation);
                MonsterFooting.Bend(right, right.position - open, right.rotation);
            }
            // 체형마다 다른 착지 보폭을 기준으로 한다. 슬롯 좌표나 월드 방향은 저장하지 않는다.
            if (!hasBase && weight >= .9999f)
            {
                leftBase = pivot.InverseTransformPoint(left.position);
                rightBase = pivot.InverseTransformPoint(right.position);
                hipBase = pivot.InverseTransformPoint(hips.position);
                hipHeading = HipHeading();
                var inverse = Quaternion.Inverse(pivot.rotation);
                leftBasis = inverse * left.rotation;
                rightBasis = inverse * right.rotation;
                leftThigh = inverse * left.parent.parent.rotation;
                rightThigh = inverse * right.parent.parent.rotation;
                leftKnee = left.parent.localRotation;
                rightKnee = right.parent.localRotation;
                leftHock = left.localRotation;
                rightHock = right.localRotation;
                hasBase = true;
            }
            float phase = (Time.time - start) * 2.35f;
            if (spine) spine.localRotation *= Quaternion.Euler(1.6f * Mathf.Sin(phase) * weight, 0, 0);
            if (tail) tail.localRotation *= Quaternion.Euler(0, 4f * Mathf.Sin(phase * .73f) * weight, 0);
        }

        // 두 발을 싣고 있는 예고 자세에서는 상체만 다음 동작을 준비한다.
        // 원래 클립과 착지 보폭의 차이를 골반에서 먼저 받아 무릎이 펴지지 않게 한다.
        static float KneeRoom(Transform foot, Vector3 target)
        {
            var knee = foot.parent;
            var thigh = knee.parent;
            float reach = (Vector3.Distance(thigh.position, knee.position)
                         + Vector3.Distance(knee.position, foot.position)) * .986f;
            var delta = thigh.position - target;
            float vertical = Mathf.Sqrt(Mathf.Max(0, reach * reach - delta.x * delta.x - delta.z * delta.z));
            return Mathf.Clamp(delta.y - vertical, 0f, reach * .18f);
        }

        void Brace(Vector2 support, float cast)
        {
            if (!hasBase || support == Vector2.zero) return;
            var l = pivot.TransformPoint(leftBase);
            var r = pivot.TransformPoint(rightBase);
            // 관절을 억지로 늘이거나 손에서 출발하는 투사체를 앞뒤로 밀지 않는다.
            float drop = Mathf.Max(KneeRoom(left, l) * support.x, KneeRoom(right, r) * support.y);
            if (drop > 0) hips.position -= pivot.up * drop;
            if (cast > 0 && support == Vector2.one)
            {
                // 같은 지지 자세에서만 착지한 다리의 비틀림을 기준으로 삼는다.
                // 이미 편 다리를 반복해서 풀면 무릎이 앞으로 향해도 종아리가 축을 따라 뒤집힌다.
                left.parent.parent.rotation = pivot.rotation * leftThigh;
                left.parent.localRotation = leftKnee;
                right.parent.parent.rotation = pivot.rotation * rightThigh;
                right.parent.localRotation = rightKnee;
                MonsterFooting.Bend(left, l, pivot.rotation * leftBasis, pivot.forward - pivot.right * .56f);
                MonsterFooting.Bend(right, r, pivot.rotation * rightBasis, pivot.forward + pivot.right * .43f);
                return;
            }
            if (support.x > 0)
                MonsterFooting.Bend(left, Vector3.Lerp(left.position, l, support.x),
                    Quaternion.Slerp(left.rotation, pivot.rotation * leftBasis, support.x));
            if (support.y > 0)
                MonsterFooting.Bend(right, Vector3.Lerp(right.position, r, support.y),
                    Quaternion.Slerp(right.rotation, pivot.rotation * rightBasis, support.y));
        }

        // 무릎이 안쪽으로 넘어온 채 클립을 바꿀 때만 굽힘 방향을 발 앞쪽으로 유도한다.
        void Guide(Transform ankle, float side, float hold)
        {
            if (hold <= 0) return;
            var knee = ankle.parent;
            var axis = ankle.position - knee.parent.position;
            var natural = Vector3.ProjectOnPlane(knee.position - knee.parent.position, axis).normalized;
            var forward = Vector3.ProjectOnPlane(pivot.forward + pivot.right * side, axis).normalized;
            var pole = Vector3.Lerp(natural, forward, .78f * hold);
            MonsterFooting.Bend(ankle, ankle.position, ankle.rotation, pole);
        }

        // 발끝 회전과 발목의 전후 이동을 같이 푼다. 보폭이 끝나기 전에 다리가 다 펴지지 않도록 한다.
        void Roll(Transform ankle, float pitch, float rise, float reach, float side, float influence)
        {
            var turn = Quaternion.AngleAxis(pitch, pivot.right);
            var toe = (pivot.forward * .21f - pivot.up * .135f) * scale;
            var target = ankle.position + toe - turn * toe + (pivot.up * rise + pivot.forward * reach) * scale;
            var knee = ankle.parent;
            var upper = knee.position - knee.parent.position;
            var normal = Vector3.Lerp(upper.normalized, pivot.forward + pivot.right * side, influence);
            MonsterFooting.Bend(ankle, target, turn * ankle.rotation, normal);
        }

        // 돌진 뒤 짧게 뒷발을 당겨 딛고, 앞발을 넘긴 뒤 발끝으로 밀어낸다.
        float SpearStep(Vector2 progress, out float air)
        {
            float at = progress.x;
            float rush = FishmanMotion.Beat(at, -54, -45, -34);
            float back = FishmanMotion.Beat(at, 22, 36, 54);
            air = Mathf.Max(rush, back);
            if (rush > 0)
            {
                Roll(left, -7f * rush + 8f * back, .12f * rush + .073f * back,
                    .14f * rush - .08f * back, -.54f, air);
                Roll(right, 14f * rush - 5f * back, .048f * rush + .094f * back,
                    -.13f * rush - .063f * back, .5f, air);
                return air;
            }
            if (at <= -34 || at >= 68) return 0;
            float blend = Mathf.SmoothStep(0, 1, Mathf.Min((at+34)/9, (25-at)/6));
            float Rearward(Transform foot, float z) =>
                (progress.y + z - Vector3.Dot(foot.position - pivot.position, pivot.forward) / scale) * blend;

            float gather = FishmanMotion.Beat(at,-29,-24,-19);
            float pass = FishmanMotion.Beat(at, -26, -16, -6);
            float press = FishmanMotion.Beat(at, -9, 0, 11);
            // 충격을 받은 뒤 골반이 먼저 빠지는 구간은 앞발의 힘을 빼고 짧게 도로 딛는다.
            float catchStep = FishmanMotion.Beat(at, 4, 12, 21);
            float advance = Mathf.SmoothStep(-.244f, .201f, (at + 23) / 13)
                          - Mathf.SmoothStep(0, .16f, (at - 6) / 13);
            float follow = Mathf.SmoothStep(-.494f, -.367f, (at + 33) / 13)
                         + Mathf.SmoothStep(0, .124f, (at + 15) / 12);
            float rock = FishmanMotion.Beat(at,-4,7,18);
            float plant=Mathf.SmoothStep(0,1,Mathf.Min((at+34)/13,(24-at)/10));
            if(plant>0)
            {
                Set(left,true);
                Set(right,false);
            }
            void Set(Transform foot,bool leading)
            {
                var current=pivot.InverseTransformPoint(foot.position);
                var goal=pivot.TransformPoint(new Vector3(leading?-.27f:.236f,(leading?leftBase:rightBase).y,current.z));
                var start=Vector3.Lerp(foot.position,goal,plant);
                var rotation=Quaternion.Slerp(foot.rotation,pivot.rotation*(leading?leftBasis:rightBasis),plant);
                foot.parent.parent.rotation=Quaternion.Slerp(foot.parent.parent.rotation,pivot.rotation*(leading?leftThigh:rightThigh),plant);
                foot.parent.localRotation=Quaternion.Slerp(foot.parent.localRotation,leading?leftKnee:rightKnee,plant);
                MonsterFooting.Bend(foot,start,rotation,pivot.forward+pivot.right*(leading?-.51f:.49f));
            }
            Roll(left, -7f*pass + 8f*rock + 4f*catchStep, .108f*pass+.012f*catchStep,
                Rearward(left, advance), -.56f, blend);
            Roll(right, 12f * gather + 15f * press, .003f * gather, Rearward(right, follow), .49f, blend);
            if (at > 6 && at < 68 && hasBase)
            {
                float Smooth(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,at));
                float mix=Smooth(6,18)*(1-Smooth(45,63));
                float push=FishmanMotion.Beat(at,11,23,33);
                float shift=FishmanMotion.Beat(at,19,36,51);
                float catchFoot=FishmanMotion.Beat(at,39,50,62);
                float face=Smooth(33,50);
                float recover=Smooth(44,63);
                float swing=FishmanMotion.Beat(at,14,26,48);
                float rear=FishmanMotion.Beat(at,26,37,48);
                float cushion=FishmanMotion.Beat(at,44,53,65);
                var seat=new Vector3(.035f+.026f*push-.034f*rear+.015f*cushion,
                    .711f-.055f*push+.089f*shift-.057f*catchFoot+.107f*recover,
                    -.066f-.099f*push-.064f*shift+.088f*face+.094f*recover);
                var lf=Vector3.Lerp(new Vector3(-.29f,leftBase.y,.187f),leftBase,face);
                var rf=Vector3.Lerp(new Vector3(.252f,rightBase.y,-.24f),rightBase,face);
                lf.z-=.121f*swing;
                lf.y+=.085f*swing;
                rf.z+=.07f*push-.082f*rear;
                rf.y+=.071f*rear;
                rf.y+=.013f*cushion;
                rf.z+=.017f*cushion;
                var footA=Vector3.Lerp(left.position,pivot.TransformPoint(lf),mix);
                var footB=Vector3.Lerp(right.position,pivot.TransformPoint(rf),mix);
                hips.position=Vector3.Lerp(hips.position,pivot.TransformPoint(seat),mix);
                hips.position-=pivot.up*Mathf.Max(KneeRoom(left,footA),KneeRoom(right,footB))*mix;
                DrawBack(left,footA,true,-6*swing+9*rear-4*catchFoot);
                DrawBack(right,footB,false,12*push-6*rear+5*catchFoot);
                void DrawBack(Transform leg,Vector3 goal,bool front,float pitch)
                {
                    var sole=front?leftBasis:rightBasis;
                    var orientation=Quaternion.AngleAxis(pitch,pivot.right)*pivot.rotation*sole;
                    if (!front)
                        orientation=Quaternion.AngleAxis(-6*cushion,pivot.up)*Quaternion.AngleAxis(7*cushion,pivot.right)*orientation;
                    var r=Quaternion.Slerp(leg.rotation,orientation,mix);
                    var authored=leg.parent.position-leg.parent.parent.position;
                    var normal=pivot.forward+pivot.right*(front?-.54f:.50f);
                    var destination=goal-leg.parent.parent.position;
                    var axis=Vector3.ProjectOnPlane(authored,destination);
                    var guide=Vector3.ProjectOnPlane(normal,destination);
                    var kneeHint=Vector3.Slerp(axis.normalized,guide.normalized,mix);
                    leg.parent.parent.rotation=Quaternion.Slerp(leg.parent.parent.rotation,pivot.rotation*(front?leftThigh:rightThigh),mix);
                    leg.parent.localRotation=Quaternion.Slerp(leg.parent.localRotation,front?leftKnee:rightKnee,mix);
                    MonsterFooting.Bend(leg,goal,r,kneeHint);
                    float effort=front ? 0 : Smooth(39,49)*(1-Smooth(52,64));
                    if (effort>0)
                    {
                        var ankle=leg.rotation;
                        var baseKnee=ankle*Quaternion.Inverse(front?leftHock:rightHock);
                        var twist=Quaternion.FromToRotation(baseKnee*leg.localPosition,leg.position-leg.parent.position);
                        leg.parent.rotation=Quaternion.Slerp(leg.parent.rotation,twist*baseKnee,effort*.46f);
                        leg.rotation=ankle;
                    }
                }
                return Mathf.Max(swing,rear);
            }
            return Mathf.Max(Mathf.Max(pass, gather), catchStep);
        }

        // 작살은 한 손이 방패를 든다. 찌르는 쪽 발을 먼저 밀고, 왼발로 멈춘 뒤에만 한 번 더 체중을 옮긴다.
        float HarpoonStep(Vector2 progress, float second, out float air)
        {
            float first = progress.x;
            float last = first - second;
            float launch = FishmanMotion.Beat(first, -47, -35, -22);
            float retreat = second > 0 ? FishmanMotion.Beat(last, 29, 45, 57)
                                       : FishmanMotion.Beat(last, 38, 51, 68);
            air = Mathf.Max(launch, retreat);
            float impact = FishmanMotion.Beat(first, -8, 1, 9);
            if (second > 0) impact += FishmanMotion.Beat(last, -8, 1, 10);
            float lead = FishmanMotion.Beat(first, -34, -18, -6);
            float catchUp = FishmanMotion.Beat(first, -15, -8, -1);
            float reset = second > 0 ? FishmanMotion.Beat(first, 3, 13, 23) : 0;
            float stepIn = second > 0 ? FishmanMotion.Beat(last, -22, -13, -4) : 0;
            float load = FishmanMotion.Beat(last, 7, 18, 31);
            float heel = Mathf.Max(lead, Mathf.Max(stepIn, load));
            float sway = Mathf.Max(catchUp, reset);
            float mix = Mathf.SmoothStep(0, 1, Mathf.Min((first + 31)/12, (29 - last)/10));
            float Advance(Transform foot, float depth) =>
                (progress.y + depth - Vector3.Dot(foot.position - pivot.position, pivot.forward) / scale) * mix;
            float front = Mathf.SmoothStep(-.235f,.202f,(first+27)/21);
            if (second>0) front += Mathf.SmoothStep(0,.057f,(last+22)/18);
            front -= Mathf.SmoothStep(0,.13f,(last-6)/20);
            float rear = Mathf.SmoothStep(-.54f,-.268f,(first+15)/14);
            if (second>0) rear -= Mathf.SmoothStep(0,.10f,(first-7)/16);
            float follow = FishmanMotion.Beat(first,-8,1,14);
            if (second>0) follow += FishmanMotion.Beat(last,-9,1,13);
            rear += .061f * follow;
            float home = last - (second>0 ? 0f : 9f);
            float returnWeight = Mathf.SmoothStep(0,1,Mathf.Min((home-15)/12,(79-home)/19));
            float active = Mathf.Max(air, mix);
            if (active>0)
            {
                // 기울인 골반에서 들어오는 정강이의 장축 회전이 발목에 전해지지 않게 한다.
                float hold = Mathf.SmoothStep(0,1,Mathf.Min((first+46)/19,((second>0?57f:68f)-last)/10));
                if (hold>0)
                {
                    GuideLeg(left,true);
                    GuideLeg(right,false);
                }
                void GuideLeg(Transform foot,bool leadSide)
                {
                    var pos = foot.position;
                    var basis = pivot.rotation * (leadSide ? leftBasis : rightBasis);
                    var rotation = Quaternion.Slerp(foot.rotation,basis,hold);
                    foot.parent.parent.rotation = Quaternion.Slerp(foot.parent.parent.rotation,pivot.rotation*(leadSide?leftThigh:rightThigh),hold);
                    foot.parent.localRotation = Quaternion.Slerp(foot.parent.localRotation,leadSide?leftKnee:rightKnee,hold);
                    MonsterFooting.Bend(foot,pos,rotation,pivot.forward+pivot.right*(leadSide?-.53f:.5f));
                }
                Roll(left, -7*launch + 7*retreat - 5*lead - 4*stepIn + 13*load,
                    .077f*launch + .050f*retreat + .074f*lead + .064f*stepIn + .008f*load,
                    Advance(left,front) + .084f*launch - .15f*retreat, -.53f, active);
                Roll(right, 13*launch - 6*retreat + 12*impact + 7*sway,
                    .059f*launch + .128f*retreat + .057f*catchUp + .051f*reset,
                    Advance(right,rear) - .085f*launch + .080f*retreat, .49f, active);
            }
            if (returnWeight > 0)
            {
                // 뒤로 밀 때 정지할 자리부터 고정하지 않는다. 양발의 간격을 되찾은 뒤에 발을 내린다.
                float Beat(float a, float b, float c) => FishmanMotion.Beat(home,a,b,c);
                float Dip(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,home));
                float leave = Dip(24,38);
                float arrive = Dip(40,57);
                float stand = Dip(55,73);
                float kick = Beat(22,32,41);
                float catching = Beat(49,56,68);
                float hop = Beat(24,42,57);
                float liftStep = Beat(25,35,49);
                float footPush = Beat(29,45,59);
                air = Mathf.Max(air,hop);
                var center = new Vector3(.03f-.043f*liftStep+.01f*stand,
                  .702f-.067f*kick+.091f*hop-.055f*catching+.153f*stand,
                  -.017f+.064f*kick+.031f*arrive+.24f*stand);
                var leftGoal = Vector3.Lerp(new Vector3(-.303f,leftBase.y,.106f),leftBase,arrive);
                leftGoal.y += .119f*liftStep+.025f*catching;
                leftGoal.z -= .096f*hop;
                var rightGoal = Vector3.Lerp(new Vector3(.356f,rightBase.y,-.352f),rightBase,arrive);
                rightGoal.y += .108f*footPush;
                rightGoal.z += .08f*leave*(1-arrive);
                Follow(center,leftGoal,rightGoal);
                void Follow(Vector3 hipsTarget,Vector3 lf,Vector3 rf)
                {
                    var a = left.position;
                    var b = right.position;
                    hips.position=Vector3.Lerp(hips.position,pivot.TransformPoint(hipsTarget),returnWeight);
                    var leftTarget=Vector3.Lerp(a,pivot.TransformPoint(lf),returnWeight);
                    var rightTarget=Vector3.Lerp(b,pivot.TransformPoint(rf),returnWeight);
                    hips.position-=pivot.up*Mathf.Max(KneeRoom(left,leftTarget),KneeRoom(right,rightTarget))*returnWeight;
                    void Footstep(Transform foot,Vector3 target,bool lead)
                    {
                        var basis=pivot.rotation*(lead ? leftBasis : rightBasis);
                        float pitch = lead? -7*liftStep+11*footPush-6*catching:11*kick-6*liftStep+8*catching;
                        var rot=Quaternion.Slerp(foot.rotation,Quaternion.AngleAxis(pitch,pivot.right)*basis,returnWeight);
                        var axis=target-foot.parent.parent.position;
                        var pole=Vector3.ProjectOnPlane(foot.parent.position-foot.parent.parent.position,axis);
                        var aim=Vector3.ProjectOnPlane(pivot.forward+pivot.right*(lead?-.51f:.53f),axis);
                        var guide=Vector3.Slerp(pole.normalized,aim.normalized,returnWeight);
                        foot.parent.parent.rotation=Quaternion.Slerp(foot.parent.parent.rotation,pivot.rotation*(lead?leftThigh:rightThigh),returnWeight);
                        foot.parent.localRotation=Quaternion.Slerp(foot.parent.localRotation,lead?leftKnee:rightKnee,returnWeight);
                        MonsterFooting.Bend(foot,target,rot,guide);
                    }
                    Footstep(left,leftTarget,true);
                    Footstep(right,rightTarget,false);
                }
            }
            return Mathf.Max(air, Mathf.Max(heel, sway));
        }

        float HipHeading()
        {
            var across = right.parent.parent.position - left.parent.parent.position;
            return Vector3.SignedAngle(pivot.right, Vector3.ProjectOnPlane(across, pivot.up), pivot.up);
        }

        // 양쪽 회복 클립의 골반 선회만 풀고, 웅크렸다 펴는 박자와 척추부터 손끝까지의 동작은 살린다.
        void HoldRitual(float weight)
        {
            if (!hasBase || weight <= 0) return;
            float yaw = Mathf.DeltaAngle(HipHeading(), hipHeading);
            hips.rotation = Quaternion.AngleAxis(yaw * weight, pivot.up) * hips.rotation;
            var p = pivot.InverseTransformPoint(hips.position);
            var delta = p - hipBase;
            var center = hipBase + Vector3.Scale(delta, new Vector3(.11f, .39f, .09f));
            hips.position = pivot.TransformPoint(Vector3.Lerp(p, center, weight));
        }

        // 작은 방패를 든 채 내지르는 공격. 앞발이 먼저 착지하고 뒷발이 따라온다.
        float DriveStep(Vector2 phase, out float air, bool shield)
        {
            float frame = phase.x;
            float rise = FishmanMotion.Beat(frame, -32, -17, 2);
            float back = FishmanMotion.Beat(frame, 17, 32, 46);
            float pass = FishmanMotion.Beat(frame, shield ? -28 : -22, -11, -2);
            float spring = FishmanMotion.Beat(frame,-9,1,16);
            float step = FishmanMotion.Beat(frame, 3, 14, 24);
            if (shield)
            {
                rise = FishmanMotion.Beat(frame,-37,-24,-14);
                spring = FishmanMotion.Beat(frame,-12,0,13);
                back = FishmanMotion.Beat(frame,19,31,44);
            }
            air = Mathf.Max(rise, back) * .81f;
            float weight = Mathf.Min(Mathf.SmoothStep(0, 1, shield ? (frame+44)/10 : (frame + 36) / 10),
                Mathf.SmoothStep(0, 1, shield ? (64-frame)/15 : (60 - frame) / 24));
            if (weight <= 0) return 0;
            float reach = .114f * rise + .052f * pass - .09f * back;
            float Shift(bool front)
            {
                var foot = front ? left : right;
                var hip = foot.parent.parent;
                float current = Vector3.Dot(foot.position - hip.position, pivot.forward) / scale;
                float home = front ? .155f + reach : -.168f - reach;
                // 무거운 방패는 앞발로 제동하고 뒷발은 뒤에 남겨 둔다.
                // 빠르게 닿는 동안 두 발을 모두 목표점에 잠그면 뒷발이 앞발을 추월한다.
                if (shield)
                {
                    float carry = FishmanMotion.Beat(frame,-15,-6,5);
                    float drive = FishmanMotion.Beat(frame,-6,1,15);
                    float gather = FishmanMotion.Beat(frame,3,12,22);
                    float toe = front ? .139f + .064f*rise + .101f*carry - .019f*drive - .028f*back :
                        -.148f - .102f*rise - .089f*drive + .072f*gather + .041f*back;
                    return weight*(toe-current);
                }
                float fixedStep = phase.y - Vector3.Dot(hip.position - pivot.position, pivot.forward) / scale;
                fixedStep += front ? .202f : -.21f;
                float press = FishmanMotion.Beat(frame, -10, -1, 12);
                return weight * (Mathf.Lerp(home, Mathf.Clamp(fixedStep, -.29f, .31f), press) - current);
            }
            void Bend(Transform ankle, bool front, float pitch, float height)
            {
                var upper = ankle.parent.parent;
                var turn = Quaternion.AngleAxis(pitch, pivot.right);
                var toe = (pivot.forward * .21f - pivot.up * .135f) * scale;
                float side = front ? -1 : 1;
                var anchor = ankle.position + pivot.forward * (Shift(front)*scale) + toe - turn*toe;
                var delta = anchor - upper.position;
                float gap = Vector3.Dot(delta, pivot.right);
                anchor += pivot.right * ((side * .127f * scale - gap) * weight);
                anchor.y = Mathf.Lerp(anchor.y, upper.position.y - (.505f - height) * scale, weight);
                float stick=Mathf.SmoothStep(0,1,Mathf.Min((frame+(shield?21:9))/(shield?11:8),(19-frame)/12));
                if(stick>0)
                {
                    var seat=pivot.InverseTransformPoint(anchor);
                    float weightShift = Mathf.SmoothStep(0,1,Mathf.InverseLerp(-8,0,frame));
                    var fixedAt=Mathf.Clamp(phase.y,-.047f,.093f)*weightShift+(front?.213f:-.169f);
                    seat.z=Mathf.Lerp(seat.z,Mathf.Clamp(fixedAt,-.4f,.429f),stick);
                    seat.x=Mathf.Lerp(seat.x,front?-.24f:.22f,stick);
                    seat.y=Mathf.Lerp(seat.y,.103f+height+(front?0:.036f*spring),stick);
                    anchor=pivot.TransformPoint(seat);
                }
                var rotation = Quaternion.Slerp(ankle.rotation,
                    turn * pivot.rotation * (front ? leftBasis : rightBasis), weight);
                upper.rotation = Quaternion.Slerp(upper.rotation,
                    pivot.rotation * (front ? leftThigh : rightThigh),weight);
                ankle.parent.localRotation = Quaternion.Slerp(ankle.parent.localRotation,
                    front ? leftKnee : rightKnee,weight);
                MonsterFooting.Bend(ankle, anchor, rotation, pivot.forward + pivot.right * (side * .49f));
            }
            Bend(left, true, -5*rise - 7*pass + 8*back + 5*spring, .071f*pass + .061f*back);
            Bend(right, false, 12*rise + 14*spring + 6*step - 4*back, .092f*rise + .012f*step + .029f*spring);
            return Mathf.Max(Mathf.Max(air,pass),Mathf.Max(spring,step));
        }

        float Lowest(List<int> indices, Matrix4x4 matrix, ref Vector3 point)
        {
            int index = -1;
            float min = float.PositiveInfinity;
            var row = matrix.GetRow(1);
            foreach (int i in indices)
            {
                var v = vertices[i];
                float y = row.x * v.x + row.y * v.y + row.z * v.z + row.w;
                if (y < min) { index = i; min = y; }
            }
            if (index >= 0) point = matrix.MultiplyPoint3x4(vertices[index]);
            return min;
        }

        // 도발은 한 번만 전진해 방패를 내민 뒤 같은 발로 돌아온다.
        // 발을 던지는 팔에 고정하지 않는다. 앞발이 먼저 도착하고, 뒷발은 발가락을 축으로 밀어낸다.
        float PufferStep(Vector2 phase, out float glide)
        {
            // 도발은 두 발을 벌리고 버틴다. 몸통 공격은 낮은 돌진, 발끝의 제동, 뒤로 밀어내기를 분리한다.
            bool defense = phase.y < 0;
            float dt = phase.x;
            float Ramp(float a,float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,dt));
            float Beat(float a,float b,float c) => FishmanMotion.Beat(dt,a,b,c);
            float weight = Mathf.Abs(phase.y)*(defense ? Ramp(0,14)*Ramp(134,114) : Ramp(-47,-32)*Ramp(70,48));
            glide = 0;
            if (weight<=0) return 0;
            float first = defense ? Ramp(12,38)-Ramp(94,117) : Ramp(-33,-5)-Ramp(16,46);
            float swing = Mathf.Sin(Mathf.PI*first);
            float crouch = defense ? Beat(4,40,76) : Beat(-46,-32,-15);
            float jump = defense ? 0 : Beat(-34,-17,4.2f);
            float cross = defense ? 0 : Beat(-43,-32,-13);
            float shield = defense ? Beat(38,72,118) : 0;
            float impact = defense ? 0 : Beat(-15,1,15);
            float fall = defense ? 0 : Beat(0,12,25);
            float retreat = defense ? 0 : Beat(12,28,42);
            float land = defense ? 0 : Beat(30,43,65);
            float press = defense ? Beat(22,34,47) : Beat(-19,-6,7);
            float tuck = defense ? 0 : Beat(3,13,25);
            float plant = defense ? 0 : Beat(-13,2,18);
            float push = defense ? 0 : Beat(7,16,26);
            float spring = defense ? 0 : Beat(-34,-23,8);
            float draw = defense ? 0 : Beat(11,27,40);
            var a = leftBase+new Vector3(-.089f*first,.105f*swing+.033f*retreat,
                .103f*first+.056f*jump-.072f*impact-.026f*plant+.015f*land);
            var b = rightBase+new Vector3(.049f*first,.084f*spring+.055f*tuck+.104f*draw,
                -.123f*jump-.071f*impact-.058f*first+.086f*retreat);
            var middle=.5f*(leftBase+rightBase);
            middle.x += .084f*crouch-.087f*press-.062f*impact+.067f*fall-.052f*land;
            middle.y=leftBase.y+.804f-(defense?.185f:.149f)*crouch-.121f*shield-.095f*press-.099f*fall-.106f*land-.044f*jump-.054f*impact-.065f*plant;
            middle.z+=.046f-.12f*crouch+.045f*shield-.084f*jump-.077f*press+.058f*impact-.08f*fall-.099f*retreat-.039f*land;
            var upper=spine?spine.rotation:Quaternion.identity;
            hips.position=Vector3.Lerp(hips.position,pivot.TransformPoint(middle),weight);
            var line=right.parent.parent.position-left.parent.parent.position;
            float yaw=Vector3.SignedAngle(pivot.right,Vector3.ProjectOnPlane(line,pivot.up),pivot.up);
            float goal=8+11*crouch-6*shield-14*impact+12*fall-4*retreat;
            hips.rotation=Quaternion.AngleAxis(Mathf.DeltaAngle(yaw,goal)*weight,pivot.up)*hips.rotation;
            if(spine)spine.rotation=upper;
            var ax=Quaternion.AngleAxis(-7*swing+4*land+6*fall+12*push-6*press,pivot.right)*Quaternion.AngleAxis(-7*first,pivot.up);
            var bx=Quaternion.AngleAxis(7*crouch+11*cross+11*jump+17*impact+6*shield-7*retreat,pivot.right)
                 *Quaternion.AngleAxis(8*cross+5*impact,pivot.up);
            var pad=(pivot.forward*.206f-pivot.up*.1f)*scale;
            var l=pivot.TransformPoint(a)+pad-ax*pad;
            var r=pivot.TransformPoint(b)+pad-bx*pad;
            hips.position-=pivot.up*Mathf.Max(KneeRoom(left,l),KneeRoom(right,r))*weight;
            Resolve(left,l,ax,true);
            Resolve(right,r,bx,false);
            glide= Mathf.Max(1.22f*jump,.99f*retreat);
            return Mathf.Max(glide,Mathf.Max(swing,tuck));
            void Resolve(Transform foot,Vector3 target,Quaternion turn,bool front)
            {
                var place=Vector3.Lerp(foot.position,target,weight);
                var angle=Quaternion.Slerp(foot.rotation,turn*pivot.rotation*(front?leftBasis:rightBasis),weight);
                foot.parent.parent.rotation=Quaternion.Slerp(foot.parent.parent.rotation,pivot.rotation*(front?leftThigh:rightThigh),weight);
                foot.parent.localRotation=Quaternion.Slerp(foot.parent.localRotation,front?leftKnee:rightKnee,weight);
                MonsterFooting.Bend(foot,place,angle,pivot.forward+pivot.right*(front?-.58f:.54f));
            }
        }

        float JavelinStep(float dt, float strength)
        {
            float Ease(float a, float b) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a,b,dt));
            float w = strength * Ease(76,48);
            if (w <= 0) return 0;
            float set = Ease(-33,-10);
            float back = Ease(25,52);
            float step = set - back;
            float lift = Mathf.Sin(Mathf.PI * step);
            float load = FishmanMotion.Beat(dt,-48,-20,-3);
            float reach = FishmanMotion.Beat(dt,-20,6,40);
            float brake = FishmanMotion.Beat(dt,0,16,40);
            float rise = FishmanMotion.Beat(dt,-15,5,25);
            Vector3 front = leftBase + new Vector3(-.047f*step,.126f*lift,.21f*step);
            Vector3 mid = (leftBase+rightBase)*.5f;
            mid.x += .008f + .091f*load - .079f*reach - .028f*brake;
            mid.y += .754f - .095f*load - .06f*reach - .044f*brake + .007f*Mathf.Sin((Time.time-start)*2.35f);
            mid.z += -.018f - .077f*load + .272f*reach + .126f*brake;
            var shoulder = spine ? spine.rotation : Quaternion.identity;
            hips.position = Vector3.Lerp(hips.position,pivot.TransformPoint(mid),w);
            var axis = Vector3.ProjectOnPlane(right.parent.parent.position-left.parent.parent.position,pivot.up);
            float yaw = Vector3.SignedAngle(pivot.right,axis,pivot.up);
            hips.rotation = Quaternion.AngleAxis(Mathf.DeltaAngle(yaw,15+17*load-22*reach-6*brake)*w,pivot.up) * hips.rotation;
            if (spine) spine.rotation = shoulder;
            var f = pivot.rotation * leftBasis;
            var r = pivot.rotation * rightBasis;
            float toeRoll = FishmanMotion.Beat(dt,12,23,37);
            var stepRotation = Quaternion.AngleAxis(-10*step,pivot.up) * Quaternion.AngleAxis((8*back-7*set)*lift+9*toeRoll,pivot.right) * f;
            var heel = Quaternion.AngleAxis(24*rise,pivot.right) * Quaternion.AngleAxis(-9*rise,pivot.up);
            var toe = (pivot.forward*.218f-pivot.up*.095f+pivot.right*.079f)*scale;
            Vector3 rear = pivot.TransformPoint(rightBase)+toe-heel*toe;
            Vector3 next = pivot.TransformPoint(front) + (pivot.up*.027f-pivot.forward*.011f)*(toeRoll*scale);
            hips.position -= pivot.up * Mathf.Max(KneeRoom(left,next),KneeRoom(right,rear))*w;
            Plant(left,next,stepRotation,true);
            Plant(right,rear,heel*r,false);
            return lift*w;
            void Plant(Transform foot,Vector3 pos,Quaternion rot,bool lead)
            {
                var target = Vector3.Lerp(foot.position,pos,w);
                var turn = Quaternion.Slerp(foot.rotation,rot,w);
                foot.parent.parent.rotation = Quaternion.Slerp(foot.parent.parent.rotation,pivot.rotation*(lead?leftThigh:rightThigh),w);
                foot.parent.localRotation = Quaternion.Slerp(foot.parent.localRotation,lead ? leftKnee : rightKnee,w);
                MonsterFooting.Bend(foot,target,turn,pivot.forward+pivot.right*(lead ? -.53f : .46f-.16f*rise));
            }
        }

        float StoneStep(float dt, float strength)
        {
            float Ease(float a,float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,dt));
            float blend = strength * Ease(-30,-23) * Ease(27,21.5f);
            if (blend <= 0) return 0;
            // 왼손 투구. 원래 오른발이 반 보 뒤라서 왼발을 지나 목표 쪽에 닿을 때까지 내딛는다.
            float set = Ease(-24,-6);
            float recover = Ease(14.8f,25.9f);
            float reach = set-recover;
            float swing = Mathf.Sin(Mathf.PI * reach);
            float gather = FishmanMotion.Beat(dt,-30,-15,-2);
            float drive = Ease(-15,1) * Ease(23,12);
            float turn = Ease(-14,-1) * Ease(22.5f,11);
            float cross = Ease(-3,9) * Ease(23.5f,14.5f);
            float size = Mathf.Abs(scale/pivot.lossyScale.y);
            // 앞발을 내딛는 동안만 무릎을 든다. 뒷발이 지면을 다시 받으면 앞발을 낮게 끌어들인다.
            float lift = dt < 0 ? .229f*swing : .114f*swing*Ease(15.5f,20);
            var front = rightBase + new Vector3(-.064f*reach,lift,.923f*reach)*size;
            var center = .5f * (leftBase + front);
            center.x += size * (-.137f*gather + .093f*drive + .038f*cross);
            center.y = leftBase.y + size*(.782f - .137f*gather - .129f*cross - .022f*drive);
            center.z += size*(.039f - .245f*gather + .146f*drive - .060f*reach + .178f*cross);
            var top = spine ? spine.rotation : Quaternion.identity;
            hips.position = Vector3.Lerp(hips.position,pivot.TransformPoint(center),blend);
            var axis = Vector3.ProjectOnPlane(right.parent.parent.position-left.parent.parent.position,pivot.up);
            float yaw = Vector3.SignedAngle(pivot.right,axis,pivot.up);
            // 골반이 먼저 열리고, 오른발로 체중을 받은 뒤에 뒷발 뒤꿈치가 따라 올라온다.
            float belt = -8f - 26f*gather + 38f*turn + 7f*cross;
            hips.rotation = Quaternion.AngleAxis(Mathf.DeltaAngle(yaw,belt)*blend,pivot.up)*hips.rotation;
            if (spine) spine.rotation = top;
            float trail = Ease(-1f,9f)*Ease(18f,12.5f);
            float allowance = Mathf.Max(KneeRoom(left,pivot.TransformPoint(leftBase + size*trail*new Vector3(0,.088f,.047f))), KneeRoom(right,pivot.TransformPoint(front)));
            hips.position -= pivot.up * allowance * blend;
            Plant(left,leftBase,true);
            Plant(right,front,false);
            if (turn > 0 || trail > 0) Roll(left,(17f*turn+14f*trail)*blend,.110f*trail*blend,.017f*trail*blend,-.56f,1);
            return swing*blend;
            void Plant(Transform foot, Vector3 goal, bool a)
            {
                var turn = pivot.rotation * (a ? leftBasis : rightBasis);
                if (!a) turn = Quaternion.AngleAxis((6*recover-5*set)*swing,pivot.right)*turn;
                var rotation = Quaternion.Slerp(foot.rotation,turn,blend);
                var start = foot.position;
                foot.parent.parent.rotation = Quaternion.Slerp(foot.parent.parent.rotation,pivot.rotation*(a?leftThigh:rightThigh),blend);
                foot.parent.localRotation = Quaternion.Slerp(foot.parent.localRotation,a ? leftKnee : rightKnee,blend);
                MonsterFooting.Bend(foot,Vector3.Lerp(start,pivot.TransformPoint(goal),blend),rotation,
                    pivot.forward + pivot.right*(a?-.54f:.48f));
            }
        }

        float GuardStep(float at)
        {
            float blend = Mathf.SmoothStep(0,1,Mathf.Min(at/17,(150-at)/17));
            if (blend <= 0) return 0;
            float extend = Mathf.SmoothStep(0,1,Mathf.InverseLerp(47,81,at));
            float end = Mathf.SmoothStep(0,1,Mathf.InverseLerp(112,139,at));
            float power = extend-end;
            float swing = Mathf.Sin(Mathf.PI*power);
            float collect = FishmanMotion.Beat(at,10,59,86);
            float press = FishmanMotion.Beat(at,77,94,119);
            float release = FishmanMotion.Beat(at,95,112,139);
            var a = leftBase + new Vector3(-.024f*power,.09f*swing,.109f*power);
            var b = rightBase;
            var center = .5f*(a+b);
            center.y = rightBase.y+.749f - .078f*collect - .073f*press + .012f*release;
            center.x += .082f*swing - .046f*press;
            center.z += .042f - .058f*collect + .079f*press - .049f*release;
            var top = spine ? spine.rotation : Quaternion.identity;
            hips.position = Vector3.Lerp(hips.position,pivot.TransformPoint(center),blend);
            var axis = Vector3.ProjectOnPlane(right.parent.parent.position-left.parent.parent.position,pivot.up);
            float yaw = Vector3.SignedAngle(pivot.right,axis,pivot.up);
            hips.rotation = Quaternion.AngleAxis(Mathf.DeltaAngle(yaw,8+6*press-6*collect)*blend,pivot.up)*hips.rotation;
            if (spine) spine.rotation = top;
            void PlaceFoot(Transform foot, Vector3 goal, bool lead)
            {
                float side = lead ? -1 : 1;
                var origin = foot.position;
                var turn = pivot.rotation * (lead ? leftBasis : rightBasis);
                if (lead) turn = Quaternion.AngleAxis((5f*end-4f*extend)*swing,pivot.right)*turn;
                var angle = Quaternion.Slerp(foot.rotation,turn,blend);
                foot.parent.parent.rotation = Quaternion.Slerp(foot.parent.parent.rotation,pivot.rotation*(lead?leftThigh:rightThigh),blend);
                foot.parent.localRotation = Quaternion.Slerp(foot.parent.localRotation,lead ? leftKnee : rightKnee,blend);
                MonsterFooting.Bend(foot,Vector3.Lerp(origin,pivot.TransformPoint(goal),blend),angle,pivot.forward+pivot.right*(side*.53f));
            }
            PlaceFoot(left,a,true); PlaceFoot(right,b,false);
            return swing;
        }

        internal bool Place(SkinnedMeshRenderer[] skins, Mesh sample, Vector3 offset,
            float idle, MonsterFooting.ActionIK feet, Vector3 load, float lean, Transform released, Vector2 support, Vector2? step, float cast, float raiseHeel, Vector2? bash, bool healing, bool shield, float guardFrame, float pitchFrame, float slingWeight, float harpoonGap, Vector2? throwing, Vector2? puffer)
        {
            if (!left || !right || skins == null || skins.Length == 0) return false;
            if (puffer.HasValue) shellSample = sample;
            if (soles == null)
            {
                foreach (var skin in skins)
                    if (!skin || !skin.sharedMesh || !skin.sharedMesh.isReadable) return false;
                soles = new FootMesh[skins.Length];
                for (int i = 0; i < skins.Length; i++) soles[i] = new FootMesh(skins[i], left, right, tail);
            }

            Stand(idle);
            ReadPads(sample);
            if (healing) HoldRitual(1 - idle);
            if (step.HasValue && harpoonGap >= 0)
            {
                float firstOffset = step.Value.x;
                float lastOffset = firstOffset - harpoonGap;
                float weight = Mathf.SmoothStep(0,1,Mathf.Min((firstOffset+48)/21, (48-lastOffset)/15));
                if (weight > 0)
                {
                    // 앞발보다 무게중심이 먼저 튀어나오지 않게 받친다. 뒷발은 발끝으로 밀어낸다.
                    float pulse = FishmanMotion.Beat(firstOffset,-16,-4,15);
                    if (harpoonGap>0) pulse += FishmanMotion.Beat(lastOffset,-17,-4,15);
                    // 정해진 시각에 창끝이 닿도록 체중을 마지막 반 걸음에 싣는다.
                    float finish = .045f * FishmanMotion.Beat(firstOffset,-9,0,11);
                    if (harpoonGap>0) finish += .033f * FishmanMotion.Beat(lastOffset,-9,0,11);
                    float coiling = FishmanMotion.Beat(firstOffset,-26,-15,-5);
                    if (harpoonGap>0) coiling += FishmanMotion.Beat(lastOffset,-26,-15,-5);
                    float catchUp = FishmanMotion.Beat(lastOffset,8,21,37);
                    var point = pivot.InverseTransformPoint(hips.position);
                    var rest = new Vector3(.028f + .035f*coiling - .055f*pulse,
                        .704f - .025f*coiling + .034f*pulse - .018f*catchUp,
                        step.Value.y - .047f - .066f*coiling + .122f*pulse - .075f*catchUp + finish);
                    // 타점 직후 팔이 접힌 다음에 골반이 따로 눌린다. 두 발의 지지 위치는 바꾸지 않는다.
                float bump=FishmanMotion.Beat(firstOffset,1,8,19);
                if(harpoonGap>0) bump+=1.16f*FishmanMotion.Beat(lastOffset,1,9,21);
                float prepare=FishmanMotion.Beat(firstOffset,-23,-12,-3);
                rest += new Vector3(.035f*bump,.051f*prepare-.070f*bump,-.069f*prepare-.113f*bump);
                    if (harpoonGap>0)
                    {
                        float coil=FishmanMotion.Beat(firstOffset,-18,-7,0);
                        float press=FishmanMotion.Beat(firstOffset,-3,1.7f,6);
                        float carry=FishmanMotion.Beat(firstOffset,4,17,41);
                        rest.y -= .033f*FishmanMotion.Beat(lastOffset,-17,-7,-1);
                        rest += new Vector3(.036f*coil, .034f*coil-.038f*press-.036f*carry,
                            -.078f*coil+.046f*press+.009f*carry);
                        // 양발 사이에서 멈춘 중심이 앞으로 튕겼다가 다시 물러나지 않도록
                        // 첫 반동을 뒷발에서 받고, 다음 찌르기에는 팔이 먼저 나간다.
                        float absorb = FishmanMotion.Beat(firstOffset,3,9,16);
                        float sustain = FishmanMotion.Beat(firstOffset,11,23,39);
                        float feed = FishmanMotion.Beat(lastOffset,-26,-16,-6);
                        rest.z += .054f*absorb - .039f*sustain + .052f*feed;
                        // 첫 타와 달리 손이 뻗기 시작한 뒤 뒤꿈치에서 체중을 넘긴다.
                        float brace=FishmanMotion.Beat(lastOffset,-10,-4.2f,0);
                        float drop=FishmanMotion.Beat(lastOffset,.12f,3.5f,10);
                        rest.z -= .058f*brace;
                        rest.y -= .018f*brace+.032f*drop;
                    }
                // 작살은 돌진 중인 몸에 남은 거리까지 더하지 않는다. 뒷발로 받고 앞발을 넘기며 겨눈다.
                    float catchWeight = Mathf.SmoothStep(0,1,Mathf.InverseLerp(-30,-16,firstOffset));
                    float seat = FishmanMotion.Beat(firstOffset,-36,-25,-13);
                    var approach = new Vector3(.025f,.759f-.071f*seat,.004f+.074f*seat);
                    load = Vector3.Lerp(load, Vector3.Lerp(approach,rest,catchWeight) - point, weight);
                }
            }
            if (bash.HasValue)
            {
                var frame=bash.Value.x;
                float w=Mathf.SmoothStep(0,1,Mathf.Min((frame+25)/14,(24-frame)/12));
                if (w>0)
                {
                    var raw=pivot.InverseTransformPoint(hips.position);
                    float hit=FishmanMotion.Beat(frame,-12,0,13);
                    float chase=FishmanMotion.Beat(frame,-18,-6,0);
                    float halt=FishmanMotion.Beat(frame,0,9,24);
                    var shift=new Vector3(.028f-.036f*hit+.018f*halt, .705f+.042f*hit-.05f*halt,
                        -.057f+.182f*hit-.043f*chase+.034f*halt);
                    load=Vector3.Lerp(load,shift-raw,w);
                }
            }
            if (step.HasValue && harpoonGap<0)
            {
                var frame=step.Value.x;
                float w=Mathf.SmoothStep(0,1,Mathf.Min((frame+35)/14,(22-frame)/10));
                if(w>0)
                {
                    var raw=pivot.InverseTransformPoint(hips.position);
                    float stride=FishmanMotion.Beat(frame,-28,-20,-10);
                    float stroke=FishmanMotion.Beat(frame,-19,-5.2f,16);
                    float seat=FishmanMotion.Beat(frame,-6,5,17);
                    float release=FishmanMotion.Beat(frame,3,12,23);
                    float stop=Mathf.SmoothStep(0,1,(frame+24f)/14f);
                    float come=step.Value.y-Mathf.SmoothStep(.28f,.082f,(frame+26)/17);
                    float land=Mathf.Lerp(Mathf.Clamp(come,-.142f,.193f),Mathf.Clamp(step.Value.y,-.146f,.133f)-.07f,stop);
                    var shift=new Vector3(.022f+.041f*stride-.051f*stroke+.015f*release,
                        .708f+.03f*stride+.059f*stroke-.043f*seat-.011f*release,
                        land+.16f*stroke+.103f*seat-.031f*release);
                    load=Vector3.Lerp(load,shift-raw,w);
                }
            }
            if (cast>0 && raiseHeel>0 && !throwing.HasValue && !bash.HasValue && !puffer.HasValue && pitchFrame< -48)
            {
                var point=pivot.InverseTransformPoint(hips.position);
                var reach=new Vector3(.026f,.754f,.067f);
                load = Vector3.Lerp(load,reach-point,Mathf.Sqrt(raiseHeel)*.81f);
            }
            if (load.sqrMagnitude > 0f || lean != 0)
            {
                // 상체에만 출발과 제동의 무게를 싣고, 디딘 발 및 적중 시각은 그대로 둔다.
                // 이미 떠난 투사체가 던진 팔의 반동을 따라가지 않게 한다.
                var position = released ? released.position : Vector3.zero;
                var rotation = released ? released.rotation : Quaternion.identity;
                var l = left.position;
                var r = right.position;
                hips.position += pivot.rotation * (load * scale);
                MonsterFooting.Bend(left, l, left.rotation);
                MonsterFooting.Bend(right, r, right.rotation);
                if (spine) spine.rotation = Quaternion.AngleAxis(lean, pivot.right) * spine.rotation;
                if (released) released.SetPositionAndRotation(position, rotation);
            }
            // 거리는 가속 직후 한 프레임에 크게 바뀔 수 있다. 앞발부터 지지를 풀고
            // 이동 중에는 공용 발 고정과 전용 발걸음으로 같은 발목을 두 번 붙들지 않는다.
            if (step.HasValue)
            {
                float phase = step.Value.x;
                if (phase < -34)
                {
                    support.x = Mathf.SmoothStep(1, 0, Mathf.InverseLerp(-58, -42, phase));
                    support.y = Mathf.SmoothStep(1, 0, Mathf.InverseLerp(-55, -42, phase));
                }
                if (phase > -58 && phase < (harpoonGap < 0 ? 50 : harpoonGap + 69))
                {
                    feet?.Reset();
                    feet = null;
                }
            }
            if (bash.HasValue && bash.Value.x > (shield ? -44 : -35) && bash.Value.x < (shield ? 64 : 60))
            {
                feet?.Reset();
                feet = null;
                support *= shield ? 0 : Mathf.Max(Mathf.SmoothStep(1, 0, (bash.Value.x + 35) / 9),
                    Mathf.SmoothStep(0, 1, (bash.Value.x - 42) / 18));
            }
            if (puffer.HasValue)
            {
                feet?.Reset();
                feet = null;
                support = Vector2.one;
            }
            bool pivoting = !Mathf.Approximately(support.x, support.y);
            if (pivoting) feet?.Apply(Time.deltaTime, offset);
            Brace(support, healing ? 1f : cast);
            if (!pivoting)
            {
                if (support.x >= .999f) feet?.Reset();
                else feet?.Apply(Time.deltaTime, offset);
            }

            if (cast > 0 && hasBase && support == Vector2.one)
            {
                // 수면을 밀 때 뒷발은 발끝을 축으로 돌린다. 무릎의 굽힘 면은 땅을 디딘 방향을 따른다.
                if (raiseHeel > 0)
                {
                    Roll(right, 14 * cast * raiseHeel, 0, 0, .43f, 1);
                    if (pitchFrame < -48 && !throwing.HasValue && !bash.HasValue && !puffer.HasValue)
                        Roll(left,8f*cast*raiseHeel,0,0,-.55f,1);
                }
            }
            else if (Stride > 0)
            {
                Guide(left, -.52f, step.HasValue || cast > 0 ? support.x : idle);
                Guide(right, .47f, step.HasValue || cast > 0 ? support.y : idle);
            }
            float glide = 0;
            float swing = 0;
            if (step.HasValue)
                swing = harpoonGap >= 0 ? HarpoonStep(step.Value, harpoonGap, out glide) : SpearStep(step.Value, out glide);

            if (bash.HasValue && hasBase)
                swing = DriveStep(bash.Value, out glide, shield);
            if (guardFrame >= 0 && hasBase) swing = GuardStep(guardFrame);
            if (pitchFrame > -48 && hasBase) swing = StoneStep(pitchFrame, slingWeight);
            if (throwing.HasValue && hasBase) swing = JavelinStep(throwing.Value.x,throwing.Value.y);
            if (puffer.HasValue && hasBase) swing = PufferStep(puffer.Value,out glide);
            float a = float.PositiveInfinity, b = float.PositiveInfinity, tip = float.PositiveInfinity;
            Vector3 low = default, pt = default;
            foreach (var sole in soles)
            {
                var skin = sole.skin;
                if (!skin || !skin.enabled || !skin.gameObject.activeInHierarchy) continue;
                // 발과 발톱의 원본 배율을 풀어 메시 공간에서 읽고, 월드 변환은 한 번만 적용한다.
                skin.BakeMesh(sample, true);
                sample.GetVertices(vertices);
                var matrix = skin.transform.localToWorldMatrix;
                a = Mathf.Min(a, Lowest(sole.left, matrix, ref pt));
                b = Mathf.Min(b, Lowest(sole.right, matrix, ref pt));
                float y = Lowest(sole.tail, matrix, ref pt);
                if (y < tip) { tip = y; low = pt; }
            }
            if (!float.IsFinite(a) || !float.IsFinite(b)) return false;
            a += offset.y - stage.GroundAt(left.position + offset);
            b += offset.y - stage.GroundAt(right.position + offset);
            float lift = -Mathf.Min(a, b);
            // 돌진과 회피의 짧은 이탈 구간에서만 양발을 놓아 준다.
            lift += .063f * glide * scale;
            pivot.position += Vector3.up * lift;

            // 작은 지형차는 두 발로 맞추고, 보폭을 내는 발은 공중에서 끌어내리지 않는다.
            float gap = Mathf.Abs(a - b);
            float pin = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.043f, .11f, gap / scale));
            pin *= 1f - Mathf.SmoothStep(0, 1, swing * 3f);
            if (gap > .0001f && pin > 0)
            {
                Transform foot = a > b ? left : right;
                MonsterFooting.Bend(foot, foot.position - Vector3.up * (gap * pin), foot.rotation);
            }

            if (hasBase && step.HasValue && harpoonGap < 0)
            {
                // 창 준비와 회수 때 발 방향은 유지하고, 정강이가 자기 축을 따라 도는 변화만 분산한다.
                float phase = step.Value.x;
                float delta = phase - previousSpearBeat;
                var shin = right.parent;
                if (delta > 0 && delta <= 7 && (phase < -42 || phase >= 46))
                {
                    var sole = right.rotation;
                    var rest = pivot.rotation * previousSpearShin;
                    var swingTo = Quaternion.FromToRotation(rest * right.localPosition, right.position - shin.position);
                    float budget = Mathf.Lerp(3.3f, 10, Mathf.SmoothStep(0,1,Mathf.InverseLerp(66,73,phase)));
                    shin.rotation = Quaternion.RotateTowards(swingTo * rest, shin.rotation, delta * budget);
                    right.rotation = sole;
                }
                previousSpearBeat = phase;
                previousSpearShin = Quaternion.Inverse(pivot.rotation) * shin.rotation;
            }
            else previousSpearBeat = -200;
            if (tail && float.IsFinite(tip))
            {
                low.y += lift;
                float clear = low.y + offset.y - stage.GroundAt(low + offset);
                // When the tip rises, a neighboring tail segment can become the lowest point.
                float needed = scale * .018f - clear + Mathf.Clamp(-clear * .2f, 0, scale * .042f);
                if (needed > 0)
                {
                    var arm = low - tail.position;
                    float length = Mathf.Max(.0001f, arm.magnitude);
                    float angle = Mathf.Asin(Mathf.Clamp((arm.y + needed) / length, -1, 1))
                                - Mathf.Asin(Mathf.Clamp(arm.y / length, -1, 1));
                    tail.rotation = Quaternion.AngleAxis(angle * Mathf.Rad2Deg,
                        Vector3.Cross(arm, Vector3.up).normalized) * tail.rotation;
                }
            }
            return true;
        }
    }
}

