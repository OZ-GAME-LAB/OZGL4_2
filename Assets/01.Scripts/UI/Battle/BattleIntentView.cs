using OZGL4.BattleCore;
using OZGL4.Monsters;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace GameLab.UI
{
    [DisallowMultipleComponent, DefaultExecutionOrder(170)]
    public sealed class BattleIntentView : MonoBehaviour
    {
        [SerializeField] TMP_Text[] marks;
        [SerializeField] RectTransform tip;
        [SerializeField] TMP_Text heading, body;
        [SerializeField] Image icon;
        [SerializeField] RectTransform rule;

        internal static readonly Color32 Positive = new(139,228,214,255);
        readonly Color32 guard = new(162,215,244,255), taunt = new(255,209,136,255), reflect = new(255,146,120,255);
        (Sprite symbol, string title, string message)[] states, actions, gauges;
        (Sprite symbol, string title, string message) hovered;
        BattleHud hud;
        UiRoot root;
        BattleController battle;
        EncounterEnemySide source;
        int shown = -1;
        internal bool Inspecting(int index) => shown == index;

#if UNITY_EDITOR
        internal void ResizeMarks(int count) => System.Array.Resize(ref marks,count);
        internal void SetPracticeMark(int index,TMP_Text mark) => marks[index] = mark;
#endif

        internal void Bind(BattleHud owner, BattleController fight, EncounterEnemySide enemies)
        {
            hud = owner;
            root = owner.GetComponentInParent<UiRoot>();
            battle = fight;
            source = enemies;
            states = new (Sprite, string, string)[marks.Length];
            actions = new (Sprite, string, string)[marks.Length];
            gauges = new (Sprite, string, string)[marks.Length];
            Debug.Assert(hud.plates.Length == marks.Length && marks.Length >= battle.Enemies.Count);
        }

        internal void Unbind()
        {
            for (int i=0; i<marks.Length; i++) Clear(i);
            battle = null;
            source = null;
        }

        internal EnemyState Recipient(int slot) => battle.GetEnemy(slot);

        internal void Clear(int index)
        {
            marks[index].transform.parent.gameObject.SetActive(false);
            states[index] = actions[index] = gauges[index] = default;
            if (shown == index) HideTip();
        }

        internal RectTransform MarkFrame(int index) => (RectTransform)marks[index].transform.parent;
        internal static readonly Color32 Stunned = new(255,221,122,255);

        void Mark(int index, string label, Color tint)
        {
            var text = marks[index];
            var frame = MarkFrame(index);
            frame.gameObject.SetActive(true);
            text.text = label;
            text.color = tint;
            frame.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Ceil(text.GetPreferredValues(label).x)+26);
        }

        internal void Show(int i, int slot, MonsterActionResolver.Step step,
            (bool interrupted, int guard, int reflect, int turns) state)
        {
            var art = hud.symbols;
            var condition=battle.Pack?.Condition(slot) ?? source.ItemTarget?.Condition(slot);
            if (condition!=null)
                gauges[i]=(art.inspect,$"그로기  {condition.Stagger} / {MonsterCondition.Threshold}",
                    "가득 차면 적이 한 번 쉬고 받는 피해가 1.5배가 됩니다.");

            string title=null, message=null;
            Sprite symbol=art.inspect;
            Color tone=Positive;
            void Status(string name, string description, Sprite sprite, Color color)
            {
                if(title==null){
                    title=name;
                    message=description;
                    symbol=sprite;
                    tone=color;
                }
                else message+=$"\n{name}  ·  {description}";
            }
            if(condition?.Exposed==true)
                Status("그로기",condition.SkipAction
                    ? "적이 행동을 한 번 쉽니다.\n다음 플레이어 턴까지 받는 피해가 1.5배가 됩니다."
                    : "이번 턴까지 받는 피해가 1.5배입니다.\n턴이 끝나면 일어나서 다시 행동합니다.",art.inspect,Stunned);
            if (source.ItemTarget.Fish?.Thorns(slot) is int thorns && thorns > 0)
                Status("가시 도발",$"첫 직격에 가시 피해 {thorns}을 돌려줍니다.",art.shield,taunt);
            else if(source.IsTaunting(slot))
                Status("도발","도발 중인 적 중 하나를 공격할 수 있어요.",art.shield,taunt);
            if(state.reflect>0)
                Status("반사",$"처치하지 못하면 준 피해의 {state.reflect}%를 돌려받습니다. ({state.turns}턴)",art.shield,reflect);
            if(state.guard>0)
                Status("방어",$"관통 공격을 제외한 피해를 {state.guard}% 덜 받습니다.",art.shield,guard);
            if(condition?.Burn>0)
                Status("화상",$"매 턴 피해를 {condition.Burn} 받습니다.{Duration(condition.BurnsLeft)}",art.staff,reflect);
            if(condition?.Weakness>0)
                Status("약화",$"공격 피해가 {condition.Weakness} 감소합니다.{Duration(condition.WeakTurns)}",art.sword,Positive);
            if(condition?.SealBuff==true)
                Status("강화 차단","아군의 공격력 강화 효과를 받지 못합니다.",art.shield,Positive);
            if(title!=null){
                Mark(i,title,tone);
                states[i]=(symbol,title,message);
            }
            if(condition?.Exposed==true)gauges[i]=states[i];
            if(condition?.SkipAction==true)actions[i]=states[i];
            else if(state.interrupted)actions[i]=(art.inspect,"시전 차단","시전 중이던 행동이 취소됐습니다.");
            else if (source.ItemTarget.Fish is { } fish && fish.Detail(slot) is string detail)
                actions[i]=(art.inspect,fish.Hint(slot) ?? step?.Action.displayName ?? "대기",detail);
            else if(step==null)actions[i]=(art.inspect,"행동 미공개","이 적의 다음 행동은 알 수 없습니다.");
            else if(step.Strike){
                int damage=source.ItemTarget.PreviewDamage(slot);
                actions[i]=(art.sword,step.Actor.Released || step.Action.key==MonsterActionKey.HeavyAttack?"강공격":"공격",
                    source.IntentHidden?"공격 피해를 확인할 수 없습니다.":$"방어도를 적용하기 전 피해는 {damage}입니다.");
            }
            else{
                var a=step.Action;
                actions[i]=a.key switch{
                    MonsterActionKey.Defend => (art.shield,"방어",$"{a.turns}턴 동안 관통 외 피해를 {a.value}% 덜 받습니다."),
                    MonsterActionKey.ManaBurn => (art.staff,"마나 감소",$"다음 턴에 마나가 {a.value} 줄어듭니다."),
                    MonsterActionKey.Heal when step.Target>=0 => (art.heal,$"{step.Target+1}번 회복",$"체력을 최대 {a.value} 회복합니다. 대상은 바뀔 수 있습니다."),
                    MonsterActionKey.StealGold => (art.coin,"골드 탈취",$"최대 {a.value} G를 잃습니다. 이번 턴에 방어하면 막을 수 있습니다."),
                    MonsterActionKey.Taunt => (art.shield,"도발",$"다음 {a.turns}턴 동안 도발 중인 적만 공격할 수 있어요."),
                    MonsterActionKey.ChargeHeavyAttack => (art.sword,"강공격 준비",$"{a.turns}턴 후 강공격을 합니다."),
                    MonsterActionKey.DamageTakenUp => (art.staff,"취약",$"모험가가 받는 피해가 {a.value}% 증가합니다."),
                    MonsterActionKey.AllyDamageUp => (art.staff,"아군 강화",$"동료 몬스터의 공격력이 {a.value}% 증가합니다."),
                    MonsterActionKey.SelfBuff => (art.sword,"공격 강화",$"{a.turns}턴 동안 자신의 공격력이 {a.value}% 증가합니다."),
                    MonsterActionKey.ReflectBuff => (art.shield,"반사",$"{a.turns}턴 동안 받은 피해의 {a.value}%를 되돌립니다."),
                    _ => default
                };
            }
        }

        internal void Knight(int i,string label, OZGL4.Monsters.Knights.KnightSlot slot)
        {
            var description = slot.Form == OZGL4.Monsters.Knights.Form.Soul
                ? "다음 두 플레이어 턴에 직접 타격하면 소멸합니다. 방치하면 최대 체력의 1/3로 부활합니다."
                : slot.Cancel.Length > 0 ? "이번 행동이 취소되었습니다." : slot.Intent switch {
                    OZGL4.Monsters.Knights.Move.Cover => "지정된 동료가 받을 첫 직격을 대신 받습니다.",
                    OZGL4.Monsters.Knights.Move.Order => "동료가 한 번 더 공격합니다. 동료의 차례는 유지됩니다.",
                    OZGL4.Monsters.Knights.Move.Double => "두 번 연속 공격합니다. 각 타격에 방어와 반격을 적용합니다.",
                    OZGL4.Monsters.Knights.Move.Drain => "직접 피해를 주면 마나 흡수를 막습니다.",
                    OZGL4.Monsters.Knights.Move.Steal => "방어하면 막습니다. 훔친 골드는 처치하면 돌려받습니다.",
                    OZGL4.Monsters.Knights.Move.Raise => "다음 차례에 강공격을 합니다. 그로기에 걸리면 준비가 풀립니다.",
                    _ => label
                };
            actions[i]=(hud.symbols.inspect,label,description);
        }

        static string Duration(int turns) => turns==int.MaxValue?"":$" ({turns}턴 남음)";

        void OnDisable() => HideTip();

        void HideTip()
        {
            shown = -1;
            if (tip && tip.gameObject.activeSelf) tip.gameObject.SetActive(false);
        }

        int Pointed()
        {
            if (!hud.ItemTips || battle.Phase != BattlePhase.PlayerTurn || (hud.turnBanner && hud.turnBanner.ShowingEnemy) ||
                root.CapturesGameInput || Mouse.current == null ||
                !EventSystem.current || EventSystem.current.currentInputModule is not InputSystemUIInputModule input) return -1;
            var ray=input.GetLastRaycastResult(Mouse.current.deviceId);
            var hit=ray.gameObject;
            if(!hit)return -1;
            for(int i=0;i<hud.VisibleCount;i++){
                var plate=hud.plates[i];
                if(!plate.gameObject.activeInHierarchy || !hit.transform.IsChildOf(plate))continue;
                if(hit.transform.IsChildOf(MarkFrame(i)))hovered=states[i];
                else{
                    if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(plate,ray.screenPosition,
                        ray.module.eventCamera,out var local))return -1;
                    hovered=local.y<plate.rect.yMin+10 && gauges[i].title!=null ? gauges[i] :
                        local.y<0 && states[i].title!=null ? states[i] : actions[i];
                }
                return hovered.title!=null?i:-1;
            }
            return -1;
        }

        void LateUpdate()
        {
            if (battle == null) return;
            int i = Pointed();
            if (i < 0) { if (shown >= 0) HideTip(); return; }
            if (shown!=i || heading.text!=hovered.title || body.text!=hovered.message)
            {
                shown=i;
                var hint=hovered;
                tip.gameObject.SetActive(true);
                icon.sprite = hint.symbol;
                heading.text = hint.title;
                body.text = hint.message;
                float line = Mathf.Max(heading.GetPreferredValues(hint.title).x+55,body.GetPreferredValues(hint.message).x+35);
                float width = Mathf.Clamp(Mathf.Ceil(line),235,440);
                tip.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,width);
                float height=Mathf.Ceil(body.GetPreferredValues(hint.message,width-30,Mathf.Infinity).y);
                float extra=Mathf.Max(0,height-22);
                tip.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,68+extra);
                body.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,23.2f+extra);
                var up=extra*.5f;
                heading.rectTransform.anchoredPosition=new Vector2(14,14+up);
                icon.rectTransform.anchoredPosition=new Vector2(22,14+up);
                rule.anchoredPosition=new Vector2(0,.5f+up);
                tip.SetAsLastSibling();
            }
            PlaceTip(i);
        }

        void PlaceTip(int index)
        {
            var area=((RectTransform)transform).rect;
            var center=hud.HintCenter(index,tip.rect.size);
            tip.localPosition=new Vector3(center.x+area.xMin,center.y+area.yMax,0);
        }
    }
}
