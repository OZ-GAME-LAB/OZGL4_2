using OZGL4.Monsters;
using UnitType = global::OZGL4.Monsters.MonsterType;
using UnityEngine;

namespace OZGL4.MonsterTest
{
    public sealed partial class EliteArena
    {
        private static readonly Color Ink = new Color32(18, 18, 33, 255);
        private static readonly Color Panel = new Color32(36, 36, 59, 255);
        private static readonly Color Soft = new Color32(191, 193, 220, 255);
        private static readonly Color Gold = new Color32(255, 205, 103, 255);
        private static readonly Color Mint = new Color32(116, 255, 206, 255);
        private static readonly Color Violet = new Color32(212, 159, 255, 255);
        private static readonly Color Sky = new Color32(137, 214, 255, 255);
        private static readonly Color[] Colors = { Gold, Violet, Mint };
        private GUIStyle text;
        private Font font;
        private int logOffset;

        private static void Fill(Rect rect, Color color)
        {
            var before = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = before;
        }

        private void Label(Rect rect, string value, Color color, int size = 16, bool center = false)
        {
            text.alignment = center ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            text.normal.textColor = color;
            text.fontSize = size;
            var content = new GUIContent(value);
            while (text.fontSize > 11 && text.CalcSize(content).x > rect.width) text.fontSize--;
            GUI.Label(rect, content, text);
        }

        private bool Button(Rect r, string value, Color color, bool active = false, bool enabled = true)
        {
            bool hover = enabled && r.Contains(Event.current.mousePosition);
            Fill(r, active ? color : hover ? Color.Lerp(Panel, color, .23f) : Panel);
            Label(r, value, !enabled ? Soft * .65f : active ? Ink : color, 16, true);
            bool clicked = GUI.Button(r, GUIContent.none, GUIStyle.none);
            return clicked && enabled;
        }

        private void OnGUI()
        {
            if (Battle == null) return;
            if (text == null)
            {
                font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR" }, 18);
                text = new GUIStyle(GUI.skin.label) { font = font, padding = new RectOffset(), clipping = TextClipping.Clip };
            }
            var previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            DrawEffects();
            DrawCards();
            DrawHeader();
            DrawControls();
            GUI.matrix = previous;
        }

        private void OnDestroy()
        {
            Battle?.Dispose();
            if (font) Destroy(font);
            if (halo) Destroy(halo);
        }

        private void DrawHeader()
        {
            Fill(new Rect(0, 0, width, 62), Ink);
            Label(new Rect(20, 8, 160, 46), $"엘리트   /   {Battle.Round} R", Gold, 19);
            float slot = (width - 442) / 3;
            for (int i = 0; i < 3; i++)
                if (Button(new Rect(184 + slot * i, 11, slot - 6, 40), Specials[i], Colors[i],
                    !Battle.Weighted && (int)Battle.Focus == i, !Battle.IsBusy))
                    ResetEncounter((UnitType)i, false);
            if (Button(new Rect(width - 250, 11, 124, 40), "가중치 추첨", Sky, Battle.Weighted, !Battle.IsBusy && !Battle.IsOver))
                Battle.SetWeighted(!Battle.Weighted);
            if (Button(new Rect(width - 120, 11, 104, 40), "다시 시작", Color.white, false, !Battle.IsBusy))
                ResetEncounter(Battle.Focus, Battle.Weighted);
        }

        private string IntentText(EliteMonster enemy)
        {
            if (enemy.Intent == EliteAction.Heal)
                return $"회복 +{enemy.IntentAmount}/{EliteBattle.HealAmount}";
            if (enemy.Intent != EliteAction.PhysicalAttack && enemy.Intent != EliteAction.MagicAttack)
                return Describe(enemy.Intent, enemy.IntentAmount);

            int hit = Battle.PreviewDamage(enemy, out int bonus);
            int raw = enemy.Unit.AttackDamage;
            string label = bonus > 0 ? $"공격 {raw} + 강화 {bonus}" : $"공격 {raw}";
            return hit != raw + bonus ? $"{label} → {hit}" : label;
        }

        private void DrawCards()
        {
            float cardWidth = Mathf.Min(192, field.height * .268f, width * .155f);
            for (int i = 0; i < 3; i++)
            {
                var enemy = Battle.Enemies[i];
                var unit = enemy.Unit;
                if (unit.IsDead) continue;
                Vector2 center = Point(homes[i] + Vector3.up * .94f);
                var r = new Rect(Mathf.Clamp(center.x - cardWidth / 2, 4, width - cardWidth - 4),
                    Mathf.Max(68, center.y - 68), cardWidth, 64);
                bool selected = Battle.Target == unit;
                Color accent = Colors[i];
                Fill(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), selected ? accent : Panel);
                Fill(r, Ink);
                Label(new Rect(r.x, r.y + 2, r.width, 21), $"{enemy.DisplayName}  {unit.CurrentHp}/{unit.MaxHp}", accent, 15, true);
                string status = (enemy.IsGuarding ? " 방어중" : "") + (enemy.IsBuffed && enemy.Intent != EliteAction.PhysicalAttack && enemy.Intent != EliteAction.MagicAttack ? " 강화" : "");
                Label(new Rect(r.x + 3, r.y + 23, r.width - 6, 28),
                    IntentText(enemy) + status, Color.white, 15, true);
                Fill(new Rect(r.x + 7, r.yMax - 10, r.width - 14, 5), Panel);
                Fill(new Rect(r.x + 7, r.yMax - 10, (r.width - 14) * unit.CurrentHp / unit.MaxHp, 5), accent);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none) && !Battle.IsBusy && !Battle.IsOver)
                    Battle.Select(unit);
            }
            DrawPopup();
        }

        private void DrawControls()
        {
            float y = field.yMax;
            float split = width * .61f;
            Fill(new Rect(0, y, width, 196), Ink);
            Fill(new Rect(split, y + 15, 1, 166), Panel);
            string status = (Battle.IsVulnerable ? "   취약" : "") + (Battle.IsTaunted ? "   도발" : "") + (Battle.PlayerGuarding ? "   방어" : "");
            Label(new Rect(20, y + 10, split - 40, 30),
                $"HP {Battle.PlayerHp}/100     마나 {Battle.PlayerMana}/3     골드 {Battle.PlayerGold}    {status}", Sky, 20);
            Fill(new Rect(20, y + 45, split - 40, 5), Panel);
            Fill(new Rect(20, y + 45, (split - 40) * Battle.PlayerHp / 100f, 5), Sky);

            string info = Battle.IsOver ? Battle.HasWon ? "전투 승리" : "전투 패배"
                : Battle.IsBusy ? step == null ? "행동 처리 중" : Describe(step.Action, step.Amount)
                : $"턴 넘김 HP {Battle.PreviewHp(false)}    /    방어 HP {Battle.PreviewHp(true)}";
            Label(new Rect(20, y + 55, split - 40, 28), info, Color.white, 17);
            float slot = (split - 32) / 4;
            for (int i = 0; i < 4; i++)
            {
                EliteMove move = (EliteMove)i;
                int hit = i < 2 && !Battle.IsOver && !Battle.IsBusy ? Battle.PreviewAttack(move) : 0;
                string label = move switch
                {
                    EliteMove.PhysicalAttack => hit > 0 ? $"물리 {hit}" : "물리",
                    EliteMove.MagicAttack => hit > 0 ? $"마법 {hit} · MP 1" : "마법",
                    EliteMove.Guard => "방어 50%",
                    _ => "턴 넘김"
                };
                if (Button(new Rect(20 + slot * i, y + 89, slot - 8, 46), label,
                    i == 1 ? Violet : Color.white, false, !Battle.IsBusy && Battle.CanPlay(move))) Command(move);
            }
            string hint = Battle.Weighted ? "도발·마나번·회복 20%  /  공격 35%  /  방어 25%  /  고유기 20%" : Counters[(int)Battle.Focus];
            Label(new Rect(20, y + 145, split - 40, 32), hint, Soft);
            DrawLog(split + 20, y + 12, width - split - 40);
        }

        private void DrawLog(float x, float y, float w)
        {
            var events = Battle.Events;
            int max = Mathf.Max(0, events.Count - 5);
            Label(new Rect(x, y, w - 120, 30), "전투 기록", Gold, 18);
            if (Button(new Rect(x + w - 104, y, 50, 28), "이전", Soft, false, logOffset < max))
                logOffset = Mathf.Min(max, logOffset + 5);
            if (Button(new Rect(x + w - 50, y, 50, 28), "최근", Soft, false, logOffset > 0)) logOffset = 0;
            for (int row = 0; row < 5 && row + logOffset < events.Count; row++)
            {
                var entry = events[row + logOffset];
                float line = y + 36 + row * 26;
                Label(new Rect(x, line, 40, 26), $"{entry.Round}R", Gold, 14);
                Label(new Rect(x + 42, line, w - 42, 26), entry.Text, row == 0 ? Color.white : Soft, 15);
            }
        }
    }
}
