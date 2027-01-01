using UnityEngine;
using static UnityEngine.Mathf;

namespace OZGL4.Monsters
{
    public sealed partial class BernKnight
    {
        Vector3 socketTip;
        Vector3 openingGrip;
        Quaternion openingFacing;
        float lowerSpan;

        void TakeSpirit()
        {
            spirit.Wield(true);
            Transform anchor = spirit.Relic;
            if (spirit.Role == BossAlly.Bram && spirit.TryGetComponent<BernRelic>(out var relic))
            {
                socketOffset = anchor.InverseTransformPoint(relic.steel.transform.position);
                var dimensions = relic.steel.transform.localScale;
                socketScale = new Vector3(1/dimensions.x, 1/dimensions.y, 1/dimensions.z);
                socketOffset = Vector3.Scale(socketOffset, socketScale);
            }
            openingGrip = anchor.position;
            openingFacing = anchor.rotation;
            // 부유 무기의 원점은 메시의 중앙이다. 손잡이가 원점인 본체의 검과 길이 계산이 다르다.
            socketTip = Quaternion.Inverse(openingFacing) * (spirit.Origin - openingGrip);
            lowerSpan = Max(.04f, socketTip.magnitude);
        }

        // 복귀 중에는 리본을 걷는다. 타격 뒤 돌아오는 창을 다음 공격으로 오해하지 않게 한다.
        internal float FlightLight(BossCompanion arm)
        {
            if (!arm || arm != spirit || ticket == null || still) return 0;
            float t = seconds - hitAt;
            return ticket.Blow switch
            {
                BernBlow.Cut or BernBlow.ReturnCut => Span(-.209f,-.131f,.062f,.167f,t),
                BernBlow.Plunge => Span(-.33f,-.20f,.024f,.079f,t),
                BernBlow.Spear => Span(-.319f,-.235f,-.014f,.047f,t) * .585f,
                BernBlow.Thrust => Span(-.18f,-.106f,.016f,.058f,t) * .44f,
                _ => 0
            };
        }

        void AttackArm()
        {
            switch (ticket.Blow)
            {
                case BernBlow.Cut:
                case BernBlow.ReturnCut: CrossCut(); break;
                case BernBlow.Thrust:
                case BernBlow.Spear: LaunchLance(); break;
                case BernBlow.Plunge: DropBlade(); break;
                case BernBlow.Aim: TakeAim(); break;
                case BernBlow.Restore: OfferLight(); break;
            }
        }

        // 판정 위치에 날을 맞춘다. 공격 준비와 회수 시작 시에만 외부 자세와 섞는다.
        void CastArm(Vector3 position, Quaternion facing, float load, float recover)
        {
            var here = Vector3.Lerp(openingGrip, position, load);
            var look = Quaternion.Slerp(openingFacing, facing, load);
            spirit.Relic.SetPositionAndRotation(Vector3.Lerp(here, spirit.Rest, recover),
                Quaternion.Slerp(look, spirit.GripRotation, recover));
        }

        void CrossCut()
        {
            bool returning = ticket.Blow == BernBlow.ReturnCut;
            Vector3 rest = spirit.Rest;
            Vector3 target = Recipient;
            var forward = Vector3.ProjectOnPlane(target - rest, Vector3.up).normalized;
            var across = Vector3.Cross(Vector3.up, forward);
            float t = seconds - hitAt;
            // 첫 칼은 오른쪽 어깨부터 내리고 반대쪽에서 아래를 파고든다.
            // 두 궤적의 교차점에서 각속도가 가장 크고, 궤적 끝에 이르러 멎는다.
            float wind = returning ? .157f : .181f;
            float finish = returning ? .190f : .165f;
            float sign = returning ? -1 : 1;
            float curve = Sin(PI * .5f * Clamp(t / (t < 0 ? wind : finish), -1, 1));
            float angle = -sign * curve * (t < 0 ? (returning ? 67 : 78) : (returning ? 83 : 67));
            bool stopped = ticket.FullyBlocked;
            if (stopped && t > 0)
            {
                float bounce = Fade(0,.106f,t);
                angle = sign * (27 * bounce - (continuous ? 94 : 9) * Fade(.103f,.218f,t));
            }
            float plane = returning ? Lerp(.424f, .76f, Fade(-wind,.093f,t)) : .424f;
            var side = (across + Vector3.up * plane).normalized;
            var normal = Vector3.Cross(forward, side).normalized;
            var axis = Quaternion.AngleAxis(angle, normal) * forward;
            float edge = returning ? -23 : 19;
            var orientation = Quaternion.AngleAxis(edge, axis) * Quaternion.LookRotation(normal, axis);
            float depth = stopped ? .944f : returning ? .607f : .489f;
            var pivot = target - forward * (lowerSpan * (depth + .906f));
            float pull = stopped ? .304f * Fade(.008f,.136f,t) : 0;
            float clear = Max(0, -axis.y * 1.87f * lowerSpan - .666f);
            // 이음 동작도 실제 첫 베기의 끝점에서 시작한다. 몸에 꽂힌 채 제자리에서 회전하지 않는다.
            float push = Fade(0, hitAt - wind * .56f, seconds);
            float returningHome = continuous ? 0 : Fade(finish * .74f, duration - hitAt, t);
            var center = pivot + axis * (.906f * lowerSpan) - forward * (pull + curve * curve * .151f);
            center += Vector3.up * (clear + .12f * curve * curve);
            CastArm(center, orientation, push, returningHome);
            float height = returning && continuation ? .126f : .541f;
            spirit.Relic.position += Vector3.up * (height * Sin(PI * push) + .463f * Sin(PI * returningHome));
        }

        void LaunchLance()
        {
            bool thrown = ticket.Blow == BernBlow.Spear;
            var rest = spirit.Rest;
            var target = Recipient;
            float t = seconds - hitAt;
            var forward = (target - rest).normalized;
            float lift = thrown ? .746f : .126f;
            float drive = thrown ? .313f : .207f;
            float brace = Fade(0, hitAt - drive, seconds);
            var back = rest + Vector3.up * lift - forward * (thrown ? .605f : .398f);
            float s = InverseLerp(-drive,0,t);
            float reach = s * s * (1.74f - .74f * s);
            var path = (target - back).normalized;
            float hook = thrown ? .336f : .018f;
            var tangent = (path + Vector3.up * (hook * (1 - 2 * reach))).normalized;
            var orientation = Quaternion.FromToRotation(openingFacing * socketTip, tangent) * openingFacing;
            float depth = ticket.FullyBlocked ? 0 : thrown ? .167f : .106f;
            float impact = !ticket.FullyBlocked ? .107f * Fade(.004f,.063f,t) : -.236f * Fade(0,.084f,t);
            var point = target - orientation * socketTip + tangent * (depth + impact);
            var center = Vector3.Lerp(back, point, reach);
            center.y += (thrown ? .462f : .022f) * Sin(PI * reach);
            var recall = Fade(thrown ? .135f : .093f, duration - hitAt,t);
            // 찌른 뒤에도 축을 유지한 채 먼저 창을 뽑고 나서 세운다.
            var control = rest - forward * .26f;
            control.y += thrown ? 1.19f : .108f;
            var line = Vector3.Lerp(Vector3.Lerp(center, control, recall), Vector3.Lerp(control,rest,recall),recall);
            var twist = Fade(.314f,1,recall);
            spirit.Relic.SetPositionAndRotation(Vector3.Lerp(openingGrip,line,brace), Quaternion.Slerp(
                Quaternion.Slerp(openingFacing, orientation, brace), spirit.GripRotation, twist));
        }

        void DropBlade()
        {
            float t = seconds - hitAt;
            var target = Recipient;
            var flat = Vector3.ProjectOnPlane(target-spirit.Rest,Vector3.up).normalized;
            var dive = (Vector3.down + flat * .278f).normalized;
            var blade = Quaternion.AngleAxis(24,dive) * Quaternion.FromToRotation(openingFacing * socketTip,dive) * openingFacing;
            float raise = Fade(0, hitAt - .336f, seconds);
            // 정점에서 칼끝을 잠시 세웠다가 검의 무게를 실어 낙하시킨다.
            float drop = InverseLerp(-.294f,0,t);
            float flight = drop * drop * (.79f + .21f * drop);
            float height = 3.788f;
            float embed = ticket.FullyBlocked ? -.132f * Fade(.006f,.11f,t) :
                .284f * Fade(0,.071f,t) - .128f * Fade(.072f,.19f,t);
            var tip = target + dive * (embed - height * (1 - flight));
            var impact = tip - blade * socketTip;
            float extract = Fade(.222f,.394f,t);
            var rise = Vector3.up * (.735f * extract);
            float back = Fade(.283f,duration-hitAt,t);
            CastArm(impact+rise, blade, raise, back);
            spirit.Relic.position += Vector3.up * (.444f * Sin(PI * raise) + 1.184f * Sin(PI * back));
        }

        void TakeAim()
        {
            var turn = spirit.GripRotation;
            var spot = spirit.Rest;
            if (spirit.Role == BossAlly.LanceEcho)
            {
                var target = spirit.Sight - spot;
                turn = Quaternion.FromToRotation(turn * socketTip, target) * turn;
                spot -= target.normalized * .36f;
            }
            else
            {
                // 첫 턴에 검끝을 아래로 돌려 다음 낙하 지점을 가리킨다.
                spirit.RaiseBlade(Fade(0,hitAt,seconds));
                var sight = Vector3.ProjectOnPlane(spirit.Sight-spot,Vector3.up).normalized;
                var line = (sight * .734f + Vector3.down).normalized;
                turn = Quaternion.FromToRotation(openingFacing * socketTip, line) * openingFacing;
                spot += Vector3.up * (.581f + .089f * Sin(PI * Fade(0,hitAt,seconds)));
            }
            CastArm(spot,turn,Fade(0,hitAt,seconds),Fade(hitAt+.055f,duration,seconds));
        }

        void OfferLight()
        {
            var origin = spirit.Rest;
            var aim = (Recipient-origin).normalized;
            float sent = hitAt - .53f;
            float raise = Fade(0,sent+.134f,seconds);
            float lower = Fade(hitAt-.056f,duration,seconds);
            float give = Span(sent-.187f,sent+.023f,sent+.129f,hitAt,seconds);
            var staff = (Vector3.up + aim * (.427f + .501f * give)).normalized;
            var facing = Quaternion.FromToRotation(openingFacing * socketTip, staff) * openingFacing;
            var palm = origin + Vector3.up * (.506f - .148f * give) + aim * (.242f * give);
            CastArm(palm, facing, raise,lower);
        }
    }
}
