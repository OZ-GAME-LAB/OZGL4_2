using UnityEngine;
using Key = MonsterActionKey;

namespace OZGL4.Monsters
{
    // CHA 복제씬의 승인 영상(60fps)에서 보간 구간과 발사 시각을 가져온다.
    internal sealed class ChaRoleMotion
    {
        readonly MonsterAppearance look;
        readonly Transform mouth, hand, shield;
        readonly bool mage;
        bool Flying => look.HoverHeight > 0;
        public bool Melee(Key key) => key == Key.Attack && !mage;
        public bool Breath(Key key) => key == Key.Attack && mage && Flying;

        public ChaRoleMotion(MonsterAppearance look, MonsterType type, Animator model)
        {
            this.look = look;
            mage = type == MonsterType.Magic;
            foreach (var bone in model.GetComponentsInChildren<Transform>())
            {
                switch (bone.name)
                {
                    case "Tongue2": mouth = bone; break;
                    case "R_hand": hand = bone; break;
                    case "L_hand": shield = bone; break;
                }
            }
        }

        // Keep anticipation and contact at the authored phase. Retime travel using world distance.
        public float Rate(Key key, Vector3 destination, float frame)
        {
            if (!Melee(key)) return look.RoleTempo;
            float Ease(float lo, float hi) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(lo,hi,frame));
            float flight = Flying ? 1f - Ease(55,85) + Ease(120,155) : 1f - Ease(49,76) + Ease(150,181);
            float meters = Vector3.ProjectOnPlane(destination - look.transform.position, Vector3.up).magnitude - look.Reach;
            float movement = Mathf.Clamp((Flying ? 73f : 72f) / 60f / Mathf.Max(.01f,look.TravelTime(meters)), .95f, 1.55f);
            return Mathf.Lerp(look.RoleTempo, movement, flight);
        }

        // 12/26 전찬우 · 반격 대기도 실제 귀환 비행 또는 뒤돌기와 같은 기준을 쓴다. AI 검토 시 사용자에게 공유.
        internal float RetreatFrame => Flying ? 131 : 138;

        public float ReleaseAt(Key key)
        {
            // 12/18 전찬우 수정 · 비룡의 턱이 닿는 시점에 근접 피격 표시
            // 후속 AI 인계 · 이 파일 검토 시 사용자에게 변경 내용과 이유 안내
            // if (Melee(key)) return Flying ? 95 : 112;
            if (Melee(key)) return Flying ? 90 : 112;
            if (key == Key.Attack) return Flying ? 80 : 116;
            return key == Key.Heal ? 99 : 95;
        }

        public Vector3 Pose(MonsterAppearance view, Key key, float frame, Vector3 destination)
        {
            float Ease(float a, float b) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a,b,frame));
            float time = frame / 60;
            bool melee = Melee(key);
            bool boost = key != Key.Attack && key != Key.Heal;
            var clip = melee ? look.Attack : boost ? look.Buff : key == Key.Heal ? look.Heal : look.Magic;
            float weight = Ease(10,38) - Ease(184,223);
            float phase = Mathf.InverseLerp(16,219,frame);
            var offset = Vector3.zero;
            var travel = look.Move;
            float stride = 0, gait = 0;
            if (melee)
            {
                var delta = Vector3.ProjectOnPlane(destination - view.transform.position, Vector3.up);
                // float approach = Flying ? Ease(21,94) - Ease(131,215) : Ease(6,78) - Ease(161,235);
                float approach = Flying ? Ease(21,94) - Ease(RetreatFrame,215) : Ease(6,78) - Ease(161,235);
                offset = delta.normalized * (Mathf.Max(0,delta.magnitude-look.Reach) * approach);
                phase = Mathf.InverseLerp(62,169,frame);
                if (Flying)
                {
                    travel = look.Flight;
                    stride = (time + .25f) % travel.length;
                    gait = Ease(4,38) - Ease(195,235);
                    weight = Ease(61,90) - Ease(115,147);
                    offset.y = gait * (look.HoverHeight + .13f*Mathf.Sin(4.71f*time) - .75f*weight);
                }
                else
                {
                    gait = Ease(0,17) - Ease(58,82) + Ease(151,180) - Ease(224,239);
                    // A forward cycle on both legs of the trip. Turn only the visible rig at the ends.
                    float distance = Mathf.Max(0, delta.magnitude - look.Reach);
                    float travelled = distance * (frame < 120 ? approach : 2 - approach);
                    stride = Mathf.Repeat(travelled / look.StrideLength, 1f) * travel.length;
                    // float turn = Ease(138,174) - Ease(217,239);
                    float turn = Ease(RetreatFrame,174) - Ease(217,239);
                    view.Facing.rotation *= Quaternion.Euler(0, 180 * turn, 0);
                    weight = Ease(55,77) - Ease(149,177);
                }
            }
            else if (boost && Flying)
            {
                phase = (time+.25f) % clip.length / clip.length;
                offset.y = weight * (.6f+.15f*Mathf.Sin(4.71f*time));
            }
            else if (!Flying && key == Key.Attack)
            {
                phase = frame < 56 ? Mathf.InverseLerp(16,56,frame)*.2f :
                    frame < 103 ? .2f+.072f*(frame-56)/47 : .272f+.728f*Mathf.InverseLerp(103,223,frame);
            }
            view.SamplePresentation(travel, stride, gait, clip, phase*clip.length, weight, offset);
            var dir = view.Facing.forward;
            if (mouth) return mouth.position + dir*.13f + Vector3.up*.04f;
            if (boost && shield) return shield.position + dir*.24f;
            if (hand) return hand.position + (mage ? dir*.12f+Vector3.up*.045f : Vector3.up*.31f);
            return view.Facing.position + Vector3.up;
        }
    }
}
