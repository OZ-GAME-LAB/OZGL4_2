using UnityEngine;

internal sealed partial class PlayerCombo
{
    Transform[] joints;
    Vector3[] fromPosition;
    Quaternion[] fromRotation;
    Transform skeleton;
    Vector3 landing;
    float range, previousRange, ending;
    Vector3 bladeRest, guardRest, bowSize;
    Quaternion bladeGrip, guardGrip;

    static float Ease(float a, float b, float x) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));
    static float Window(float t, float a, float b, float c, float d) => Ease(a,b,t)*(1-Ease(c,d,t));

    bool BindPose()
    {
        if (skeleton == body && joints != null && joints.Length == clip.tracks.Length && joints[1]) return true;
        var model = body.GetComponentsInChildren<Transform>(true);
        int count = clip.tracks.Length;
        joints = new Transform[count];
        joints[0] = body;
        for (int i = 1; i<count; ++i)
        {
            var track = clip.tracks[i];
            foreach (var part in model)
            {
                if (part.name != track.name) continue;
                joints[i] = part;
                if (part.parent == joints[track.parent]) break;
            }
        }
        if (clip.hero == 1)
        {
            joints[count-3] = gear.Sword;
            joints[count-2] = gear.Shield;
            joints[count-1] = gear.Bow;
        }
        if (actor.Spellblade)
        {
            joints[count-2] = actor.Spellblade.bow;
            joints[count-1] = actor.Spellblade.sword;
        }
        if (actor.Berserker) joints[count-1] = actor.Berserker.blade;
        if (!joints[1] || (clip.hero == 1 && (!joints[76] || !joints[106] || !joints[108] || !joints[78] ||
            (Style == AttackStyle.Ranged && (!joints[107] || !joints[114] || !joints[118])))))
            return false;
        fromPosition = new Vector3[count];
        fromRotation = new Quaternion[count];
        skeleton = body;
        return true;
    }

    void SavePose()
    {
        fromPosition[0] = body.position;
        fromRotation[0] = body.rotation;
        for (int i=1; i<joints.Length; i++)
        {
            var bone = joints[i];
            if (!bone) continue;
            var parent = joints[clip.tracks[i].parent];
            if (clip.hero == 1 && parent)
            {
                var inv = Quaternion.Inverse(parent.rotation);
                fromPosition[i] = inv*(bone.position-parent.position)/clip.scale;
                fromRotation[i] = inv*bone.rotation;
            }
            else
            {
                fromPosition[i] = bone.localPosition;
                fromRotation[i] = bone.localRotation;
            }
        }
        if (index != 0 || adventurer) return;
        if (clip.hero == 1)
        {
            bladeRest = gear.Sword.localPosition;
            bladeGrip = gear.Sword.localRotation;
            bowSize = gear.Bow.localScale;
        }
        else if (actor.Berserker)
        {
            bladeRest = actor.Berserker.blade.localPosition;
            bladeGrip = actor.Berserker.blade.localRotation;
        }
    }

    void RestoreGear()
    {
        Unguard();
        if (clip.hero == 1 && gear && gear.HasLoadout)
            gear.Sword.SetLocalPositionAndRotation(bladeRest,bladeGrip);
        if (actor && actor.Berserker && actor.Berserker.blade)
            actor.Berserker.blade.SetLocalPositionAndRotation(bladeRest,bladeGrip);
    }

    internal Transform Toe(bool left)
    {
        var name = left ? "Toes_L" : "Toes_R";
        if (rig && rig.isHuman && rig.avatar && rig.avatar.isValid)
        {
            var toe = rig.GetBoneTransform(left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
            if (toe) return toe;
        }
        foreach (var joint in joints) if (joint && joint.name == name) return joint;
        return null;
    }

    internal Vector3 Origin => home;
    internal Vector3 Landing => home+facing*Vector3.forward*(range+
        (.39f-clip.distance+clip.tracks[0].Position(clip.strikes[0].hit).z)*clip.scale);
    void SetRange(bool first)
    {
        if (Style != AttackStyle.Melee) return;
        float center = Vector3.ProjectOnPlane(target.position-home,Vector3.up).magnitude;
        float reach = Vector3.Dot(Point-home,facing*Vector3.forward);
        if (clip.hero == 3) reach = Mathf.Max(0,reach-1.6f);
        else reach = Mathf.Clamp(reach,center-(clip.hero==5 ? .30f : .34f),center+.52f);
        if (first) previousRange = range = reach;
        else if (clip.hero != 3)
        {
            previousRange = range;
            range = Mathf.Clamp(Mathf.Max(reach,center+.12f),range-.12f,range+.36f);
        }
    }

    // 1타의 착지는 그대로 두고, 상대까지 거리가 달라진 만큼만 전진과 복귀 구간에 적용한다.
    Vector3 Position(Vector3 value)
    {
        if (Style != AttackStyle.Melee) return value;
        if (clip.hero == 1)
        {
            float stop = clip.distance-AdventurerMotion.Reach;
            var gap = Quaternion.Inverse(facing)*(landing-home)/clip.scale-Vector3.forward*stop;
            return value+gap*Ease(0,stop*.945f,value.z);
        }
        float step = Mathf.Lerp(previousRange,range,Ease(start+1,Mathf.Max(start+9,Beat.hit-4),clock));
        float lead = clip.hero == 3 ? 0 : clip.hero == 5 ? .385f : clip.hero == 4 ? .39f : .14f;
        float z = clip.tracks[0].Position(clip.strikes[0].hit).z;
        value.z += (step/clip.scale + lead - clip.distance)*Ease(0,z*.94f,value.z);
        return value;
    }

    void Sample()
    {
        float age = Mathf.Clamp(SinceHit,0,Beat.recovery);
        int last = clip.strikes.Length-1;
        float key = clock;
        if (index == last && SinceHit>0) key = clip.strikes[index-clip.cycle].hit + age;
        key = Mathf.Clamp(key,0,clip.strikes[last].hit);
        float tail = Beat.ending+age;
        bool stop = leaving || SinceHit >= 0 && !input.Waiting();
        ending = Mathf.MoveTowards(ending,stop ? 1 : 0,Time.deltaTime*15);
        float weight = Mathf.SmoothStep(0,1,ending);
        Phase = clip.hero == 3 ? clip.Phase(stop ? tail : key) : SourceTime();
        float into = blendStart == 0 ? Ease(-1,clip.hero == 6 && Style == AttackStyle.Melee ? 4 : 6,clock)
            : Ease(blendStart,blendStart+5,clock);
        float back = clip.hero == 3 ? Ease(Beat.recovery-5,Beat.recovery,age)
            : clip.hero == 1 ? Ease(Beat.rest-7,Beat.rest+9,age) : Ease(Beat.rest-4,Beat.rest+10,age);
        var rootPose = clip.tracks[0];
        var offset = Position(Vector3.Lerp(rootPose.Position(key),rootPose.Position(tail),weight));
        var angle = Quaternion.Lerp(rootPose.Rotation(key),rootPose.Rotation(tail),weight);
        var end = body == root ? home : body.parent.TransformPoint(basePosition);
        var turn = body == root ? homeTurn : body.parent.rotation * baseTurn;
        body.SetPositionAndRotation(Vector3.Lerp(Vector3.Lerp(fromPosition[0],home+facing*(offset*clip.scale),into),end,back),
            Quaternion.Slerp(Quaternion.Slerp(fromRotation[0],facing*angle,into),turn,back));
        // 마지막 프레임은 콤보가 끝난 뒤 각 직업의 LateUpdate가 처리한다.
        if (back > 0 && SinceHit+.0001f < Beat.recovery)
        {
            if (actor.Berserker) actor.Berserker.PrepareComboRest();
            else if (actor.Assassin) actor.Assassin.PrepareComboRest();
        }
        for (int i=1; i<joints.Length; i++)
        {
            var part = joints[i];
            if (!part) continue;
            var bone = clip.tracks[i];
            var p = bone.Position(key);
            var q = bone.Rotation(key);
            if (weight>0)
            {
                p = Vector3.Lerp(p,bone.Position(tail),weight);
                q = Quaternion.Lerp(q,bone.Rotation(tail),weight);
            }
            float enter = into;
            if (clip.hero == 1 && blendStart>0 && ((i>=75 && i<105) || part==gear.Shield))
                enter = Ease(blendStart,blendStart+9,clock);
            if (enter<1)
            {
                p = Vector3.Lerp(fromPosition[i],p,enter);
                q = Quaternion.Slerp(fromRotation[i],q,enter);
            }
            if (clip.hero == 1)
            {
                var parent = joints[bone.parent];
                if (!parent || part == gear.Bow) continue;
                p = parent.position+parent.rotation*(p*clip.scale);
                q = parent.rotation*q;
                if (back>0)
                {
                    p = Vector3.Lerp(p,part.position,back);
                    q = Quaternion.Slerp(q,part.rotation,back);
                }
                part.SetPositionAndRotation(p,q);
            }
            else
            {
                if (back>0)
                {
                    p = Vector3.Lerp(p,part.localPosition,back);
                    q = Quaternion.Slerp(q,part.localRotation,back);
                }
                part.SetLocalPositionAndRotation(p,q);
            }
        }
        if (clip.hero == 1)
        {
            Quaternion tilt = Quaternion.identity;
            if (Style == AttackStyle.Ranged)
            {
                var bow = clip.tracks[clip.tracks.Length-1];
                tilt = Quaternion.Lerp(bow.Rotation(key),bow.Rotation(tail),weight);
            }
            AlignWeapon(tilt);
        }
    }

    float SourceTime()
    {
        bool blade = Style == AttackStyle.Melee, ranged = Style == AttackStyle.Ranged;
        float release = blade ? AdventurerMotion.BladeHit : ranged ? AdventurerMotion.BowRelease : AdventurerMotion.SpellRelease;
        if (SinceRelease < -.0001f) return Mathf.Lerp(.012f,release,Mathf.InverseLerp(index==0 ? 0 : clip.strikes[index-1].hit+5,Beat.release,clock));
        if (blade) return Mathf.Lerp(release,.75f,Mathf.InverseLerp(2,34,SinceHit));
        float hit = ranged ? AdventurerMotion.BowHit : AdventurerMotion.SpellHit;
        return SinceHit<0 ? Mathf.Lerp(release+.00001f,hit,Mathf.InverseLerp(Beat.release,Beat.hit,clock)) :
            Mathf.Lerp(hit,.78f,Mathf.InverseLerp(0,33,SinceHit));
    }
}
