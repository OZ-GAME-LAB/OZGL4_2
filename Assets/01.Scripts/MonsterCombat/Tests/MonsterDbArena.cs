#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using OZGL4.Monsters;
using UnityEditor;
using UnityEngine;
using Key = MonsterActionKey;

namespace OZGL4.MonsterTest
{
    internal interface IMonsterArenaView
    {
        void Bind(MonsterDbArena arena);
        void ResetView();
        void TickView();
        void DrawView(float scale, Rect field);
        IEnumerator Animate(MonsterActionResolver.Step step, Func<int> impact);
    }

    // 두 전용씬이 같은 입력, 적중 및 턴 순서를 사용한다.
    public sealed class MonsterDbArena : MonoBehaviour
    {
        public const string Request = "OZGL4.MonsterTest.DbScene";
        public const string LegacyRequest = "OZGL4.MonsterTest.OriginalVerification";
        public enum Mode { Weighted, Signature, Attack }
        public Mode Pattern { get; private set; }
        public string Provider { get; private set; }
        public MonsterActionResolver Battle { get; private set; }
        public MonsterTestReceiver Hero { get; private set; }
        public bool Busy { get; private set; }
        public MonsterTurnPlanner[] Slots { get; private set; }
        public int Selected => selected;
        public bool Done => Hero == null || Hero.Hp == 0 || Slots.All(s => s.Unit.IsDead);
        readonly Queue<string> history = new();
        IMonsterArenaView presentation;
        BossArena boss;
        int GuardValue => boss ? boss.Block : MonsterTestReceiver.BlockPerUse;
        Camera view;
        float stageSize;
        Font font;
        int selected;
        string error;
        Rect field;
        float scale;
        const float Top = 80, Bottom = 158;

        public static bool TryStart(MonoBehaviour owner, Camera camera, Transform player, MonsterUnit[] units, MonsterGrade grade)
        {
            string path = owner.gameObject.scene.path;
            // 기존 연출 회귀 검증에서만 이전 고정 시나리오를 재생한다.
            if (SessionState.GetString(LegacyRequest, "") == path)
            {
                SessionState.EraseString(LegacyRequest);
                return false;
            }
            bool managed = SessionState.GetString(Request, "") == path;
            if (managed) SessionState.EraseString(Request);
            owner.enabled = false;
            var arena = owner.gameObject.AddComponent<MonsterDbArena>();
            try
            {
                arena.view = camera;
                arena.font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR" }, 18);
                if (!camera || !player) throw new InvalidOperationException("카메라 또는 플레이어 누락");
                arena.Slots = MonsterArenaData.Load(units, grade, managed, out var label);
                arena.Provider = label;
                arena.presentation = (IMonsterArenaView)owner;
                arena.boss = owner as BossArena;
                arena.presentation.Bind(arena);
                foreach (var slot in arena.Slots)
                    if (slot.Unit.TryGetComponent<MonsterAppearance>(out var appearance))
                        appearance.Face(player.position);
                arena.stageSize = camera.orthographicSize;
                arena.Resize();
                arena.Restart();
            }
            catch (Exception ex)
            {
                arena.error = "전투 초기화 중단  " + ex.Message;
                Debug.LogException(ex);
            }
            return true;
        }

        void Resize()
        {
            float width = Mathf.Max(1, Screen.width), height = Mathf.Max(1, Screen.height);
            scale = Mathf.Min(width / 1080f, height / 680f);
            field = new Rect(0, Top, width / scale, height / scale - Top - Bottom);
            view.rect = new Rect(0, Bottom * scale / height, 1, field.height * scale / height);
            view.aspect = field.width / field.height;
            view.orthographicSize = stageSize * Mathf.Max(1f, (16f / 9f) / view.aspect);
        }

        void Update()
        {
            if (error != null) return;
            Resize();
            presentation.TickView();
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (Busy || Done || mouse == null || !mouse.leftButton.wasPressedThisFrame) return;
            var pos = mouse.position.ReadValue();
            if (!view.pixelRect.Contains(pos)) return;
            var ray = view.ScreenPointToRay(pos);
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < Slots.Length; i++)
            {
                var unit = Slots[i].Unit;
                if (unit.IsDead || !unit.GetComponentInChildren<Collider>().Raycast(ray, out var hit, 100f) ||
                    hit.distance >= nearest) continue;
                nearest = hit.distance;
                Select(i);
            }
        }

        public bool Select(int index)
        {
            if (Busy || Done || index < 0 || index >= Slots.Length || Slots[index].Unit.IsDead ||
                (Battle.Taunt >= 0 && Battle.Taunt != index)) return false;
            selected = index;
            return true;
        }

        static Key Signature(MonsterUnit unit) => unit.Type switch
        {
            OZGL4.Monsters.MonsterType.Physical => unit.IsElite ? Key.StealGold : Key.Taunt,
            OZGL4.Monsters.MonsterType.Magic => unit.IsElite ? Key.DamageTakenUp : Key.ManaBurn,
            OZGL4.Monsters.MonsterType.MidBoss => Key.SelfBuff,
            OZGL4.Monsters.MonsterType.FinalBoss => Key.ReflectBuff,
            _ => unit.IsElite ? Key.AllyDamageUp : Key.ChargeHeavyAttack
        };

        public void Switch(Mode mode)
        {
            if (Busy || error != null) return;
            if (mode == Mode.Signature)
            {
                foreach (var slot in Slots)
                {
                    var key = Signature(slot.Unit);
                    if (slot.Source.Has(key)) continue;
                    Record($"{slot.Source.Record.id} 고유 행동 {key} 누락 / 시연 불가");
                    return;
                }
            }
            Pattern = mode;
            Restart();
        }

        public void Restart()
        {
            if (Busy || error != null) return;
            Battle?.Dispose();
            presentation.ResetView();
            Hero = new MonsterTestReceiver();
            foreach (var slot in Slots)
            {
                var source = slot.Source;
                slot.ScriptedIntent = Pattern switch
                {
                    Mode.Weighted => null,
                    Mode.Attack => _ => source.Attack,
                    _ => round => round % 2 == 1 ? source.ByKey(Signature(slot.Unit)) : source.Attack
                };
            }
            Battle = new MonsterActionResolver(Slots, Hero);
            Battle.Log += Record;
            Battle.Restart();
            foreach (var slot in Slots) slot.Unit.ResetAppearance();
            selected = 0;
            history.Clear();
            Refresh();
            Record("카드 또는 몬스터 선택 / 행동마다 마나 1 소모");
        }

        void OnDestroy()
        {
            Battle?.Dispose();
            if (font) Destroy(font);
        }

        void Record(string message)
        {
            if (history.Count >= 4) history.Dequeue();
            history.Enqueue($"R{Battle.Round}   {message}");
        }

        void Refresh()
        {
            foreach (var s in Slots)
                if (s.Unit.IsDead) s.Unit.HideDefeated();
            if (Battle.Taunt >= 0) selected = Battle.Taunt;
            else if (Slots[selected].Unit.IsDead && !Done) selected = Array.FindIndex(Slots, s => !s.Unit.IsDead);
        }

        public void Attack(bool magic)
        {
            if (Busy || Done || !Hero.Spend()) return;
            int hp = Hero.Hp;
            int damage = Battle.Hit(selected, boss ? boss.Attack : MonsterTestReceiver.Attack, magic);
            if (boss) boss.Flash(damage, hp - Hero.Hp);
            Record($"{Slots[selected].Source.Record.displayName} 피격 -{damage}");
            Refresh();
            CountItem();
        }

        void CountItem()
        {
            if (!Done && Battle.ItemUsed())
            {
                Record("아이템 사용 한도 도달 / 턴 종료");
                EndTurn();
            }
        }

        public void Defend()
        {
            if (Busy || Done || Hero.Mana <= 0) return;
            Hero.Guard(GuardValue);
            Record($"방어도 +{GuardValue}");
            CountItem();
        }

        public void EndTurn()
        {
            if (!Busy && !Done) StartCoroutine(Sequence());
        }

        int Impact(MonsterActionResolver.Step step)
        {
            var ally = step.Action.key == Key.Heal ? Slots[step.Target].Unit : null;
            int hp = Hero.Hp, gold = Hero.Gold, before = ally ? ally.CurrentHp : 0;
            if (!Battle.Impact(step)) return 0;
            if (step.Strike) return hp - Hero.Hp;
            if (ally) return ally.CurrentHp - before;
            return step.Action.key == Key.StealGold ? gold - Hero.Gold : step.Action.value;
        }

        IEnumerator Sequence()
        {
            Busy = true;
            try
            {
                while (Hero.Hp > 0 && Battle.Next() is { } step)
                {
                    yield return presentation.Animate(step, () => Impact(step));
                    if (!Battle.Finished(Array.IndexOf(Slots, step.Actor)))
                        throw new InvalidOperationException("연출 종료 후 미처리 행동");
                }
                if (Hero.Hp > 0)
                {
                    Hero.Refill();
                    Battle.CompleteRound();
                    Refresh();
                }
            }
            finally { Busy = false; }
        }

        string Intent(int i)
        {
            var s = Slots[i];
            if (s.Unit.IsDead) return "전투 불능";
            if (s.HideIn == 0) return "?  행동 예고 숨김";
            var step = Battle.Preview(i);
            if (step == null) return "시전 차단";
            if (Battle.Finished(i)) return "행동 완료";
            var a = step.Action;
            if (step.Strike) return (s.Released || a.key == Key.HeavyAttack ? "강공격" : s.Intent.key == Key.Heal ? "회복 대상 없음 → 공격" : "공격")
                + $" {Battle.AttackPreview(i)}";
            return a.key switch
            {
                Key.SelfBuff or Key.ReflectBuff => $"{a.displayName} {a.value}% / {a.turns}턴",
                Key.Heal => $"회복 +{a.value} → {Slots[step.Target].Source.Record.displayName}",
                Key.Defend => $"방어 {a.value}%",
                Key.Taunt => $"도발 {a.turns}턴",
                Key.ManaBurn => $"다음 마나 -{a.value}",
                Key.ChargeHeavyAttack => $"강공격 준비 {a.value}%",
                Key.StealGold => Hero.Guarded ? "탈취 차단" : $"골드 탈취 {a.value}",
                Key.DamageTakenUp => $"취약 +{a.value}% / 물리로 차단",
                Key.AllyDamageUp => $"강화 +{a.value}% / 마법으로 차단",
                _ => a.displayName
            };
        }

        void OnGUI()
        {
            if (scale <= 0) scale = 1;
            var old = GUI.matrix;
            bool enabledBefore = GUI.enabled;
            var colorBefore = GUI.color;
            var backgroundBefore = GUI.backgroundColor;
            try
            {
                GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
                float w = Screen.width / scale, h = Screen.height / scale;
                var label = new GUIStyle(GUI.skin.label) { font = font, fontSize = 17 };
                var button = new GUIStyle(GUI.skin.button) { font = font, fontSize = 17 };
                if (error != null) GUI.Label(new Rect(8, 8, w-16, 90), error, label);
                else Draw(w, h, scale, label, button);
            }
            finally
            {
                GUI.matrix = old;
                GUI.enabled = enabledBefore;
                GUI.color = colorBefore;
                GUI.backgroundColor = backgroundBefore;
            }
        }

        void Draw(float w, float h, float scale, GUIStyle label, GUIStyle button)
        {
            presentation.DrawView(scale, field);
            float width = w / Slots.Length;
            for (int i = 0; i < Slots.Length; i++)
            {
                var s = Slots[i];
                string state = (Battle.Taunt == i ? " 도발" : "") + (s.Guard > 0 ? $" 방어 {s.Guard}%" : "");
                string title = $"{s.Source.Record.id}  {s.Source.Record.displayName}   HP {s.Unit.CurrentHp}/{s.Unit.MaxHp}{state}";
                GUI.enabled = !Busy && !Done && !s.Unit.IsDead && (Battle.Taunt < 0 || Battle.Taunt == i);
                GUI.backgroundColor = selected == i ? Color.cyan : Color.white;
                if (GUI.Button(new Rect(i*width+4, 5, width-8, 70), title + "\n" + Intent(i), button)) Select(i);
            }
            GUI.enabled = true;
            GUI.backgroundColor = Color.white;
            float y = h-Bottom;
            GUI.color = new Color(.07f,.08f,.15f,.96f);
            GUI.DrawTexture(new Rect(0, y, w, Bottom), Texture2D.whiteTexture);
            GUI.color = Color.white;
            string phase = Done ? (Hero.Hp == 0 ? "패배" : "승리") : Busy ? "적 행동 중" : Battle.IntentHidden ? "예상 피해 ?" :
                $"예상 피해 {Math.Min(Hero.Hp,Math.Max(0, Battle.Incoming()-Hero.Block))}";
            GUI.Label(new Rect(14,y+6,670,30), $"R{Battle.Round}     HP {Hero.Hp}/100    MP {Hero.Mana}/3    방어 {Hero.Block}    골드 {Hero.Gold}    {phase}", label);
            GUI.Label(new Rect(14,y+36,630,30), boss ? boss.Status : $"강화 +{Battle.Power}% ({Battle.PowerTurns}턴)    취약 +{Battle.Vulnerability}% ({Battle.VulnerabilityTurns}턴)    {Slots[selected].Source.Record.displayName} 선택", label);
            GUI.enabled = !Busy && !Done && Hero.Mana > 0;
            if (GUI.Button(new Rect(12,y+78,120,50),"물리 공격",button)) Attack(false);
            if (GUI.Button(new Rect(138,y+78,120,50),"마법 공격",button)) Attack(true);
            if (GUI.Button(new Rect(264,y+78,110,50),$"방어 +{GuardValue}",button)) Defend();
            GUI.enabled = !Busy && !Done;
            if (GUI.Button(new Rect(380,y+78,118,50),"턴 종료",button)) EndTurn();
            GUI.enabled = !Busy;
            if (GUI.Button(new Rect(504,y+78,120,50),"다시 시작",button)) Restart();
            GUI.Label(new Rect(14,y+128,320,28), Provider, label);
            string mode = Pattern == Mode.Weighted ? "DB 가중치" : Pattern == Mode.Signature ? "고유 능력" : "공격 고정";
            if (GUI.Button(new Rect(338,y+129,286,27), mode + "  /  모드 변경 후 재시작", button))
                Switch((Mode)(((int)Pattern + 1) % 3));
            GUI.enabled = true;
            int row = 0;
            foreach (string line in history) GUI.Label(new Rect(648,y+9+row++*31,w-652,30),line,label);
        }
    }
}
#endif
