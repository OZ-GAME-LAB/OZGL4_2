#if UNITY_EDITOR
using System;
using UnityEngine;
using Key = MonsterActionKey;

namespace OZGL4.MonsterTest
{
    public sealed partial class MonsterMapMotionTest
    {
        Font font;
        const float Width = 1024, Height = 576;
        public static Rect Card(int i, int count)
        {
            float cell = (Width - 16) / count;
            return new Rect(12 + i * cell, 8, cell - 8, 80);
        }

        public string Intent(int i)
        {
            if (Spawner.Spawned[i].Unit.IsDead) return "전투 불능";
            if (Encounter.Finished) return "전투 종료";
            if (Encounter.Acted(i)) return "행동 완료";
            var step = Encounter.Preview(i);
            if (step == null) return "시전 차단";
            var a = step.Action;
            if (step.Strike) return (step.Actor.Released ? "강공격 " : "공격 ") + Encounter.PreviewDamage(i);
            return a.key switch
            {
                Key.Defend => $"방어 {a.value}%",
                Key.Heal => $"{step.Target + 1}번 회복 +{Math.Min(a.value, Missing(step.Target))}",
                Key.Taunt => $"도발 {a.turns}턴",
                Key.ChargeHeavyAttack => $"강공격 준비 {a.value}%",
                Key.ManaBurn => $"다음 마나 -{a.value}",
                Key.StealGold => guarded ? "탈취 방어" : $"골드 탈취 {Math.Min(Gold, a.value)}",
                Key.AllyDamageUp => $"아군 강화 +{a.value}%",
                Key.DamageTakenUp => $"취약 +{a.value}%",
                _ => a.displayName
            };
        }

        int Missing(int i)
        {
            var unit = Spawner.Spawned[i].Unit;
            return unit.MaxHp - unit.CurrentHp;
        }

        void OnGUI()
        {
            if (Encounter == null) return;
            var matrix = GUI.matrix;
            var enabled = GUI.enabled;
            float scale = Mathf.Min(Screen.width / Width, Screen.height / Height);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            try
            {
                float x = (Screen.width / scale - Width) / 2;
                float y = Screen.height / scale - 152;
                var text = new GUIStyle(GUI.skin.label) { font = font, fontSize = 17, alignment = TextAnchor.MiddleCenter };
                var button = new GUIStyle(GUI.skin.button) { font = font, fontSize = 17 };
                var units = Spawner.Spawned;
                for (int i = 0; i < units.Count; i++)
                {
                    var r = Card(i, units.Count);
                    r.x += x;
                    var u = units[i].Unit;
                    DataManager.Instance.TryGetMonsterRecord(units[i].MonsterId, out var row);
                    string prefix = Encounter.ForcedTarget == i ? "[도발] " : Selected == i ? "[대상] " : "";
                    string label = $"{prefix}{i+1}. {row.displayName}   HP {u.CurrentHp}/{u.MaxHp}\n{Intent(i)}";
                    GUI.enabled = !Busy && !Encounter.Finished && !u.IsDead;
                    if (GUI.Button(r, label, button)) Select(i);
                    GUI.enabled = true;
                    var bar = new Rect(r.x + 10, r.yMax - 10, r.width - 20, 4);
                    GUI.DrawTexture(bar, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, Color.black, 0, 0);
                    bar.width *= u.CurrentHp / (float)u.MaxHp;
                    if (bar.width > 0) GUI.DrawTexture(bar, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0,
                        u.IsElite ? new Color(1,.68f,.28f) : new Color(.28f,.86f,.74f), 0, 0);
                }
                GUI.Box(new Rect(x+8, y, Width-16, 148), "");
                string state = Encounter.Finished ? (Player.IsDead ? "패배" : "승리") : Busy ? "적 행동 중" : $"예상 피해 {Encounter.PendingDamage}";
                GUI.Label(new Rect(x+10,y,1004,26), $"{current.Label}    R{Encounter.Round}    HP {Player.CurrentHp}/{Player.MaxHp}    MP {Player.CurrentMp}/{Player.MaxMp}    방어 {Player.CurrentBlock}    골드 {Gold}    {state}",text);
                GUI.Label(new Rect(x+10,y+26,1004,26),last,text);
                bool Button(int i, int count, float top, string label)
                {
                    float w = (Width-24)/count;
                    return GUI.Button(new Rect(x+14+i*w,top,w-4,42), label,button);
                }
                GUI.enabled = Ready;
                if (Button(0,4,y+54,$"물리 공격 {Attack}")) Strike(false);
                if (Button(1,4,y+54,$"마법 공격 {Attack}")) Strike(true);
                if (Button(2,4,y+54,$"방어 +{Block}")) Defend();
                GUI.enabled = !Busy && !Encounter.Finished;
                if (Button(3,4,y+54,"턴 종료")) Play(false);
                GUI.enabled = !Busy;
                int index = Array.IndexOf(Groups,current);
                if (Button(0,6,y+100,"일반 3종")) Load(false,weighted);
                if (Button(1,6,y+100,"엘리트 3종")) Load(true,weighted);
                if (Button(2,6,y+100,"이전 무리")) Load(Groups[(Math.Max(0,index)+Groups.Length-1)%Groups.Length],true);
                if (Button(3,6,y+100,"다음 무리")) Load(Groups[(index+1)%Groups.Length],true);
                if (Button(4,6,y+100,weighted ? "현재 DB 가중치" : "현재 공격 고정")) Load(current,!weighted);
                GUI.enabled = true;
                if (Button(5,6,y+100,"다시 시작")) Load(current,weighted);
            }
            finally { GUI.enabled = enabled; GUI.matrix = matrix; }
        }
    }
}
#endif
