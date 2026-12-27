using UnityEngine;

internal sealed partial class AssassinActor
{
    static float Ramp(float p, float a, float b) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, p));

    sealed class TurnFoot
    {
        readonly Transform ankle, knee, thigh;
        readonly float side;
        float oldYaw, oldLift;
        internal float yaw, lift;
        Quaternion rotation;
        Vector3 target, pole, sourceAxis;
        float upper, lower;

        internal TurnFoot(Transform foot, float sign)
        {
            ankle = foot;
            knee = ankle.parent;
            thigh = knee.parent;
            side = sign;
        }

        internal void Start() { oldYaw = yaw; oldLift = lift; }
        internal void Reset() { yaw = lift = 0; }

        internal void Step(float angle, float body, float phase)
        {
            float u = Ramp(phase, 0, 1);
            yaw = Mathf.Lerp(oldYaw, angle, u) - angle * body;
            float height = .037f * Ramp(Mathf.Abs(angle - oldYaw), 1, 25);
            lift = Mathf.Lerp(oldLift * (1 - u), height, 4 * u * (1 - u));
        }

        internal void Launch(float angle, float body, float step)
        {
            yaw = (oldYaw - angle * body) * (1 - step);
            lift = oldLift * (1 - step);
        }

        internal float Prepare(Transform root, Vector3 shift, float clearance = 0)
        {
            var twist = Quaternion.AngleAxis(yaw, Vector3.up);
            var arc = root.right * (side * .52f * lift) + Vector3.up * (lift + clearance);
            target = root.position + twist * (ankle.position - root.position) + arc;
            rotation = twist * ankle.rotation;
            var leg = knee.position - thigh.position;
            sourceAxis = (ankle.position - thigh.position).normalized;
            pole = Quaternion.AngleAxis(.65f * yaw, Vector3.up) * Vector3.ProjectOnPlane(leg, sourceAxis);
            upper = leg.magnitude;
            lower = Vector3.Distance(knee.position, ankle.position);
            var d = thigh.position + shift - target;
            float reach = upper + lower - .001f;
            float vertical = Mathf.Sqrt(Mathf.Max(0, reach * reach - d.x * d.x - d.z * d.z));
            return Mathf.Max(0, d.y - vertical);
        }

        internal void Pose()
        {
            var delta = target - thigh.position;
            var axis = delta.normalized;
            var bend = Vector3.ProjectOnPlane(Quaternion.FromToRotation(sourceAxis, axis) * pole, axis);
            if (bend.sqrMagnitude < .000001f || upper < .001f || lower < .001f) return;
            float span = Mathf.Clamp(delta.magnitude, Mathf.Abs(upper - lower) + .0001f, upper + lower - .0001f);
            float along = (upper * upper - lower * lower + span * span) / (2 * span);
            var joint = axis * along + bend.normalized * Mathf.Sqrt(Mathf.Max(0, upper * upper - along * along));
            thigh.rotation = Quaternion.FromToRotation(knee.position - thigh.position, joint) * thigh.rotation;
            knee.rotation = Quaternion.FromToRotation(ankle.position - knee.position, axis * span - joint) * knee.rotation;
            ankle.rotation = rotation;
        }
    }

    Transform hips;
    TurnFoot leftStep, rightStep;
    Quaternion turnFrom, turnTo;
    float turnTime, turnDuration, turnAngle;

    void ClearTurn()
    {
        turnDuration = 0;
        leftStep?.Reset();
        rightStep?.Reset();
    }

    void FaceTarget(float dt)
    {
        Vector3 aim = focus ? focus.position - transform.position : transform.parent.forward;
        aim.y = 0;
        if (aim.sqrMagnitude < .001f) return;
        var goal = Quaternion.LookRotation(aim);
        if (!hips || leftStep == null || rightStep == null) { transform.rotation = Quaternion.RotateTowards(transform.rotation, goal, 360 * dt); return; }
        if (turnDuration == 0 || Quaternion.Angle(turnTo, goal) > 1.5f)
        {
            turnFrom = transform.rotation;
            turnTo = goal;
            turnAngle = Vector3.SignedAngle(transform.forward, aim, Vector3.up);
            if (turnDuration == 0 && Mathf.Abs(turnAngle) < .35f) return;
            turnTime = 0;
            turnDuration = Mathf.Clamp(.12f + Mathf.Abs(turnAngle) * .0046f, .16f, .40f);
            leftStep.Start();
            rightStep.Start();
        }
        turnTime += dt;
        float t = Mathf.Min(1, turnTime / turnDuration);
        float body = Ramp(t, .025f, .93f);
        transform.rotation = Quaternion.Slerp(turnFrom, turnTo, body);
        if (t >= 1) { ClearTurn(); return; }
        float lead = t / .54f, trail = (t - .46f) / .54f;
        leftStep.Step(turnAngle, body, turnAngle > 0 ? trail : lead);
        rightStep.Step(turnAngle, body, turnAngle > 0 ? lead : trail);
        PoseTurn();
    }

    void PoseTurn()
    {
        float lateral = leftStep.lift - rightStep.lift;
        var shift = transform.right * (.31f * lateral) - Vector3.up * (.19f * (leftStep.lift + rightStep.lift));
        float lower = Mathf.Max(leftStep.Prepare(transform, shift), rightStep.Prepare(transform, shift));
        hips.position += shift - Vector3.up * Mathf.Min(.026f, lower);
        leftStep.Pose();
        rightStep.Pose();
    }

    float CastTurn
    {
        get
        {
            float u = Mathf.Clamp01(age / 11);
            return Ramp(u, 0, 1) + castLead * u * (1 - u) * (1 - u);
        }
    }

    void ReleaseTurn(float dt)
    {
        if (turnDuration <= 0) return;
        if (action is Move.Throw or Move.Fire)
        {
            // 투척 직전 반대쪽을 고르면 몸을 돌리는 11프레임 안에 두 번째 발도 딛는다.
            float t = age / 11;
            if (t >= 1) { ClearTurn(); return; }
            float body = CastTurn;
            float first = t / .5f, second = (t - .32f) / .68f;
            leftStep.Step(turnAngle, body, turnAngle > 0 ? second : first);
            rightStep.Step(turnAngle, body, turnAngle > 0 ? first : second);
            PoseTurn();
            return;
        }
        if (action == Move.Cut)
        {
            // 도약을 시작한 네 프레임 동안 돌던 발의 각도를 나눠서 푼다.
            // 가속과 검이 닿는 시점은 원래 클립에 맡긴다.
            if (age >= 5) { ClearTurn(); return; }
            float body = Ramp(age, 0, 7);
            float step = Ramp(age, .55f, 5f);
            leftStep.Launch(turnAngle, body, step);
            rightStep.Launch(turnAngle, body, step);
            PoseTurn();
            return;
        }
        float release = dt / .074f;
        SettleFoot(leftStep);
        SettleFoot(rightStep);
        if (leftStep.yaw == 0 && rightStep.yaw == 0 && leftStep.lift == 0 && rightStep.lift == 0)
            ClearTurn();
        else PoseTurn();

        void SettleFoot(TurnFoot foot)
        {
            foot.yaw = Mathf.MoveTowards(foot.yaw, 0, 42 * release);
            foot.lift = Mathf.MoveTowards(foot.lift, 0, .037f * release);
        }
    }

}
