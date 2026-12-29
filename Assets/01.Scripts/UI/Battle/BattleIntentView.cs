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
        bool bossHints;
        TextWrappingModes originalWrap;
        int shown = -1;
        internal bool Inspecting(int index) => shown == index;

        internal void Bind(BattleHud owner, BattleController fight, EncounterEnemySide enemies)
        {
            bossHints = fight.Setup.Grade is MonsterGrade.MidBoss or MonsterGrade.FinalBoss;
            if (bossHints)
            {
                originalWrap = body.textWrappingMode;
                body.textWrappingMode = TextWrappingModes.Normal;
            }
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
            if (bossHints && body) body.textWrappingMode = originalWrap;
            bossHints = false;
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

        internal void ShowOrb(int index)
        {
            if (source == null || (uint)index >= actions.Length) return;
            if (BossTell.Read(source.ItemTarget, hud.symbols, index, out var hint))
                actions[index] = (hint.Icon, hint.Title, hint.Tip);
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
                Status("기절",condition.SkipAction
                    ? "적이 행동을 한 번 쉽니다.\n다음 플레이어 턴까지 받는 피해가 1.5배가 됩니다."
                    : "이번 턴까지 받는 피해가 1.5배입니다.\n턴이 끝나면 일어나서 다시 행동합니다.",art.inspect,Stunned);
            if(source.IsTaunting(slot))
                Status("도발","도발 중인 적 중 하나를 공격할 수 있어요.",art.shield,taunt);
            var turn = source.ItemTarget.Boss;
            if (turn != null && turn.Alive(slot))
            {
                switch (turn.Role(slot))
                {
                    case BossAlly.Thorn when turn.BoundItem is { } captive:
                        string item = captive.Record.displayName;
                        Status(item.Length <= 9 ? $"{item} 봉인" : "아이템 봉인", $"덩굴에 묶인 아이템은 {item}입니다.\n가시묘목을 처치하면 다시 쓸 수 있습니다.",
                            captive.Data.Icon ? captive.Data.Icon : art.inspect, new Color32(204, 242, 134, 255));
                        break;
                    case BossAlly.Flower when turn.Bloom:
                        Status("이번 턴까지", "지금 깨면 체력을 12 회복하고 트렌트에게 그로기를 3 쌓습니다.", art.heal, Positive);
                        break;
                    case BossAlly.Flame:
                        Status("파괴 시 브레스 약화", "화염 제단을 깨면 브레스가 한 번만 적중합니다.", art.staff, taunt);
                        break;
                    case BossAlly.Scale:
                        Status("파괴 시 방어도 +14", "비늘 제단을 깨면 방어도를 14 얻습니다.", art.shield, guard);
                        break;
                }
            }
            if (slot == 0 && turn is { Shield: > 0 })
                Status($"보호막 {turn.Shield}", $"이번 턴에 받는 피해를 {turn.Shield} 더 막습니다.", art.shield, guard);
            if (slot == 0 && turn?.ReturnRate(0) > 0)
                Status(BossMove.Mirror.Name(), "첫 직격 피해의 절반이 돌아옵니다. 두 번째 직격에 피해 4가 더해집니다.", art.shield, reflect);
            else if(state.reflect>0)
                Status(slot == 0 && source.ItemTarget.UnitAt(slot)?.Grade == MonsterGrade.FinalBoss && state.turns > 0 ? $"반사 {state.turns}턴" : "반사",$"처치하지 못하면 준 피해의 {state.reflect}%를 돌려받습니다. ({state.turns}턴)",art.shield,reflect);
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
            else if (BossTell.Read(source.ItemTarget, art, slot, out var tell))
                actions[i] = (tell.Icon, tell.Title, tell.Tip);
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
                float height=Mathf.Ceil(body.GetPreferredValues(hint.message,width-(bossHints ? 32 : 30),Mathf.Infinity).y);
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
            var center=hud.HintCenter(index,tip.rect.size,bossHints);
            tip.localPosition=new Vector3(center.x+area.xMin,center.y+area.yMax,0);
        }
    }
}
