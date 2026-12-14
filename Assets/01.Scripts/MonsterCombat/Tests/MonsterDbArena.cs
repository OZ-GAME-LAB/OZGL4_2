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
    // 전용 씬에서 명시적으로 요청한 한 번의 플레이에만 사용한다.
    public sealed class MonsterDbArena : MonoBehaviour
    {
        public const string Request = "OZGL4.MonsterTest.DbScene";
        public MonsterActionResolver Battle { get; private set; }
        public MonsterTestReceiver Hero { get; private set; }
        public bool Busy { get; private set; }
        public MonsterTurnPlanner[] Slots { get; private set; }
        readonly Queue<string> history = new();
        Transform hero;
        Camera view;
        Font font;
        Vector3? orb;
        int selected;
        string error;
        bool Done => Hero.Hp == 0 || Slots.All(s => s.Unit.IsDead);

        public static bool TryStart(MonoBehaviour owner, Camera camera, Transform player, MonsterUnit[] units, MonsterGrade grade)
        {
            string path = SessionState.GetString(Request, "");
            if (path.Length == 0 || path != owner.gameObject.scene.path) return false;
            SessionState.EraseString(Request);
            owner.enabled = false;
            var arena = owner.gameObject.AddComponent<MonsterDbArena>();
            try
            {
                arena.Setup(camera, player, units, grade);
            }
            catch (Exception ex)
            {
                arena.error = "DB 전투 초기화 중단  " + ex.Message;
                Debug.LogException(ex);
            }
            return true;
        }

        void Setup(Camera camera, Transform player, MonsterUnit[] units, MonsterGrade grade)
        {
            view = camera;
            hero = player;
            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR" }, 18);
            var data = DataManager.Instance;
            if (!data)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<DataManager>("Assets/02.Prefabs/Manager/DataManager.prefab");
                if (!prefab) throw new InvalidOperationException("DataManager 프리팹 누락");
                data = Instantiate(prefab);
            }
            var rows = data.GetMonstersByGrade(grade).Select(m => m.Data).ToArray();
            Slots = units.Select(unit =>
            {
                var matches = rows.Where(r => r.type == MonsterActionSource.DbType(unit.Type)).ToArray();
                if (matches.Length != 1) throw new InvalidOperationException($"{grade} {unit.Type} 대응 ID {matches.Length}개");
                return new MonsterTurnPlanner(unit, data, matches[0].id);
            }).ToArray();
            Restart();
        }

        public void Restart()
        {
            if (Busy) return;
            Battle?.Dispose();
            Hero = new MonsterTestReceiver();
            Battle = new MonsterActionResolver(Slots, Hero);
            Battle.Log += Record;
            Battle.Restart();
            selected = 0;
            history.Clear();
            Refresh();
            Record("카드 선택 후 공격 / 행동마다 마나 1 소모");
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
            foreach (var s in Slots) s.Unit.gameObject.SetActive(!s.Unit.IsDead);
            if (Battle.Taunt >= 0) selected = Battle.Taunt;
            else if (Slots[selected].Unit.IsDead && !Done) selected = Array.FindIndex(Slots, s => !s.Unit.IsDead);
        }

        public void Attack(bool magic)
        {
            if (Busy || Done || !Hero.Spend()) return;
            int damage = Battle.Hit(selected, MonsterTestReceiver.Attack, magic);
            Record($"{Slots[selected].Source.Record.displayName} 피격 -{damage}");
            Refresh();
        }

        public void EndTurn()
        {
            if (!Busy && !Done) StartCoroutine(Sequence());
        }

        IEnumerator Sequence()
        {
            Busy = true;
            while (Hero.Hp > 0 && Battle.Next() is { } step)
            {
                var unit = step.Actor.Unit;
                var root = unit.transform;
                var home = root.position;
                bool reach = step.Strike || step.Action.key == Key.StealGold;
                bool cast = (reach && unit.Type == OZGL4.Monsters.MonsterType.Magic) || step.Action.key == Key.ManaBurn;
                var body = unit.GetComponentInChildren<BoxCollider>().bounds;
                var target = hero.GetComponentInChildren<BoxCollider>().bounds;
                Vector3 offset = reach && !cast ? MonsterContact.Offset(body, target) : Vector3.up * .36f;
                for (float t = 0; t < 1; t += Time.deltaTime / .42f)
                {
                    if (cast) orb = Vector3.Lerp(unit.ProjectileOrigin(body.center), target.center, t);
                    else root.position = home + offset * Mathf.SmoothStep(0, 1, t);
                    yield return null;
                }
                if (cast) orb = target.center;
                else root.position = home + offset;
                Battle.Impact(step);
                yield return new WaitForSeconds(.09f);
                orb = null;
                for (float t = 0; t < 1; t += Time.deltaTime / .28f)
                {
                    if (!cast) root.position = home + offset * (1 - Mathf.SmoothStep(0, 1, t));
                    yield return null;
                }
                root.position = home;
            }
            if (Hero.Hp > 0)
            {
                Hero.Refill();
                Battle.CompleteRound();
                Refresh();
            }
            Busy = false;
        }

        string Intent(int i)
        {
            var s = Slots[i];
            if (s.Unit.IsDead) return "전투 불능";
            var step = Battle.Preview(i);
            if (step == null) return "시전 차단";
            if (Battle.Finished(i)) return "행동 완료";
            var a = step.Action;
            if (step.Strike) return (s.Released ? "강공격" : s.Intent.key == Key.Heal ? "회복 대상 없음 → 공격" : "공격")
                + $" {Battle.AttackPreview(i)}";
            return a.key switch
            {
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
            float scale = Mathf.Min(Screen.width / 1080f, Screen.height / 640f);
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float w = Screen.width / scale, h = Screen.height / scale;
            var label = new GUIStyle(GUI.skin.label) { font = font, fontSize = 17 };
            var button = new GUIStyle(GUI.skin.button) { font = font, fontSize = 17 };
            if (error != null) GUI.Label(new Rect(8, 8, w-16, 90), error, label);
            else Draw(w, h, scale, label, button);
            GUI.matrix = old;
        }

        void Draw(float w, float h, float scale, GUIStyle label, GUIStyle button)
        {
            float width = w / Slots.Length;
            for (int i = 0; i < Slots.Length; i++)
            {
                var s = Slots[i];
                string state = (Battle.Taunt == i ? " 도발" : "") + (s.Guard > 0 ? $" 방어 {s.Guard}%" : "");
                string title = $"{s.Source.Record.id}  {s.Source.Record.displayName}   HP {s.Unit.CurrentHp}/{s.Unit.MaxHp}{state}";
                GUI.enabled = !Busy && !Done && !s.Unit.IsDead && (Battle.Taunt < 0 || Battle.Taunt == i);
                GUI.backgroundColor = selected == i ? Color.cyan : Color.white;
                if (GUI.Button(new Rect(i*width+4, 5, width-8, 70), title + "\n" + Intent(i), button)) selected = i;
            }
            GUI.enabled = true;
            GUI.backgroundColor = Color.white;
            if (orb.HasValue)
            {
                Vector3 p = view.WorldToScreenPoint(orb.Value) / scale;
                GUI.color = new Color(.84f,.5f,1);
                GUI.DrawTexture(new Rect(p.x-10,h-p.y-10,20,20), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
            float y = h-144;
            GUI.color = new Color(.07f,.08f,.15f,.96f);
            GUI.DrawTexture(new Rect(0, y, w, 144), Texture2D.whiteTexture);
            GUI.color = Color.white;
            string phase = Done ? (Hero.Hp == 0 ? "패배" : "승리") : Busy ? "적 행동 중" :
                $"예상 피해 {Math.Min(Hero.Hp,Math.Max(0, Battle.Incoming()-Hero.Block))}";
            GUI.Label(new Rect(14,y+6,670,30), $"DB   R{Battle.Round}     HP {Hero.Hp}/100    MP {Hero.Mana}/3    방어 {Hero.Block}    골드 {Hero.Gold}    {phase}", label);
            GUI.Label(new Rect(14,y+36,670,30), $"강화 +{Battle.Power}% ({Battle.PowerTurns}턴)    취약 +{Battle.Vulnerability}% ({Battle.VulnerabilityTurns}턴)    {Slots[selected].Source.Record.displayName} 선택", label);
            GUI.enabled = !Busy && !Done && Hero.Mana > 0;
            if (GUI.Button(new Rect(12,y+78,120,50),"물리 공격",button)) Attack(false);
            if (GUI.Button(new Rect(138,y+78,120,50),"마법 공격",button)) Attack(true);
            if (GUI.Button(new Rect(264,y+78,110,50),$"방어 +{MonsterTestReceiver.BlockPerUse}",button))
            {
                Hero.Guard();
                Record($"방어도 +{MonsterTestReceiver.BlockPerUse}");
            }
            GUI.enabled = !Busy && !Done;
            if (GUI.Button(new Rect(380,y+78,118,50),"턴 종료",button)) EndTurn();
            GUI.enabled = !Busy;
            if (GUI.Button(new Rect(504,y+78,120,50),"다시 시작",button)) Restart();
            GUI.enabled = true;
            int row = 0;
            foreach (string line in history) GUI.Label(new Rect(648,y+9+row++*31,w-652,30),line,label);
        }
    }
}
#endif
