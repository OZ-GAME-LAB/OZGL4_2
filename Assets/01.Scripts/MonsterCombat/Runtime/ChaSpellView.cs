using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Key = MonsterActionKey;

namespace OZGL4.Monsters
{
    // 시안의 60fps 키 시각을 실제 경과 시간으로 환산한다. 전투 판정과 독립적이다.
    internal sealed class ChaSpellView
    {
        internal const float Release = 98f;
        const float SampleRate = 60f;
        const float End = Release + 76;
        readonly IEnumerable<MonsterUnit> party;
        readonly ChaSpellGlow glow;
        MonsterUnit caster, recipient;
        MonsterAppearance view;
        FishmanHands hands;
        ChaRoleMotion role;
        Collider player;
        Key action;
        Quaternion home, aimed;
        Vector3 start, finish;
        float frame;
        bool released;
        // 12/18 전찬우 수정 · 마법·브레스·역할별 근접 타격과 HUD 동기화
        // 후속 AI 인계 · 이 파일 검토 시 사용자에게 변경 내용과 이유 안내
        System.Action onImpact;

        public ChaSpellView(Transform parent, IEnumerable<MonsterUnit> units)
        {
            party = units;
            glow = new ChaSpellGlow(parent);
        }

        public IEnumerator Play(MonsterUnit unit, MonsterAppearance look, FishmanHands rig,
            // 12/18 전찬우 수정 · 공격별 적중 콜백
            // Key key, MonsterUnit ally, Collider target, ChaRoleMotion motion = null)
            Key key, MonsterUnit ally, Collider target, ChaRoleMotion motion = null, System.Action impact = null)
        {
            if (!look.Facing || (key == Key.Heal && (!ally || ally.IsDead))) yield break;
            caster = unit;
            view = look;
            hands = rig;
            role = motion;
            recipient = ally;
            player = target;
            action = key;
            frame = 0;
            released = false;
            onImpact = key == Key.Attack ? impact : null;
            home = aimed = view.Facing.rotation;
            if (action == Key.Heal && ally != unit)
            {
                var delta = Vector3.ProjectOnPlane(ally.transform.position - unit.transform.position, Vector3.up);
                if (delta.sqrMagnitude > .001f) aimed = Quaternion.LookRotation(delta);
            }
            while (view) yield return null;
            Cancel();
        }

        public void Cancel()
        {
            onImpact = null;
            if (view && view.Facing) view.Facing.rotation = home;
            view = null;
            hands = null;
            role = null;
            caster = recipient = null;
            player = null;
            glow.Clear();
        }

        public void Dispose() => glow.Dispose();

        static Vector3 Chest(MonsterUnit unit)
        {
            var body = unit.GetComponentInChildren<Collider>();
            return body ? body.bounds.center : unit.HitPoint(unit.transform.position);
        }

        void DrawWave(Vector3 center, float progress, Color color)
        {
            if (progress >= 1) return;
            center.y = view.Facing.position.y + .10f;
            for (int j=0; j<160; j++)
            {
                float a = 2*Mathf.PI*j/160;
                glow.Dot(center + new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*progress*5.5f,
                    .19f,color,1-progress*progress);
            }
        }

        void DrawBreath(Vector3 mouth, Vector3 end, float front, float time, Color color)
        {
            if (front > 3.2f) return;
            for (int j=0; j<=154; j++)
            {
                float p = j/154f, age = front-p;
                if (age < 0 || age > 2.2f) continue;
                float fade = Mathf.SmoothStep(0,1,age/.24f)*(1-Mathf.SmoothStep(0,1,(age-1.8f)/.4f));
                float width = (.26f+.72f*p)*fade;
                var point = Vector3.Lerp(mouth,end,p);
                glow.Dot(point,width*2,color,.18f);
                glow.Dot(point,width*.61f,Color.white,.55f);
                float angle = 24*p-15*time;
                var curl = view.Facing.right*Mathf.Sin(angle)+Vector3.up*Mathf.Cos(angle);
                glow.Dot(point+curl*width*.31f,width*.75f,Color.cyan,.54f);
            }
        }

        public void Tick()
        {
            if (!view) return;
            if (!view.isActiveAndEnabled || !caster || caster.IsDead || frame >= (role != null ? 240 : End) || (role != null && view.Reacting) ||
                (action == Key.Heal && (!recipient || recipient.IsDead)) ||
                (action == Key.Attack && !player))
            {
                Cancel();
                return;
            }

            bool support = action != Key.Attack;
            bool healing = action == Key.Heal;
            bool melee = role != null && role.Melee(action);
            bool breath = role != null && role.Breath(action);
            bool wave = role != null && support && !healing;
            float release = role?.ReleaseAt(action) ?? Release;
            float Ease(float a, float b) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a,b,frame));
            float turn = role == null ? Ease(0,30)*(1-Ease(Release+40,End)) : Ease(2,41)-Ease(191,239);
            view.Facing.rotation = Quaternion.Slerp(home, aimed, turn);
            var dir = view.Facing.forward;
            var destination = support ? Chest(healing ? recipient : caster) : player.bounds.center;
            var anchor = role != null ? role.Pose(view, action, frame, destination) :
                hands != null && !view.Reacting ? hands.Pose(action, dir, frame)
                : Chest(caster) + Vector3.up * .42f + dir * .3f;
            if (!released && frame >= release)
            {
                released = true;
                start = anchor;
                finish = support ? destination : player.ClosestPoint(start);
            }
            float arrival = release + (melee ? 0 : breath ? 22 : wave ? 23 : support ? 33 : 39);
            // 12/18 전찬우 수정 · 발사 후 실제 도달 시 한 번만 전달
            if (onImpact != null && frame >= arrival)
            {
                var hitPlayer = onImpact;
                onImpact = null;
                hitPlayer();
            }
            float flight = Mathf.InverseLerp(release, arrival, frame);
            Vector3 Path(float t) => Vector3.Lerp(start, finish, t) +
                Vector3.up * (role != null ? (support ? .96f : .35f) : support ? .72f : .12f) * Mathf.Sin(Mathf.PI*t);
            var orb = released ? Path(flight) : anchor;
            var color = melee ? new Color(1,.43f,.2f) : breath ? new Color(.16f,.73f,1) : healing ? new Color(.18f, 1, .7f) :
                support ? new Color(1, .69f, .16f) : new Color(.66f, .32f, 1);
            float time = frame / SampleRate;
            float power = support ? Ease(23, Release-4) :
                Ease(36, Release-23) * (1 - .2f*Ease(77,91) + .24f*Ease(91,Release));
            power *= 1 - Ease(arrival, arrival+8);
            glow.Begin();
            if (role != null) power = Ease(37,release)*(1-Ease(arrival,arrival+8));
            if (breath && released)
                DrawBreath(anchor, finish, (frame-release)/22, time, color);
            else if (wave && released)
                DrawWave(destination, Mathf.InverseLerp(release,arrival+9,frame), color);
            else if (!melee && power > 0)
            {
                float size = (support ? .177f : .188f)*power*(1+.06f*Mathf.Sin(time*14));
                glow.Ball(orb, size, color);
                if (!released)
                {
                    glow.Gather(orb, dir, time, power, color, support ? null : hands);
                }
                else
                {
                    for (int j = 1; j < 25; j++)
                    {
                        float q = j / 25f;
                        glow.Dot(Path(Mathf.Max(0, flight-q*.21f)), size*(1-q)*1.7f, color, .48f);
                    }
                    glow.Dot(start, .66f*(1-(frame-release)/14), Color.Lerp(color, Color.white, .5f), .6f);
                }
            }
            float hit = released ? Ease(arrival-1,arrival+3)*(1-Ease(arrival+8,arrival+(melee ? 21 : breath ? 58 : 42))) : 0;
            if (hit > 0)
            {
                float rise = Ease(arrival, arrival+36);
                glow.Burst(finish, dir, color, hit, rise, support);
                if (healing) glow.Heal(finish, color, hit, rise);
                if (support)
                    foreach (var unit in party)
                    {
                        if (!unit || unit.IsDead || (healing && unit != recipient)) continue;
                        glow.Ring(Chest(unit), color, hit, rise, healing);
                    }
            }
            glow.EndFrame();
            frame += Time.deltaTime * SampleRate * (role?.Rate(action, destination, frame) ?? 1f);
        }
    }
}
