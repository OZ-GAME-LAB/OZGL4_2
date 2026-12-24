using UnityEngine;
using UnityEngine.InputSystem;
using Cysharp.Threading.Tasks;

// 전투 무대와 전투용 프리팹만 사용한다. 진행도와 세이브에는 접근하지 않는다.
[DefaultExecutionOrder(180)]
public sealed class LuciaMotionTest : MonoBehaviour
{
    public LuciaMagic lucia;
    public Animator opponent;
    public AnimatorOverrideController second;
    public Camera view;
    public Terrain floor;
    public Transform mark;
    RuntimeAnimatorController first;
    PlayerAnimation player;
    PlayerAttackMotion motion;
    PlayerStatus status;
    Animator actor;
    LuciaMovement movement;
    Vector3 position, home, focus, focusVelocity;
    float closeMix,sideMix,closeSpeed,sideSpeed;
    Quaternion rotation;
    float fov, next;
    bool close, side, auto = true;
    int cursor;
    int pressed=-1;
    float validUntil;
    float busyUntil;
    const int Buff = 10;
    bool Ready => !motion.IsAttacking && Time.time>=busyUntil;
    static readonly int[] Reel = { 1,2,3,Buff,4,5,6,7,8,9,0 };

    void Start()
    {
        actor=lucia.GetComponent<Animator>();
        movement=lucia.GetComponent<LuciaMovement>();
        first=actor.runtimeAnimatorController;
        player=lucia.GetComponent<PlayerAnimation>();
        motion=lucia.GetComponent<PlayerAttackMotion>();
        status=lucia.GetComponent<PlayerStatus>();
        home=focus=lucia.transform.position;
        position=view.transform.position;
        rotation=view.transform.rotation;
        fov=view.fieldOfView;
        lucia.target=mark;
        motion.AttackImpacted+=OnHit;
        next=Time.time+1.8f;
    }

    void OnDestroy()
    {
        if(motion)motion.AttackImpacted-=OnHit;
    }

    void OnHit(Vector3 point)
    {
        if(opponent && opponent.HasState(0,Animator.StringToHash("GotHit")))opponent.CrossFadeInFixedTime("GotHit",.055f,0,0);
        enemyReset=Time.time+.42f;
    }
    float enemyReset;

    void Update()
    {
        if(enemyReset>0 && Time.time>=enemyReset)
        {
            if(opponent)opponent.CrossFadeInFixedTime("Idle",.12f,0);
            enemyReset=0;
        }
        var keys=Keyboard.current;
        if(keys!=null)
        {
            if(keys.cKey.wasPressedThisFrame || keys.vKey.wasPressedThisFrame)
            {
                if(keys.cKey.wasPressedThisFrame){close=!close;side=false;}
                else{side=!side;close=false;}
            }
            if(keys.spaceKey.wasPressedThisFrame){auto=!auto;next=Time.time+.2f;}
            int chosen=keys.bKey.wasPressedThisFrame ? Buff : -1;
            for(int i=0;i<10;i++)
            {
                var key=i==0 ? Key.Digit0 : (Key)((int)Key.Digit1+i-1);
                if(keys[key].wasPressedThisFrame){chosen=i;break;}
            }
            if(chosen>=0)
            {
                auto=false;
                pressed=chosen;
                validUntil=Time.time+.14f;
            }
        }
        // 미리 누른 키 하나만 짧게 기억한다. 같은 전투 판정을 중복 실행하지 않는다.
        if(pressed>=0)
        {
            if(Time.time>validUntil)pressed=-1;
            else if(Ready)
            {
                int command=pressed;
                pressed=-1;
                Play(command);
                return;
            }
        }
        if(auto && Ready && Time.time>=next)
        {
            int i=Reel[cursor];
            cursor=(cursor+1)%Reel.Length;
            Play(i);
            next=Time.time+(i==Buff ? lucia.buffSeconds+.34f : i==9 ? 2.2f : i>=7 ? 1.35f : i==0 ? 1.8f : lucia.quickTiming ? 1.54f : 2.9f);
        }
    }

    void Play(int number)
    {
        bool recovering=status.IsDead;
        // 상태 초기화가 Animator를 Rebind하므로 쓰러졌던 시점부터 다시 이어 준다.
        if(recovering)
        {
            float held=actor.GetCurrentAnimatorStateInfo(0).normalizedTime;
            status.ResetStatus();
            actor.Play("Base Layer.Die",0,Mathf.Clamp(held,.96f,.9999f));
            actor.Update(0);
        }
        if(number==0 || recovering)
        {
            bool rise=recovering && actor.HasState(0,Animator.StringToHash("Base Layer.Rise"));
            if(rise)busyUntil=Time.time+1.24f;
            actor.CrossFadeInFixedTime(rise?"Base Layer.Rise":"Base Layer.Idle",rise?.132f:.17f,0,0);
            return;
        }
        if(number==Buff)
        {
            if(!actor.HasState(0,Animator.StringToHash("Base Layer.Buff")))return;
            actor.CrossFadeInFixedTime("Base Layer.Buff",.078f,0,0);
            busyUntil=Time.time+lucia.buffSeconds+.016f;
            return;
        }
        if(number==7){player.SetWeaponStyle(AttackStyle.Melee);player.PlayHit(1,0);return;}
        if(number==8){player.PlayHit(0,1);return;}
        if(number==9){busyUntil=Time.time+1.45f;status.TakeDamage(status.CurrentHp);return;}
        actor.runtimeAnimatorController=number>3 ? second : first;
        var style=((number-1)%3) switch { 1=>AttackStyle.Ranged, 2=>AttackStyle.Magic, _=>AttackStyle.Melee };
        player.SetWeaponStyle(style);
        motion.PlayAttackAsync(mark.position,destroyCancellationToken,null,style).Forget();
    }

    void LateUpdate()
    {
        var t=lucia.transform;
        if(floor && (!movement || !movement.enabled || !movement.ground))
        {
            var pos=t.position;
            pos.y=floor.SampleHeight(pos)+floor.transform.position.y+.02f;
            t.position=pos;
        }
        float dt=Mathf.Min(.05f,Time.deltaTime);
        closeMix=Mathf.SmoothDamp(closeMix,close?1:0,ref closeSpeed,.19f,10,dt);
        sideMix=Mathf.SmoothDamp(sideMix,side?1:0,ref sideSpeed,.19f,10,dt);
        var lead=t.position;
        // 연기 속 위치 전환 때는 시야를 살짝 넓히고, 멈출 때는 천천히 따라잡는다.
        float distance=Vector3.Distance(focus,lead);
        float response=distance>.65f?.135f:.205f;
        focus=Vector3.SmoothDamp(focus,lead,ref focusVelocity,response,60,dt);
        var mid=(home+opponent.transform.position)*.5f+Vector3.up*.95f;
        var wide=mid+t.right*10.4f+Vector3.up*3.05f-t.forward*.53f;
        var pivot=focus+Vector3.up*1.01f+t.forward*.45f;
        var near=pivot+(t.right*.93f+t.forward*.35f+Vector3.up*.18f)*(4.45f+Mathf.Min(2.6f,distance*.39f));
        float wideWeight=Mathf.Clamp01(sideMix);
        float nearWeight=Mathf.Min(closeMix,1-wideWeight);
        var eye=position*(1-nearWeight-wideWeight)+near*nearWeight+wide*wideWeight;
        var aim=(position+rotation*Vector3.forward*10f)*(1-nearWeight-wideWeight)+pivot*nearWeight+mid*wideWeight;
        if(nearWeight+wideWeight<.0001f){eye=position;aim=eye+rotation*Vector3.forward;}
        view.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye));
        view.fieldOfView=Mathf.Lerp(fov,37,wideWeight+nearWeight)-nearWeight*3;
    }
}
