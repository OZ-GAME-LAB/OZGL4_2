using System;
using UnityEngine;
using GameLab.UI;

// 모험가의 첫 도약은 원래 보정 뒤에서 받고, 무기 궤적과 투사체는 최종 손 위치를 읽게 한다.
[DefaultExecutionOrder(-30), DisallowMultipleComponent]
internal sealed partial class PlayerCombo : MonoBehaviour
{
    readonly ComboClip[] library = new ComboClip[3];
    PlayerAttackMotion motion;
    PlayerAnimation actor;
    Animator rig;
    Transform root, target, body;
    PlayerWeaponVisual gear;
    AdventurerMotion adventurer;
    internal sealed class Input
    {
        internal readonly Func<bool> Waiting, Consume;
        internal readonly Action Prepare;
        internal Input(Func<bool> waiting, Func<bool> consume, Action prepare)
        {
            Waiting = waiting;
            Consume = consume;
            Prepare = prepare;
        }
    }

    Input input;
    Func<Vector3> aim;
    Action contact;
    ComboClip clip;
    ComboClip.Strike Beat => clip.strikes[index];
    internal AttackStyle Style { get; private set; }
    internal int Index => index;
    internal int Hand => Beat.hand;
    internal float SinceHit => clock - Beat.hit;
    internal float SinceRelease => clock - Beat.release;
    internal float Progress => Mathf.InverseLerp(start,Beat.hit,clock);
    internal bool Opening { get; private set; }
    internal float Phase { get; private set; }
    internal Vector3 Point => motion.AttackTarget;
    internal bool Returning => leaving;

    // 입력을 열어도 다음 행동이 없으면 착지 뒤의 잔동작까지 보여 준다.
    int InputFrame => clip.hero switch
    {
        1 => Style == AttackStyle.Melee ? 31 : Style == AttackStyle.Ranged ? 24 : 26,
        4 => Style == AttackStyle.Melee ? 37 : Style == AttackStyle.Ranged ? 23 : 25,
        5 => Style == AttackStyle.Melee ? 47 : Style == AttackStyle.Ranged ? 25 : 26,
        6 => Style == AttackStyle.Melee ? 52 : 31,
        _ => Beat.recovery
    };
    internal bool CanAct => leaving && finished && SinceHit + .0001f >= InputFrame;
    internal float Travel => clock;

    int index, firstFrame;
    float clock, start, blendStart;
    bool leaving, finished;
    Vector3 home, basePosition;
    Quaternion homeTurn, facing, baseTurn;

    void Awake() => enabled = false;

    int generation;

    // 전투 진입 연출 중에 미리 읽어 첫 클릭 때 모션 압축을 풀고 음원을 준비하느라 동작이 늦어지지 않게 한다.
    internal System.Collections.IEnumerator Warm(PlayerAttackMotion source, PlayerAnimation player)
    {
        int ticket = ++generation;
        yield return null;
        if (!player || !source || !source.CanCombo) yield break;
        int id = player.Adventurer;
        bool Current() => this && ticket == generation && source && source.CanCombo && player && player.Adventurer == id;
        for (int i = 0; i < library.Length && Current(); ++i)
        {
            int group = id*10+i;
            if (library[i]?.hero == id && voices.ContainsKey(group)) continue;
            var style = (AttackStyle)i;
            var request = Resources.LoadAsync<TextAsset>(ComboClip.Resource(id,style));
            var audio = Resources.LoadAsync<AudioClip>("ComboVoice"+group);
            yield return request;
            if (!Current()) yield break;
            if (library[i]?.hero != id && request.asset is TextAsset data)
            {
                var bytes = data.bytes;
#if UNITY_WEBGL && !UNITY_EDITOR
                library[i] = ComboClip.Decode(id,style,bytes);
#else
                var task = System.Threading.Tasks.Task.Run(() => ComboClip.Decode(id,style,bytes));
                while (!task.IsCompleted) yield return null;
                if (!Current()) yield break;
                if (task.IsFaulted) { Debug.LogException(task.Exception,this); continue; }
                if (library[i]?.hero != id) library[i] = task.Result;
#endif
            }
            yield return audio;
            if (!Current()) yield break;
            if (library[i]?.hero == id) CacheSounds(group, library[i], audio.asset as AudioClip);
        }
    }

    internal bool Bind(PlayerAnimation player, Transform pivot, AttackStyle style)
    {
        int hero = player.Adventurer;
        var animationRig = player.VisualAnimator;
        if (!pivot || !animationRig || !animationRig.isActiveAndEnabled || (int)style is < 0 or > 2) return false;
        if (hero == 1 && (pivot != animationRig.transform || !animationRig.isHuman ||
            !TryGetComponent(out gear) || !gear.HasLoadout)) return false;
        var data = library[(int)style];
        if (data == null || data.hero != hero)
            library[(int)style] = data = ComboClip.Load(hero,style);
        if (data == null) return false;
        Style = style;
        clip = data;
        actor = player;
        rig = animationRig;
        root = pivot;
        body = rig.transform;
        return BindPose();
    }

    internal void Begin(PlayerAttackMotion source, Transform unit, Input next, Func<Vector3> measure, Action hit)
    {
        motion = source;
        target = unit;
        input = next;
        aim = measure;
        contact = hit;
        index = 0;
        firstFrame = Time.frameCount;
        clock = start = blendStart = Phase = 0;
        ending = 0;
        leaving = finished = false;
        home = root.position;
        homeTurn = root.rotation;
        basePosition = body.localPosition;
        baseTurn = body.localRotation;
        var line = Vector3.ProjectOnPlane(Point-home,Vector3.up);
        facing = line.sqrMagnitude > .0001f ? Quaternion.LookRotation(line) : homeTurn;
        Opening = clip.hero == 1 && Style == AttackStyle.Melee;
        PickVoices();
        actor.Combo = this;
        enabled = true;
        SavePose();
        SetRange(true);
        if (clip.hero == 1)
        {
            adventurer = motion.StartAdventurer(gear,facing);
            if (!Opening) adventurer.Follow();
        }
        if (actor.Spellblade) actor.Spellblade.StartStep(root,home,facing);
        if (actor.Lucia) actor.Lucia.BeginAim(root,Point,facing,Style);
        BeginBeat();
    }

    internal float Timing(float release, float hit, float after)
    {
        float from = index == 0 ? 0 : clip.strikes[index-1].hit+4;
        float lead = index == 0 ? 0 : actor.Berserker ? .05f : Style == AttackStyle.Melee ? .145f : .11f;
        if (SinceHit >= -.0001f)
            return Mathf.Lerp(hit,.988f,Mathf.InverseLerp(clip.hold,after,SinceHit));
        if (SinceRelease >= -.0001f)
            return Mathf.Lerp(release,hit,Mathf.InverseLerp(Beat.release,Beat.hit,clock));
        return Mathf.Lerp(lead,release,Mathf.InverseLerp(from,Beat.release,clock));
    }

    void BeginBeat()
    {
        if (actor.Spellblade) actor.Spellblade.Target = Point;
        if (actor.Assassin) actor.Assassin.BeginCombo(this);
        if (actor.Lucia) actor.Lucia.BeginCombo(this);
    }

    void Continue()
    {
        if (Opening)
        {
            landing = root.position;
            landing.y = home.y;
            SavePose();
            adventurer.Follow();
            Opening = false;
            blendStart = clock;
        }
        int previous = index;
        index++;
        if (index == clip.strikes.Length)
        {
            index -= clip.cycle;
            clock -= clip.strikes[previous].hit-clip.strikes[index-1].hit;
        }
        start = clock;
        ending = 0;
        motion.ArmStrike(aim(),contact);
        SetRange(false);
        BeginBeat();
        input.Prepare();
    }

    void LateUpdate()
    {
        if (!motion || !actor || !rig || !root || !body || !actor.isActiveAndEnabled ||
            !rig.isActiveAndEnabled || actor.VisualAnimator != rig || motion.CancelCombo)
        {
            if (motion) motion.EndCombo();
            else End();
            return;
        }
        try { Advance(); }
        catch
        {
            motion.EndCombo();
            throw;
        }
    }

    void Advance()
    {
        float dt = Time.frameCount == firstFrame ? 0 : Time.deltaTime;
        float rate = actor.TravelRate;
        float speed = BattlePace.Before(rate, -SinceRelease / 60f, dt);
        if (SinceHit >= 0) speed = BattlePace.After(rate, SinceHit/60f);
        else if (index > 0) speed = Mathf.Min(speed,BattlePace.After(rate,(clock-clip.strikes[index-1].hit)/60f));
        clock += dt*60f*speed;

        // 첫 타와 대검 투사체는 실제 접촉을 기다린다. 후속 동작은 그 순간부터 센다.
        if (Opening)
        {
            GuardArm();
            if (!motion.ComboHit)
            {
                if (clock > Beat.hit+120) motion.EndCombo();
                return;
            }
            if (!finished) clock = Beat.hit;
        }
        if (motion.ComboHit) finished = true;
        if (!leaving && finished && SinceHit+.0001f >= Beat.join)
        {
            if (target && target.gameObject.activeInHierarchy && input.Consume())
            {
                Continue();
                finished = false;
            }
            else leaving = true;
        }
        if (!Opening)
        {
            Sample();
            if (actor.Assassin) actor.Assassin.PoseCombo(this);
            if (actor.Berserker && Style == AttackStyle.Melee && index%3 == 0 &&
                !motion.ComboHit && SinceHit >= -.0001f) actor.Berserker.Effects.Shock(true);
            if (actor.Spellblade) actor.Spellblade.PoseCombo(this);
            motion.StrikeFrame(SinceRelease >= -.0001f, SinceHit >= -.0001f);
            if (SinceHit > 0 && !motion.ComboHit) clock = Beat.hit;
        }
        if (leaving && clip.hero == 1 && Style == AttackStyle.Melee && SinceHit >= InputFrame-5)
            root.position = Vector3.Lerp(root.position, home, Ease(InputFrame-5, InputFrame, SinceHit));
        if (leaving && SinceHit+.0001f >= Beat.recovery) motion.EndCombo();
    }

    internal void End()
    {
        enabled = false;
        if (actor)
        {
            actor.Combo = null;
            if (actor.Spellblade)
            {
                actor.Spellblade.EndStep();
                actor.Spellblade.RestoreSword();
            }
            if (actor.Assassin) actor.Assassin.EndCombo();
            if (actor.Lucia) actor.Lucia.EndCombo();
        }
        if (adventurer) adventurer.End();
        RestoreGear();
        if (body && body != root) body.SetLocalPositionAndRotation(basePosition,baseTurn);
        if (root) root.SetPositionAndRotation(home,homeTurn);
        adventurer = null;
        target = null;
        input = null;
        contact = null;
        aim = null;
    }
}
