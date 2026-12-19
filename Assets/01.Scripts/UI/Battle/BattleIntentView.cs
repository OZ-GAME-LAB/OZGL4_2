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

        internal static readonly Color32 Positive = new(139,228,214,255);
        readonly Color32 guard = new(162,215,244,255), taunt = new(255,209,136,255), reflect = new(255,146,120,255);
        (Sprite symbol, string title, string message)[] hints;
        BattleHud hud;
        UiRoot root;
        BattleController battle;
        EncounterEnemySide source;
        int shown = -1;

        internal void Bind(BattleHud owner, BattleController fight, EncounterEnemySide enemies)
        {
            hud = owner;
            root = owner.GetComponentInParent<UiRoot>();
            battle = fight;
            source = enemies;
            hints = new (Sprite, string, string)[marks.Length];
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
            hints[index] = default;
            if (shown == index) HideTip();
        }

        void Mark(int index, string label, Color tint)
        {
            var text = marks[index];
            var frame = (RectTransform)text.transform.parent;
            frame.gameObject.SetActive(true);
            text.text = label;
            text.color = tint;
            frame.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Ceil(text.GetPreferredValues(label).x)+26);
        }

        internal void Show(int i, int slot, MonsterActionResolver.Step step,
            (bool interrupted, int guard, int reflect, int turns) state)
        {
            var art = hud.symbols;
            var condition=battle.Pack?.Condition(slot);
            if (condition?.Exposed==true)
            {
                Mark(i,"그로기  ×1.5",Positive);
                hints[i]=(art.inspect,"그로기",condition.SkipAction?"다음 행동을 건너뛰고 피해를 1.5배 받습니다.":"이번 턴까지 피해를 1.5배 받습니다.");
                return;
            }
            if (source.ForcedTarget == slot)
            {
                Mark(i,"도발 중",taunt);
                hints[i] = (art.shield,"도발 중",$"이번 턴에는 {i+1}번만 공격할 수 있습니다.");
            }
            else if (state.reflect > 0)
            {
                Mark(i,$"반사 {state.reflect}%  ·  {state.turns}턴",reflect);
                hints[i] = (art.shield,"반사 중",$"처치하지 못하면 준 피해의 {state.reflect}%를 돌려받습니다.");
            }
            else if (state.guard > 0)
            {
                Mark(i,$"방어 중  {state.guard}%",guard);
                hints[i] = (art.shield,"방어 중",$"이번 턴에 받는 피해가 {state.guard}% 줄어듭니다.");
            }
            else if(condition!=null && (condition.Burn>0 || condition.Weakness>0 || condition.Stagger>0 || condition.SealBuff))
            {
                string caption=condition.Stagger>0?$"그로기 {condition.Stagger}/{MonsterCondition.Threshold}":"";
                if(condition.Burn>0)caption=$"화상 {condition.Burn} × {condition.BurnsLeft}";
                else if(condition.Weakness>0)caption=$"공격 −{condition.Weakness}  ·  {condition.WeakTurns}턴";
                else if(condition.SealBuff)caption="강화 차단";
                Mark(i,caption,condition.Burn>0?reflect:Positive);
                hints[i]=(art.inspect,"적 상태",condition.Stagger>0?$"그로기 {condition.Stagger}/{MonsterCondition.Threshold}  ·  가득 차면 다음 행동을 건너뜁니다.":caption);
            }
            if (state.interrupted || step == null || step.Strike || hints[i].title != null) return;
            var action = step.Action;
            switch (action.key)
            {
                case MonsterActionKey.ManaBurn:
                    hints[i] = (art.staff,"마나 감소",$"다음 턴에 마나가 {action.value} 줄어듭니다.");
                    break;
                case MonsterActionKey.Heal when step.Target >= 0:
                    hints[i] = (art.heal,$"회복 대상  ·  {step.Target+1}번","더 많이 다친 적이 생기면 대상이 바뀝니다.");
                    break;
                case MonsterActionKey.StealGold:
                    hints[i] = (art.coin,$"골드 탈취  ·  최대 {action.value} G","이번 턴에 방어하면 골드를 지킬 수 있습니다.");
                    break;
                case MonsterActionKey.Taunt:
                    hints[i] = (art.shield,"도발 예고",$"다음 {action.turns}턴 동안 {i+1}번만 공격할 수 있습니다.");
                    break;
            }
        }

        void OnDisable() => HideTip();

        void HideTip()
        {
            shown = -1;
            if (tip && tip.gameObject.activeSelf) tip.gameObject.SetActive(false);
        }

        int Pointed()
        {
            if (battle.Phase != BattlePhase.PlayerTurn || root.CapturesGameInput || Mouse.current == null ||
                !EventSystem.current || EventSystem.current.currentInputModule is not InputSystemUIInputModule input) return -1;
            var hit = input.GetLastRaycastResult(Mouse.current.deviceId).gameObject;
            if (!hit) return -1;
            for (int i=0; i<hud.VisibleCount; i++)
                if (hints[i].title != null && hit.transform.IsChildOf(hud.plates[i])) return i;
            return -1;
        }

        void LateUpdate()
        {
            if (battle == null) return;
            int i = Pointed();
            if (i < 0) { if (shown >= 0) HideTip(); return; }
            if (shown != i)
            {
                shown = i;
                var hint = hints[i];
                tip.gameObject.SetActive(true);
                icon.sprite = hint.symbol;
                heading.text = hint.title;
                body.text = hint.message;
                float line = Mathf.Max(heading.GetPreferredValues(hint.title).x+55,body.GetPreferredValues(hint.message).x+35);
                float width = Mathf.Clamp(Mathf.Ceil(line),235,380);
                tip.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,width);
                tip.SetAsLastSibling();
            }
            PlaceTip(i);
        }

        void PlaceTip(int index)
        {
            var panel = (RectTransform)transform;
            var area = panel.rect;
            var plate = hud.plates[index];
            var p = (Vector2)panel.InverseTransformPoint(plate.position);
            float w = tip.rect.width, h = tip.rect.height;
            float gap = BattleHud.PlateSize(plate).x*.5f+10;
            float above = BattleHud.PlateSize(plate).y*.5f + (marks[index].isActiveAndEnabled ? 37 : 10);
            float left = area.xMin + 12;
            if (hud.panel.bagSlot && hud.panel.bagSlot.gameObject.activeInHierarchy)
                left += hud.panel.bagSlot.anchoredPosition.x + BattleHud.PlateSize(hud.panel.bagSlot).x;
            float top = area.yMax - 144;
            float x = Mathf.Clamp(p.x-w*.5f,left,area.xMax-w-12);
            float y = p.y+above;
            if (hud.VisibleCount == 1 || y+h > top || Overlaps(index,x,y,w,h))
            {
                x = p.x-gap-w;
                if (x < left) x = p.x+gap;
                x = Mathf.Clamp(x,left,area.xMax-w-12);
                y = Mathf.Min(top-h,p.y-h*.5f);
                if (Overlaps(index,x,y,w,h)) y = top-h;
            }
            tip.localPosition = new Vector3(x+w*.5f,y+h*.5f,0);
        }

        bool Overlaps(int skip,float x,float y,float w,float h)
        {
            var r = new Rect(x,y,w,h);
            for (int i=0; i<hud.VisibleCount; i++)
            {
                var other = hud.plates[i];
                if (i==skip || !other.gameObject.activeInHierarchy) continue;
                Vector2 p = transform.InverseTransformPoint(other.position);
                var size = BattleHud.PlateSize(other);
                if (r.Overlaps(new Rect(p-size*.5f, size+Vector2.up*32))) return true;
            }
            return false;
        }
    }
}
