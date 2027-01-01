using K = OZGL4.Monsters.Knights;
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
    public sealed partial class BattleIntentView : MonoBehaviour
    {
        [SerializeField] TMP_Text[] marks;
        [SerializeField] RectTransform tip;
        [SerializeField] TMP_Text heading, body;
        [SerializeField] Image icon;
        [SerializeField] RectTransform rule;

        internal static readonly Color32 Positive = new(139,228,214,255);
        (Sprite symbol, string title, string message)[] actions;
        (Sprite symbol, string title, string message) hovered;
        BattleHud hud;
        UiRoot root;
        BattleController battle;
        EncounterEnemySide source;
        [SerializeField] TMP_Text subject;
        [SerializeField] HudTrim frame;
        string shownName;
        Image leather;
        Graphic[] tipLayers;
        readonly System.Collections.Generic.List<TMP_SubMeshUI> tipLetters = new(3);
        float appearance, resize, oldHeight, exit;
        bool leaving, monsterCard;
        bool bossHints;
        TextWrappingModes originalWrap;
        int shown = -1;
        internal bool Inspecting(int index) => shown == index;

        readonly System.Collections.Generic.Dictionary<BattleMark, Sprite> glyphs = new();

#if UNITY_EDITOR
        internal Transform PracticeMark(int index) => marks[index].transform;
        internal void ResizeMarks(int count) => System.Array.Resize(ref marks,count);
        internal void SetPracticeMark(int index,TMP_Text mark) => marks[index] = mark;
#endif

        internal void Bind(BattleHud owner, BattleController fight, EncounterEnemySide enemies)
        {
            bossHints = fight.Setup.Grade is MonsterGrade.MidBoss or MonsterGrade.FinalBoss ||
                enemies?.ItemTarget.Trees != null;
            leather=tip.GetComponent<Image>();
            tipLayers=tip.GetComponentsInChildren<Graphic>(true);
            originalWrap = body.textWrappingMode;
            body.textWrappingMode = TextWrappingModes.Normal;
            hud = owner;
            root = owner.GetComponentInParent<UiRoot>();
            battle = fight;
            keyboard = root.GetComponent<KeyboardFocus>();
            source = enemies;
            actions = new (Sprite, string, string)[marks.Length];
            notes = new Notes[marks.Length];
            for (int i=0; i<notes.Length; i++)
            {
                notes[i] = new Notes();
                marks[i].transform.parent.gameObject.SetActive(false);
            }
            Debug.Assert(hud.plates.Length == marks.Length && marks.Length >= battle.Enemies.Count);
        }

        internal void Unbind()
        {
            HideTip();
            for (int i=0; i<marks.Length; i++) Clear(i);
            if (body) body.textWrappingMode = originalWrap;
            if (icon) icon.sprite = null;
            foreach (var glyph in glyphs.Values) Destroy(glyph);
            glyphs.Clear();
            if (playerEffect) playerEffect.gameObject.SetActive(false);
            playerEffect=null;
            notes = null;
            battle = null;
            source = null;
        }

        Sprite Glyph(BattleMark mark)
        {
            if (glyphs.TryGetValue(mark,out var sprite)) return sprite;
            foreach (var n in notes)
                if (n.plate?.Rows.Marks.Atlas is Texture2D atlas)
                {
                    var tile = BattleMarkStrip.Tile(mark);
                    var rect = new Rect(Mathf.Round(tile.x * atlas.width), Mathf.Round(tile.y * atlas.height),
                        Mathf.Round(tile.width * atlas.width), Mathf.Round(tile.height * atlas.height));
                    return glyphs[mark] = Sprite.Create(atlas,rect,new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
                }
            return hud.symbols.inspect;
        }

        internal EnemyState Recipient(int slot) => battle.GetEnemy(slot);
        internal static readonly Color32 Stunned = new(255,221,122,255);

        internal void ShowOrb(int index,int slot)
        {
            if (source == null || (uint)index >= actions.Length) return;
            if (BossTell.Read(source.ItemTarget, hud.symbols, slot, out var hint))
                actions[index] = (hint.Icon, hint.Title, hint.Tip);
        }

        // 적의 연출이 끝나기 전에는 다음 행동을 미리 바꾸지 않고 자세 표식만 연다.
        internal void ShowStance(int index, int slot)
        {
            if (notes == null || (uint)index >= notes.Length || source?.ItemTarget is not { } fight) return;
            AddStance(notes[index], fight, slot);
            RefreshMarks();
        }

        static void AddStance(Notes n, MonsterEncounter fight, int slot)
        {
            if (fight.Fish is { } stance && (stance.CanDodge(slot) || stance.CanParry(slot)) &&
                !(fight.UnitAt(slot).TryGetComponent<FishmanMotion>(out var pose) && pose.ConcealStance))
            {
                if (stance.CanParry(slot))
                    n.Add(BattleMark.Shield, "반격 1", "방패 반격 1회",
                        $"첫 근접 공격을 쳐내고 연타를 끊습니다.\n창으로 한 번 찔러 피해를 {stance.CounterPower(slot)} 줍니다.\n원거리와 마법은 막지 못합니다.", 0);
                else
                    n.Add(BattleMark.Wing, "회피 1", "회피 1회",
                        "첫 직격을 피합니다. 근접 연타는 여기서 끊깁니다.\n근접 공격을 피하면 물러나는 모험가에게 돌을 던집니다.\n원거리와 마법은 첫 타만 피합니다.", 0);
            }
        }

        internal void Show(int i, int slot, MonsterActionResolver.Step step,
            (bool interrupted, int guard, int reflect, int turns) state, FishmanTell shoal)
        {
            var n=notes[i];
            var art=hud.symbols;
            var fight=source.ItemTarget;
            var condition=battle.Pack?.Condition(slot) ?? fight.Condition(slot);
            var turn=fight.Boss;
            var tree=TreantTell.Read(fight.Trees,slot);
            var actor=step?.Actor;
            if(fight.Trees!=null)n.bark=fight.Trees.Bark(slot);
            if (fight.Knights is { } knights && !source.IntentHidden)
                KnightMarks(n, knights, slot);
            if(condition?.Exposed==true)
                n.Add(BattleMark.Broken,"취약","취약  ×1.5",condition.SkipAction
                    ? "이번 행동을 쉽니다. 다음 내 턴까지 피해를 1.5배 받습니다."
                    : "이번 턴까지 피해를 1.5배 받습니다. 이번 적 턴에는 행동합니다.",1);
            if (tree.Mark != null && condition?.SkipAction != true)
            {
                var role=fight.Trees.Role(slot);
                if(TreantTurn.Protects(role))
                {
                    if(role==TreantRole.Husk && n.bark==0 && !fight.Trees.Raising(slot) && !fight.Trees.Denied(slot))
                        n.Add(BattleMark.Bark,"파손",tree.Mark,tree.Tip,1);
                }
                else if(TreantTurn.Binds(role)) n.Add(fight.Trees.Waiting(slot) ? BattleMark.Target : BattleMark.Vine,"덩굴",tree.Mark,tree.Tip,0);
                else if(role==TreantRole.Sap) n.Add(BattleMark.Flower,"수액",tree.Mark,tree.Tip,2);
                else n.Add(fight.Trees.Broken(slot) ? BattleMark.Stop : BattleMark.Power,role==TreantRole.Knuckle ? "주먹" : "손날",tree.Mark,tree.Tip,2);
            }
            AddStance(n, fight, slot);
            if (fight.Fish?.Thorns(slot) is int thorns && thorns > 0)
            {
                int left = fight.Fish.Points(slot);
                if (fight.Fish.Elite(slot))
                    n.Add(BattleMark.Thorns,$"가시 {left}회",$"가시 반격 {left}회",
                        $"도발 중이라 이 적만 공격할 수 있습니다.\n직격을 버틸 때마다 가시로 피해 {thorns}을 줍니다.",0);
                else n.Add(BattleMark.Thorns,"가시 "+thorns,"가시 반격",
                    $"도발 중이라 이 적만 공격할 수 있습니다.\n첫 직격을 버티면 한 번만 반격합니다. 가시 피해 {thorns}.",0);
            }
            else if (source.IsTaunting(slot) && fight.Fish?.Puffer(slot) == true)
                n.Add(BattleMark.Taunt,"도발","도발","가시 반격은 끝났습니다.\n도발이 남아 있어 이 적만 공격할 수 있습니다.",0);
            else if(source.IsTaunting(slot))
                n.Add(BattleMark.Taunt,"도발","도발","도발 중인 적만 공격할 수 있습니다." +
                    (actor != null ? Duration(actor.TauntUntil-fight.Round+1) : ""),0);
            if (turn != null && turn.Alive(slot))
            {
                switch (turn.Role(slot))
                {
                    case BossAlly.Thorn when turn.BoundItem is { } captive:
                        n.Add(BattleMark.Vine,"봉인","아이템 봉인",$"묶인 장비  {captive.Record.displayName}\n가시묘목을 처치하면 다시 쓸 수 있습니다.",0);
                        break;
                    case BossAlly.Flower when turn.Bloom:
                        n.Add(BattleMark.Flower,"개화","개화  ·  이번 턴까지","지금 깨면 체력을 12 회복하고 트렌트에게 그로기를 3 쌓습니다.",0);
                        break;
                    case BossAlly.Roth when turn.Intercepts:
                        n.Add(BattleMark.Escort,"호위","베른 호위","베른을 노린 첫 직격을 로트가 대신 맞습니다.",0);
                        break;
                }
            }
            if (slot==0 && turn?.Intercepts==true)
                n.Add(BattleMark.Escort,"호위","호위받는 중","로트가 베른을 노린 첫 직격을 대신 맞습니다.",0);
            if (slot==0 && turn?.ReturnRate(0)>0)
                n.Add(BattleMark.Mirror,"반사",BossMove.Mirror.Name(),"첫 직격 피해의 절반이 돌아옵니다. 두 번째 직격에는 피해가 4 더해집니다.",0);
            else if(state.reflect>0)
                n.Add(BattleMark.Mirror,"반사",$"반사 {state.reflect}%","처치하지 못하면 피해가 돌아옵니다."+Duration(state.turns),1);
            if(turn?.Move==BossMove.Wing && turn.Ward(slot,fight.Condition(0))>0)
                n.Add(BattleMark.Defense,"방어","날개 방어 50%","관통을 제외한 직격 피해를 절반만 받습니다. 흑룡에게 그로기를 3 쌓으면 날개가 접힙니다.",0);
            else if(turn?.Move==BossMove.Bark && turn.Ward(slot,fight.Condition(0))>0)
                n.Add(BattleMark.Defense,"방어","송진 방어 50%",$"관통을 제외한 직격 피해를 절반만 받습니다. {2-turn.Direct}번 더 맞히면 송진이 깨집니다.",0);
            else if (state.guard>0)
                n.Add(BattleMark.Defense,"방어",$"방어 {state.guard}%","관통 공격을 제외한 피해를 줄입니다."+
                    (actor is { Guard: > 0 } ? Duration(actor.GuardUntil-fight.Round+1) : ""),2);
            if (condition?.Burn>0)
                n.Add(BattleMark.Burn,"화상","화상",$"매 턴 피해를 {condition.Burn} 받습니다.{Duration(condition.BurnsLeft)}",3);
            if (condition?.Weakness>0)
                n.Add(BattleMark.Weak,"약화","약화",$"공격 피해가 {condition.Weakness} 감소합니다.{Duration(condition.WeakTurns)}",3);
            if (condition?.SealBuff==true)
                n.Add(BattleMark.Seal,"차단","강화 차단",fight.Trees?.Role(slot) is TreantRole.Ward or TreantRole.Husk
                    ? "뿌리 방벽의 회복을 막습니다. 이미 세운 방벽은 유지됩니다."
                    : fight.Fish is { } group && (group.ShieldBearer(slot) || group.Elite(slot) && group.Stone(slot))
                        ? "다음에 자세를 준비할 때 한 번 막습니다. 이미 준비한 자세는 유지됩니다."
                        : "동료의 공격력 강화 효과를 받지 못합니다.",2);
            if (fight.HasAllyPower(slot))
            {
                var team=fight.PartyAttack;
                n.Add(BattleMark.Allies,"강화",$"동료 강화  +{team.power}%","동료의 도움으로 공격력이 증가합니다."+Duration(team.turns),2);
            }
            if(actor?.SelfPower>0)
                n.Add(BattleMark.Power,"강화",$"공격력 +{actor.SelfPower}%","자신의 공격력이 증가합니다."+Duration(actor.PowerTurns),2);
            if(actor?.Stolen>0)
                n.Add(BattleMark.Coin,"골드",$"빼앗긴 골드  {actor.Stolen} G","이 적을 처치하면 돌려받습니다.",2);

            if(condition?.SkipAction==true)actions[i]=(Glyph(BattleMark.Stun),"기절","이번 행동을 쉽니다.");
            else if(slot>0 && turn?.Bern==true && fight.Condition(0).SkipAction)
                actions[i]=(Glyph(BattleMark.Stop),"행동 불가","베른이 기절해 무기도 이번 행동을 쉽니다.");
            else if (shoal.Caption != null) actions[i]=(Glyph(shoal.Mark),shoal.Title,shoal.Tip);
            else if(state.interrupted)actions[i]=(art.inspect,"시전 차단","시전 중이던 행동이 취소됐습니다.");
            else if (tree.Intent != null)
                actions[i] = (source.ItemTarget.Trees.Raising(slot) ? art.shield : source.ItemTarget.Trees.Healing(slot) ? art.heal : art.sword, tree.Intent, tree.Tip);
            else if (BossTell.Read(source.ItemTarget, art, slot, out var tell))
                actions[i] = (tell.Icon, tell.Title, tell.Tip);
            else if (source.ItemTarget.Fish != null && source.IntentHidden)
                actions[i]=(art.inspect,"행동 미공개","이 적의 다음 행동은 알 수 없습니다.");
            else if (source.ItemTarget.Fish is { } fish && fish.Detail(slot) is string detail)
                actions[i]=(art.inspect,fish.Hint(slot) ?? step?.Action.displayName ?? "대기",detail);
            else if(step==null)actions[i]=(art.inspect,"행동 미공개","이 적의 다음 행동은 알 수 없습니다.");
            else if(step.Strike){
                int damage=fight.PreviewDamage(slot);
                actions[i]=(art.sword,step.Actor.Released || step.Action.key==MonsterActionKey.HeavyAttack?"강공격":"공격",
                    source.IntentHidden?"공격 피해를 확인할 수 없습니다.":$"보호막으로 막기 전 피해는 {damage}입니다.");
            }
            else{
                var a=step.Action;
                actions[i]=a.key switch{
                    MonsterActionKey.Defend => (Glyph(BattleMark.Defense),"방어",$"{a.turns}턴 동안 관통 외 피해를 {a.value}% 덜 받습니다."),
                    MonsterActionKey.ManaBurn => (art.staff,"마나 감소",$"다음 턴에 마나가 {a.value} 줄어듭니다."),
                    MonsterActionKey.Heal when step.Target>=0 => (art.heal,"회복",$"{Recipient(step.Target)?.Name}의 체력을 최대 {a.value} 회복합니다. 대상은 바뀔 수 있습니다."),
                    MonsterActionKey.StealGold => (art.coin,"골드 탈취",$"최대 {a.value} G를 빼앗깁니다. 이번 턴에 방어하면 막을 수 있습니다."),
                    MonsterActionKey.Taunt => (art.shield,"도발",$"다음 {a.turns}턴 동안 도발 중인 적만 공격할 수 있습니다."),
                    MonsterActionKey.ChargeHeavyAttack => (art.sword,"강공격 준비",$"{a.turns}턴 후 강공격을 합니다."),
                    MonsterActionKey.DamageTakenUp => (art.staff,"취약",$"모험가가 받는 피해가 {a.value}% 증가합니다."),
                    MonsterActionKey.AllyDamageUp => (art.staff,"동료 강화",$"다른 적의 공격력이 {a.value}% 증가합니다."),
                    MonsterActionKey.SelfBuff => (art.sword,"공격 강화",$"{a.turns}턴 동안 자신의 공격력이 {a.value}% 증가합니다."),
                    MonsterActionKey.ReflectBuff => (art.shield,"반사",$"{a.turns}턴 동안 받은 피해의 {a.value}%를 되돌립니다."),
                    _ => (art.inspect,"행동 미공개","다음 행동을 확인할 수 없습니다.")
                };
            }
        }

        static void KnightMarks(Notes notes, K.KnightCombat knights, int slot)
        {
            var fight = knights.Fight;
            if (fight.Phase != K.Phase.Player) return;
            var n = fight.State(slot);
            if (n.Form == K.Form.Out) return;
            int guard = fight.Redirect(slot);
            if (guard >= 0 && guard != slot)
            {
                string name = fight.Room.Members[guard].Name;
                notes.Add(BattleMark.Escort, "엄호", "엄호받는 중",
                    $"{name}가 첫 직격을 대신 맞습니다.\n" +
                    (n.Form == K.Form.Soul ? "그 뒤 영혼을 직접 공격하면 사라집니다." :
                        "두 번째 직격부터 이 기사를 맞힐 수 있습니다."), 0);
            }
            if (n.Body && n.Intent == K.Move.Cleave && n.Charged && !n.Stunned && n.Cancel.Length == 0)
            {
                bool drain = n.Id == 52106;
                string first = drain ? "전부 막아도 다음 턴 마나 -1\n" : "";
                if (guard >= 0 && guard != slot)
                    first += "창기사가 첫 직격을 대신 맞습니다.\n";
                notes.Add(BattleMark.Charge, "충전", "강타 준비",
                    first + "직격·추가타로 체력을 깎으면 구슬이 깨집니다.\n" +
                    "화상과 반사 피해로는 깰 수 없습니다.\n" +
                    $"구슬 파괴 후 피해  {knights.CutPower(slot)}" + (drain ? "  ·  마나 감소 없음" : ""), 0);
            }
            for (int j = 0; j < fight.Count; j++)
            {
                var mage = fight.State(j);
                if (!mage.Body || mage.Intent != K.Move.Heal10 || mage.Aim != slot) continue;
                var action = fight.Intent(j);
                if (action == null || action.Cancel.Length != 0 || action.Power <= 0) continue;
                notes.Add(BattleMark.Heal, "회복", $"회복 대상  +{action.Power}",
                    mage.MendingSoul ? "부활 직후 마법기사가 체력을 채웁니다.\n영혼을 없애면 부활과 회복을 모두 막습니다." :
                        "마법기사가 이 기사의 체력을 채웁니다.\n둘 중 하나를 먼저 쓰러뜨리면 회복을 막습니다.", 1);
                break;
            }
        }

        internal static BattleMark KnightMark(K.KnightSlot n)
        {
            if (n.Form==K.Form.Soul) return BattleMark.Orb;
            if (n.Cancel.Length>0 || n.Spent) return BattleMark.Stop;
            return n.Intent switch {
                K.Move.Cover => BattleMark.Escort,
                K.Move.Bash => BattleMark.Shield,
                K.Move.Heal10 => BattleMark.Heal,
                K.Move.Cleave when n.Charged => n.Id==52106 ? BattleMark.Mana : BattleMark.Heavy,
                _ => K.KnightRoster.Find(n.Id).Arm switch {
                    K.Weapon.Staff => BattleMark.Staff, K.Weapon.Spear => BattleMark.Spear, _ => BattleMark.Sword
                }
            };
        }

        internal void Knight(int i,string label,K.KnightBattle fight,int index,BattleMark mark)
        {
            var n=fight.State(index);
            string about;
            if (n.Form==K.Form.Soul)
            {
                int guard=fight.Redirect(index);
                int hp=(n.MaxHp+2)/3;
                string when=n.Remaining==1 ? "이번 적 턴이 끝나면" : "두 턴 뒤";
                string target=!fight.CanTarget(index) ? "다음 턴부터 직격 한 번으로 없앨 수 있습니다." :
                    guard>=0 && guard!=index ? $"{fight.Room.Members[guard].Name}가 첫 직격을 대신 맞습니다.\n한 번 더 직접 치면 영혼이 사라집니다." :
                    "직격 한 번으로 없앨 수 있습니다.";
                int gain=0;
                for (int j=0;j<fight.Count;j++)
                {
                    var mage=fight.State(j);
                    if (mage.Body && mage.MendingSoul && mage.Aim==index &&
                        fight.Intent(j) is { Cancel: "", Power: >0 } heal) gain=heal.Power;
                }
                string life=gain>0 ? $"부활 시 체력 {hp} → 회복 후 {hp+gain}" : $"부활 시 체력 {hp}";
                about=$"{target}\n{when} 부활합니다.\n{life}\n살아 있는 기사를 모두 쓰러뜨려도 이깁니다.";
            }
            else if (n.Stunned) about="그로기 상태라 이번 행동을 쉽니다.";
            else if (n.Spent) about="첫 직격을 대신 맞아 엄호가 끝났습니다." +
                (n.Follow ? "\n다음 턴에는 방패로 밀친 뒤 찌릅니다." : "");
            else if (n.Cancel.Length!=0) about=n.Cancel=="완전 회복" ? "동료의 체력이 가득 차 회복을 건너뜁니다." :
                "대상이 사라져 이번 행동을 건너뜁니다.";
            else if (n.Fresh) about="부활한 뒤 첫 공격은 한 번만 합니다.\n다시 쓰러뜨리면 영혼이 남지 않습니다.";
            else
            {
                string ally=n.Aim<0 ? "" : fight.Room.Members[n.Aim].Name;
                about=n.Intent switch {
                    K.Move.Cover => ally + (fight.State(n.Aim).Form==K.Form.Soul ? " 영혼" : "") +
                        "\n첫 직격을 대신 맞습니다." +
                        (n.Id==52104 ? "\n엄호로 체력을 잃으면 다음 턴에 방패 연격을 씁니다." : ""),
                    K.Move.Bash => "지난 턴에 동료를 지키다 다쳤습니다.\n이번에는 방패로 밀친 뒤 창으로 찌릅니다.",
                    K.Move.Heal10 when n.MendingSoul =>
                        $"{n.Aim+1}번 {ally} 부활 직후\n영혼을 없애면 부활과 회복을 모두 막습니다.",
                    K.Move.Heal10 => $"{ally}\n대상을 먼저 쓰러뜨리면 회복이 취소됩니다.",
                    K.Move.Double when n.Id==52105 =>
                        "두 번째 베기에 체력을 잃으면\n다음 턴에 두 번 벤 뒤 한 번 더 찌릅니다.",
                    K.Move.Double => "첫 타를 막아도 한 번 더 벱니다.",
                    K.Move.Triple => "두 번 벤 뒤 한 번 찌릅니다.\n다음 턴에는 다시 두 번만 벱니다.",
                    K.Move.Raise => "검에 구슬이 생깁니다.\n다음 턴에 구슬을 깨면 강타가 약해집니다.",
                    K.Move.Cleave when !n.Charged => n.Id==52106 ?
                        "구슬이 깨져 강타 대신 가볍게 벱니다.\n마나는 줄지 않습니다." : "구슬이 깨져 강타 대신 가볍게 벱니다.",
                    K.Move.Cleave => (n.Id==52106 ? "전부 막아도 다음 턴 마나 -1\n" : "") +
                        "직격·추가타로 체력을 깎으면 구슬이 깨집니다.\n화상과 반사 피해로는 깰 수 없습니다.",
                    _ when n.Id==52002 || n.Id==52106 => "대검으로 한 번 벱니다.",
                    _ when n.Id==52007 || n.Id==52105 => "검으로 한 번 벱니다.",
                    _ when n.Id==52003 => "지팡이에서 혼불을 쏩니다.",
                    _ => "창으로 한 번 찌릅니다."
                };
            }
            actions[i]=(Glyph(mark),label,about);
        }

        static string Duration(int turns) => turns<=0 || turns==int.MaxValue?"":$" ({turns}턴 남음)";

        const int PlayerHint = 100, TurnHint = 101;
        int pending = -1;
        float revealAt;
        BattleMarkStrip lit;
        KeyboardFocus keyboard;

        void OnDisable() => HideTip();

        void Highlight(BattleMarkStrip bar, int cell = -1)
        {
            if (lit && lit!=bar) lit.Highlight(-1, root && root.reduceMotion);
            lit = bar;
            if (lit) lit.Highlight(cell,root && root.reduceMotion);
        }

        void HideTip()
        {
            leaving=false;
            pending=shown=-1;
            Highlight(null);
            if (tip && tip.gameObject.activeSelf) tip.gameObject.SetActive(false);
        }

        string Health(BattlePlate p) => p.Remaining<p.ShownHp ?
            $"체력  {p.ShownHp} → {p.Remaining} / {p.Maximum}" : $"체력  {p.ShownHp} / {p.Maximum}";

        static string Groggy(BattlePlate p)
        {
            if (p.ShowingGroggy) return p.Symbol==BattleMark.Stun ? "그로기 · 기절" : "그로기 · 피해 증가";
            int left=MonsterCondition.Threshold-p.Stagger;
            if (p.Projection<=p.Stagger) return $"그로기까지  {left}";
            int next=Mathf.Max(0,MonsterCondition.Threshold-p.Projection);
            return $"그로기까지  {left} → {next}";
        }

        static string GroggyInfo(BattlePlate p)
        {
            if (p.ShowingGroggy) return p.Symbol==BattleMark.Stun ?
                "이번 행동을 쉽니다. 다음 내 턴까지 피해를 1.5배 받습니다." :
                "이번 턴까지 피해를 1.5배 받습니다. 이번 적 턴에는 행동합니다.";
            return "게이지가 비면 한 번 쉬고 피해를 1.5배 받습니다.";
        }

        (Sprite symbol,string title,string message) Overview(int i,bool full)
        {
            var n=notes[i];
            var p=n.plate;
            if(p.KnightSoul && actions[i].title!=null)
                return (actions[i].symbol,actions[i].title,actions[i].message);
            string s=p.Locked ? "도발 중인 적을 먼저 공격하세요." : hud.AimingAt(i) ? "선택한 대상" : "선택하면 이 적을 겨눕니다.";
            if(p.Barrier>0)s+=$"\n보호막 {p.Barrier}  ·  체력보다 먼저 피해를 막습니다.";
            bool describe = full && (p.Rows.Showing || p.Rows.Compact) && actions[i].title != null;
            bool charged = describe && source?.ItemTarget.Knights != null && n.Has(BattleMark.Charge);
            if(full)
            {
                s+="\n"+Health(p);
                if(p.Rows.HasGauge)
                    s+="\n"+Groggy(p)+(p.ShowingGroggy ? "\n"+GroggyInfo(p) : "  ·  기절 시 한 번 쉬고 피해 1.5배");
                if(describe)
                {
                    // 충전 설명에 첫 엄호와 강타 약화 조건이 모두 들어 있다. 개별 아이콘은 따로 읽을 수 있다.
                    string detail = charged ? n.active.Find(e => e.mark == BattleMark.Charge).body : actions[i].message;
                    s+="\n"+actions[i].title+"  ·  "+detail;
                }
            }
            foreach(var effect in n.active)
            {
                if(charged && (effect.mark == BattleMark.Charge || effect.mark == BattleMark.Escort)) continue;
                s+="\n"+effect.title+(full ? "  ·  "+effect.body : "");
            }
            return (Glyph(p.Locked ? BattleMark.Lock : BattleMark.Target),p.Name,s);
        }

        int PlateHint(int i, Vector2 point, Camera cam)
        {
            var plate=hud.plates[i];
            var p=notes[i].plate;
            var bar=p.Rows.Marks;
            if (bar.Visible>0 && RectTransformUtility.ScreenPointToLocalPointInRectangle(bar.Frame,point,cam,out var localMark)
                && bar.At(localMark) is int cell && cell>=0)
            {
                Highlight(bar,cell);
                hovered=EffectHint(i,cell);
                return hovered.title!=null ? i : -1;
            }
            Highlight(null);
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(plate,point,cam,out var local))return -1;
            float depth=plate.rect.yMax-local.y;
            if ((p.KnightSoul || p.Rows.Compact) && actions[i].title!=null) hovered=actions[i];
            else if(depth<p.Rows.Header)hovered=Overview(i,false);
            else if(depth<p.Rows.HpTop-1 && p.Rows.Showing)
            {
                hovered=actions[i];
                if(hovered.title!=null)
                {
                    hovered.symbol=Glyph(p.Symbol);
                    string when=p.Timing;
                    if(when.Length>0) hovered.title=when+"  ·  "+hovered.title;
                }
            }
            else if(depth>p.Rows.HpBottom && p.Rows.HasGauge)
                hovered=(Glyph(BattleMark.Dizzy),Groggy(p),GroggyInfo(p));
            else if(p.Remaining==0 && p.ShownHp>0)
                hovered=(Glyph(BattleMark.Kill),"처치 예상",$"체력 {p.ShownHp} → 0");
            else if(p.Barrier>0)
            {
                bool shares=source.ItemTarget.Trees is {} trees && trees.Role(battle.Enemies[i].Slot)==TreantRole.Husk
                    && trees.HasNeighbour(battle.Enemies[i].Slot) && !trees.Resting(battle.Enemies[i].Slot);
                string note=shares ? "양옆 동료의 직격 피해도 이 보호막으로 막습니다." : "체력이 줄기 전에 피해를 먼저 막습니다.";
                hovered=(Glyph(BattleMark.Shield),$"보호막 {p.Barrier}",Health(p)+"\n"+note);
            }
            else hovered=(Glyph(BattleMark.Heart),Health(p),p.Remaining<p.ShownHp ?
                $"빗금은 예상 피해 {p.ShownHp-p.Remaining}입니다." : "한 칸은 최대 체력의 10%입니다.");
            return hovered.title!=null ? i : -1;
        }

        static bool Inside(Component view,Vector2 point,Camera cam,out Vector2 fromTop)
        {
            fromTop=default;
            if(!view || !view.gameObject.activeInHierarchy)return false;
            var tr=(RectTransform)view.transform;
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(tr,point,cam,out var local) ||
                !tr.rect.Contains(local))return false;
            fromTop=new Vector2(local.x-tr.rect.xMin,tr.rect.yMax-local.y);
            return true;
        }

        int Pointed()
        {
            if (!hud.ItemTips || hud.itemTip && hud.itemTip.gameObject.activeInHierarchy || battle.Phase!=BattlePhase.PlayerTurn || hud.Entering ||
                hud.turnBanner && hud.turnBanner.ShowingEnemy || hud.itemCue && hud.itemCue.Presenting ||
                !root || root.CapturesGameInput || root.HasModal || !EventSystem.current) return -1;
            var es=EventSystem.current;
            if (keyboard && keyboard.marker && keyboard.marker.gameObject.activeInHierarchy && es.currentSelectedGameObject)
            {
                Highlight(null);
                for (int i=0;i<hud.VisibleCount;i++)
                    if (notes[i].plate!=null && hud.targets[i].gameObject==es.currentSelectedGameObject)
                    {
                        hovered=Overview(i,true);
                        return i;
                    }
                return -1;
            }
            if(Mouse.current==null || es.currentInputModule is not InputSystemUIInputModule input)return -1;
            var ray=input.GetLastRaycastResult(Mouse.current.deviceId);
            var hit=ray.gameObject;
            var point=Mouse.current.position.ReadValue();
            var cam=ray.module ? ray.module.eventCamera : null;
            if (hit)
            {
                for(int i=0;i<hud.VisibleCount;i++)
                    if(notes[i].plate!=null && hud.plates[i].gameObject.activeInHierarchy &&
                        hit.transform.IsChildOf(hud.plates[i]))return PlateHint(i,point,cam);
            }
            if (playerEffect && playerEffect.Visible>0 && Inside(playerEffect,point,cam,out _))
            {
                Highlight(playerEffect,0);
                var exposure=source.ItemTarget.AdventurerExposure;
                hovered=(Glyph(BattleMark.Broken),$"모험가 취약  +{exposure.amount}%","적의 공격으로 받는 피해가 늘어납니다."+Duration(exposure.turns));
                return PlayerHint;
            }
            Highlight(null);
            if(Inside(hud.Readout,point,cam,out var pos))
            {
                if(pos.x>=365 && pos.x<=510 && pos.y>=18 && pos.y<=84)
                    hovered=(hud.symbols.shield,$"보호막  {hud.DisplayedBlock}","체력보다 먼저 피해를 막습니다.");
                else if(pos.x<=124 && pos.x>=46 && pos.y>=88 && hud.bagStatus.DisplayedFury is int fury)
                    hovered=(Glyph(BattleMark.Power),$"분노  {fury} / 3","광전사의 무기에 쓸 수 있는 분노입니다.");
                else if(pos.x>=143 && pos.x<=502 && pos.y>=42 && pos.y<=109)
                    hovered=(Glyph(BattleMark.Heart),$"체력  {hud.DisplayedHp} / {hud.DisplayedLimit}","체력이 0이 되면 패배합니다.");
                else return -1;
                return PlayerHint;
            }
            if(Inside(hud.Turn,point,cam,out pos) && pos.x>=145 && pos.x<360 && pos.y>=9 && pos.y<=73)
            {
                hovered=(Glyph(BattleMark.Next),hud.Turn.mode.text,battle.Turn==1 ? "이번 전투의 첫 턴입니다." : $"이번 전투의 {battle.Turn}번째 턴입니다.");
                return TurnHint;
            }
            return -1;
        }

        void LateUpdate()
        {
            if (battle == null) return;
            int i=Pointed();
            if (i<0)
            {
                if (shown<0 && pending<0 && !lit) return;
                if (shown<0 || root.reduceMotion || root.HasModal || !hud.ItemTips ||
                    battle.Phase!=BattlePhase.PlayerTurn || hud.Entering || root.CapturesGameInput ||
                    hud.itemTip && hud.itemTip.gameObject.activeInHierarchy || hud.itemCue && hud.itemCue.Presenting)
                {
                    HideTip();
                    return;
                }
                Highlight(null);
                if (!leaving) { exit=0; leaving=true; resize=1; }
                exit=Mathf.Min(1,exit+Time.unscaledDeltaTime/.08f);
                if (exit>=1) HideTip();
                else TintTip(appearance*(1-Mathf.SmoothStep(0,1,exit)),1);
                return;
            }
            if (leaving) { leaving=false; appearance*=1-Mathf.SmoothStep(0,1,exit); }
            if (pending!=i)
            {
                pending=i;
                revealAt=Time.unscaledTime+(shown<0 ? .11f : 0);
            }
            if (Time.unscaledTime<revealAt)return;
            string name=i<PlayerHint ? notes[i].plate.Name : null;
            if (shown!=i || shownName!=name || heading.text!=hovered.title || body.text!=hovered.message || icon.sprite!=hovered.symbol)
            {
                bool previousCard=shown>=0 && monsterCard;
                if (shown<0) appearance=0;
                oldHeight=previousCard ? frame.rectTransform.rect.height : 0;
                shown=i;
                shownName=name;
                var hint=hovered;
                tip.gameObject.SetActive(true);
                icon.sprite = hint.symbol;
                heading.text = hint.title;
                body.text = hint.message;
                bool monster=i<PlayerHint && subject && frame;
                monsterCard=monster;
                if (leather) leather.enabled=!monster;
                if (subject) subject.gameObject.SetActive(monster);
                if (frame) frame.gameObject.SetActive(monster);
                if (monster)
                {
                    subject.text=hint.title==name ? "" : name;
                    heading.fontSize=19;
                    body.fontSize=16;
                    float rows=Mathf.Ceil(body.GetPreferredValues(hint.message,418,Mathf.Infinity).y);
                    float height=Mathf.Max(83,58+rows);
                    tip.sizeDelta=new Vector2(456,height);
                    float up=height*.5f;
                    var title=heading.rectTransform;
                    float tail=string.IsNullOrEmpty(subject.text) ? 18 : Mathf.Min(175,Mathf.Ceil(subject.GetPreferredValues(subject.text).x)+31);
                    title.sizeDelta=new Vector2(-49-tail,27);
                    title.anchoredPosition=new Vector2((49-tail)*.5f,up-23);
                    heading.fontSize=Mathf.Clamp(19*title.rect.width/Mathf.Max(1,heading.GetPreferredValues(hint.title).x),14,19);
                    subject.rectTransform.anchoredPosition=new Vector2(-18,up-24);
                    icon.rectTransform.sizeDelta=new Vector2(28,28);
                    icon.rectTransform.anchoredPosition=new Vector2(28,up-23);
                    rule.sizeDelta=new Vector2(-36,1);
                    rule.anchoredPosition=new Vector2(0,up-42);
                    body.rectTransform.sizeDelta=new Vector2(-36,height-54);
                    body.rectTransform.anchoredPosition=new Vector2(0,-20);
                }
                else
                {
                    heading.fontSize=15.1f;
                    body.fontSize=14.5f;
                    float line = Mathf.Max(heading.GetPreferredValues(hint.title).x+55,body.GetPreferredValues(hint.message).x+35);
                    float width = Mathf.Clamp(Mathf.Ceil(line),235,440);
                    float height=Mathf.Ceil(body.GetPreferredValues(hint.message,width-(bossHints ? 32 : 30),Mathf.Infinity).y);
                    float extra=Mathf.Max(0,height-22);
                    tip.sizeDelta=new Vector2(width,68+extra);
                    body.rectTransform.sizeDelta=new Vector2(-30,23.2f+extra);
                    body.rectTransform.anchoredPosition=new Vector2(0,-13.5f);
                    var up=extra*.5f;
                    heading.rectTransform.sizeDelta=new Vector2(-50,24.16f);
                    heading.rectTransform.anchoredPosition=new Vector2(14,14+up);
                    icon.rectTransform.sizeDelta=new Vector2(19,19);
                    icon.rectTransform.anchoredPosition=new Vector2(22,14+up);
                    rule.sizeDelta=new Vector2(-26,1);
                    rule.anchoredPosition=new Vector2(0,.5f+up);
                }
                resize=monster && previousCard && Mathf.Abs(oldHeight-tip.rect.height)>1 ? 0 : 1;
                tip.SetAsLastSibling();
                if (resize>=1 && appearance>=1) TintTip(1,1);
            }
            PlaceTip(i);
            if (appearance<1 || resize<1)
            {
                float dt=root.reduceMotion ? 1 : Mathf.Min(.05f,Time.unscaledDeltaTime);
                appearance=Mathf.MoveTowards(appearance,1,dt/.125f);
                resize=Mathf.MoveTowards(resize,1,dt/.14f);
                float ease=Mathf.SmoothStep(0,1,appearance);
                TintTip(ease,Mathf.SmoothStep(0,1,resize));
                if (!root.TooltipAtPointer) tip.localPosition+=Vector3.down*(4*(1-ease));
            }
        }

        // 아래 기준선과 글꼴 크기는 고정한다. 위 테두리가 자리를 잡을 때 본문을 선명하게 한다.
        void TintTip(float opacity,float fit)
        {
            if (monsterCard)
            {
                float delta=(oldHeight-tip.rect.height)*(1-fit);
                frame.rectTransform.offsetMax=new Vector2(0,delta);
                float up=(tip.rect.height*.5f)+delta;
                var title=heading.rectTransform;
                title.anchoredPosition=new Vector2(title.anchoredPosition.x,up-23);
                icon.rectTransform.anchoredPosition=new Vector2(28,up-23);
                subject.rectTransform.anchoredPosition=new Vector2(-18,up-24);
                rule.anchoredPosition=new Vector2(0,up-42);
            }
            foreach (var layer in tipLayers)
                if (layer) layer.canvasRenderer.SetAlpha(opacity*(layer==body ? fit : 1));
            // 보조 글꼴은 Bind 이후 문구를 처음 표시할 때 생긴다. 페이드 도중의 알파가 남지 않도록
            // 제목, 이름, 본문의 보조 글자도 각 원문의 투명도를 그대로 따른다.
            if (monsterCard && (source?.ItemTarget.Fish != null || source?.ItemTarget.Knights != null))
            {
                tip.GetComponentsInChildren(true, tipLetters);
                foreach (var letters in tipLetters)
                    if (letters && letters.textComponent)
                        letters.canvasRenderer.SetAlpha(letters.textComponent.canvasRenderer.GetAlpha());
            }
        }

        void PlaceTip(int index)
        {
            var parent=(RectTransform)tip.parent;
            var area=parent.rect;
            float fit=Mathf.Min(1,(area.height-100)/tip.rect.height);
            tip.localScale=new Vector3(fit,fit,1);
            var size=tip.rect.size*fit;
            if(index<PlayerHint)
            {
                if(root.TooltipAtPointer && Mouse.current!=null &&
                    !(keyboard && keyboard.marker && keyboard.marker.gameObject.activeInHierarchy))
                {
                    var canvas=heading.canvas;
                    var cam=canvas && canvas.renderMode!=RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                    if(RectTransformUtility.ScreenPointToLocalPointInRectangle(parent,Mouse.current.position.ReadValue(),cam,out var point))
                    {
                        tip.localPosition=BattleItemTip.CursorPosition(area,point,size*.5f);
                        return;
                    }
                }
                tip.localPosition=new Vector2(area.xMax-104-size.x*.5f,area.yMin+76+size.y*.5f);
                return;
            }
            var center=hud.ReadoutHint(index==TurnHint,size);
            tip.localPosition=new Vector3(center.x+area.xMin,center.y+area.yMax,0);
        }
    }
}
