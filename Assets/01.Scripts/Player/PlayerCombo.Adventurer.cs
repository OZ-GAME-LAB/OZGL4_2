using UnityEngine;

internal sealed partial class PlayerCombo
{
    bool guarded;
    Quaternion upperArm;
    readonly Quaternion[] fingers = new Quaternion[20];

    void Update() => Unguard();

    void Unguard()
    {
        if (!guarded) return;
        guarded = false;
        if (joints[76]) joints[76].localRotation = upperArm;
        for (int j=0; j<fingers.Length; ++j)
            if (joints[79+j]) joints[79+j].localRotation = fingers[j];
        if (gear && gear.Shield) gear.Shield.SetLocalPositionAndRotation(guardRest,guardGrip);
    }

    // 도약 중 방패가 등 너머로 돌아가지 않게 왼쪽 어깨와 손가락을 함께 접는다.
    void GuardArm()
    {
        var state = rig.IsInTransition(0) ? rig.GetNextAnimatorStateInfo(0) : rig.GetCurrentAnimatorStateInfo(0);
        float t = state.normalizedTime;
        if (guarded || !state.IsName("Base Layer.Attack") || t<=0 || t>.78f || !joints[6]) return;
        var arm = joints[76];
        var shield = gear.Shield;
        var x = (joints[106].position-arm.position).normalized;
        var z = Vector3.Cross(x,joints[6].position-joints[1].position).normalized;
        if (z.sqrMagnitude<.96f) return;
        Vector3 axis = -28*x-14*Vector3.Cross(z,x).normalized;
        var lift = Quaternion.AngleAxis(axis.magnitude*Window(t,0,.131014f,.230822f,.301678f),axis.normalized);
        upperArm = arm.localRotation;
        guardRest = shield.localPosition;
        guardGrip = shield.localRotation;
        guarded = true;
        var reach = arm.position+lift*(shield.position-arm.position);
        var turn = lift*shield.rotation;
        arm.rotation = lift*arm.rotation;
        shield.SetPositionAndRotation(reach,turn);
        for (int j=0; j<fingers.Length; ++j)
        {
            var finger = joints[79+j];
            if (!finger) continue;
            fingers[j] = finger.localRotation;
            finger.localRotation = Quaternion.Slerp(fingers[j],clip.tracks[79+j].Rotation(Beat.hit),Ease(0,.111464f,t));
        }
    }

    Vector3 AtContact(int id, Vector3 offset)
    {
        while (id > 0)
        {
            var track = clip.tracks[id];
            offset = track.Position(Beat.hit)+track.Rotation(Beat.hit)*offset;
            id = track.parent;
        }
        var origin = clip.tracks[0];
        return home+facing*((Position(origin.Position(Beat.hit))+origin.Rotation(Beat.hit)*offset)*clip.scale);
    }

    Vector3 ArrowFingers => (joints[114].position + joints[118].position) * .5f;

    // 적의 높이가 바뀌어도 오른손 손가락과 화살이 한 선에 오도록 팔꿈치의 굽힘 방향을 유지한다.
    void FollowString(Vector3 forward)
    {
        float weight = Window(SinceRelease,-10,-3,0,5);
        if (weight<=0) return;
        var upper = joints[106];
        var elbow = joints[107];
        var hand = joints[108];
        var saved = hand.rotation;
        var correction = Vector3.ProjectOnPlane(adventurer.ArrowRest-ArrowFingers,forward);
        var goal = hand.position+Vector3.ClampMagnitude(correction,.066f)*weight;
        var start = upper.position;
        float a = Vector3.Distance(start,elbow.position);
        float b = Vector3.Distance(elbow.position,hand.position);
        float d = Mathf.Clamp(Vector3.Distance(start,goal),Mathf.Abs(a-b)+.003f,a+b-.001f);
        var aim = (goal-start).normalized;
        var side = Vector3.ProjectOnPlane(elbow.position-start,aim).normalized;
        if (side.sqrMagnitude<.9f || d<=0) return;
        float along = (a*a-b*b+d*d)/(2*d);
        var bend = aim*along+side*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
        upper.rotation = Quaternion.FromToRotation(elbow.position-start,bend)*upper.rotation;
        elbow.rotation = Quaternion.FromToRotation(hand.position-elbow.position,start+aim*d-elbow.position)*elbow.rotation;
        hand.rotation = saved;
    }

    void AlignWeapon(Quaternion tilt)
    {
        if (Style == AttackStyle.Ranged)
        {
            var bow = gear.Bow;
            var palm = joints[78];
            var seat = palm.position+palm.rotation*new Vector3(-.031f,.098f,.025f)*clip.scale;
            var aim = (Point-seat).normalized;
            float show = Ease(-17,-10,clock-clip.strikes[0].release);
            if (leaving) show *= 1-Ease(16,26,SinceRelease);
            bow.rotation = Quaternion.LookRotation(aim,Vector3.up)*tilt*
                Quaternion.Inverse(Quaternion.LookRotation(new Vector3(1,0,1),new Vector3(-1,0,1)));
            bow.localScale = bowSize*(1.29f*show);
            bow.position += seat-adventurer.ArrowRest;
            adventurer.UseString(clip.bow);
            if (show<.01f) return;
            FollowString(aim);
            bool kneeling = Index%3 == 2;
            float pull = Window(SinceRelease,Index==0 ? -15 : kneeling ? -11 : -17,kneeling ? -5 : -8,0,2.4f);
            clip.bow.Pull(ArrowFingers,pull,SinceRelease);
        }
        else if (Style == AttackStyle.Melee && index > 0)
        {
            float gain = Window(SinceHit,-6,-.5f,2,8);
            var hand = joints[108];
            if (gain<=0 || !gear.Sword.IsChildOf(hand)) return;
            var offset = Quaternion.Inverse(gear.Sword.rotation)*(adventurer.Tip-gear.Sword.position)/clip.scale;
            var tip = AtContact(joints.Length-3,offset);
            var palm = AtContact(108,Vector3.zero);
            if ((tip-palm).sqrMagnitude<.01f || (Point-palm).sqrMagnitude<.01f) return;
            var aimAt = Quaternion.FromToRotation(tip-palm,Point-palm);
            var limit = Quaternion.RotateTowards(Quaternion.identity,aimAt,9);
            hand.rotation = Quaternion.Slerp(Quaternion.identity,limit,gain)*hand.rotation;
        }
    }
}
