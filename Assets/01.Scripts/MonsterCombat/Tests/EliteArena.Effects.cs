using UnityEngine;

namespace OZGL4.MonsterTest
{
    public sealed partial class EliteArena
    {
        private Texture2D halo;
        private Vector2 Point(Vector3 world)
        {
            var p = view.WorldToScreenPoint(world);
            return new Vector2(p.x / scale, height - p.y / scale);
        }

        private static Color Tint(EliteAction action) => action switch
        {
            EliteAction.Curse or EliteAction.MagicAttack => Violet,
            EliteAction.Buff or EliteAction.Heal => Mint,
            EliteAction.Guard or EliteAction.ManaBurn => Sky,
            EliteAction.PhysicalAttack => new Color(1, .53f, .43f),
            _ => Gold
        };

        private void Glow(Vector2 p, Color color, float radius)
        {
            if (!halo)
            {
                halo = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 64; y++)
                    for (int x = 0; x < 64; x++)
                    {
                        float d = new Vector2(x - 31.5f, y - 31.5f).magnitude / 32;
                        halo.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1 - d), 2)));
                    }
                halo.Apply(false, true);
            }
            var before = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(p.x - radius, p.y - radius, radius * 2, radius * 2), halo);
            GUI.color = before;
        }

        private static void Line(Vector2 a, Vector2 b, Color color, float thickness = 2)
        {
            Vector2 delta = b - a;
            Matrix4x4 saved = GUI.matrix;
            GUI.matrix = saved * Matrix4x4.TRS(a, Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg), Vector3.one);
            Fill(new Rect(0, -thickness / 2, delta.magnitude + .6f, thickness), color);
            GUI.matrix = saved;
        }

        private static Vector2 Polar(float angle, float radius, float ratio = 1) =>
            new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * ratio) * radius;

        private static void Ring(Vector2 p, float radius, Color color, float ratio = .59f, int sides = 32)
        {
            Vector2 previous = p + Polar(0, radius, ratio);
            for (int i = 1; i <= sides; i++)
            {
                Vector2 end = p + Polar(2 * Mathf.PI * i / sides, radius, ratio);
                Line(previous, end, color);
                previous = end;
            }
        }

        private void Seal(Vector2 p, float size, Color color)
        {
            Glow(p, color, size * 1.4f);
            Ring(p, size, color, 1);
            for (int i = 0; i < 6; i++)
            {
                float a = Time.time * 2 + i * Mathf.PI / 3;
                Line(p + Polar(a, size), p + Polar(a + 2 * Mathf.PI / 3, size), color);
            }
        }

        private static Vector2 Arc(Vector2 start, Vector2 end, float t, float lift) =>
            Vector2.Lerp(start, end, t) + Vector2.up * (4 * lift * t * (1 - t));

        private void Beam(Vector2 start, Vector2 end, Color color, float t, bool preview = false, float lift = 38)
        {
            Vector2 last = start;
            for (int i = 1; i <= 30; i++)
            {
                float f = i / 30f;
                Vector2 p = Arc(start, end, f, lift);
                if (preview && i % 2 == 0) Line(last, p, color * .8f, 1.6f);
                if (!preview && f <= t)
                    Line(last, p, color, Mathf.Lerp(1.2f, 6, 1 - (t - f) * 3));
                last = p;
            }
            Vector2 head = Arc(start, end, t, lift);
            Glow(head, color, preview ? 22 : 44);
            Ring(head, preview ? 3 : 6, Color.white, 1, 4);
        }

        private void DrawEffects()
        {
            if (Event.current.type != EventType.Repaint) return;
            float size = field.height / (2 * view.orthographicSize);
            Vector2 hero = Point(Aim(null));
            float loop = Mathf.Repeat(Time.time * .56f, 1);
            for (int i = 0; i < 3; i++)
            {
                var unit = units[i];
                if (unit.IsDead) continue;
                Vector3 world = Aim(unit);
                var enemy = Battle?.Enemies[i];
                bool selected = unit == Battle?.Target;
                bool guarded = enemy?.IsGuarding ?? false;
                bool buffed = enemy?.IsBuffed ?? false;
                bool preview = Battle != null && !Battle.IsBusy && !Battle.IsOver;
                var intent = enemy?.Intent;
#if UNITY_EDITOR
                if (session)
                {
                    selected = i == session.Selected && !session.Done;
                    guarded = session.Slots[i].Guard > 0;
                    buffed = session.Battle.Power > 0;
                    preview = !session.Busy && !session.Done;
                    var pending = session.Battle.Preview(i);
                    intent = pending == null ? null : ToAnimation(pending);
                }
#endif
                Vector2 pos = Point(world);
                if (selected)
                {
                    Vector2 feet = Point(new Vector3(world.x, hitboxes[i].bounds.min.y, world.z));
                    Ring(feet, size * .85f, Colors[i]);
                    Ring(feet, size * (.91f + .04f * Mathf.Sin(Time.time * 5)), Colors[i] * .65f);
                }
                if (guarded) Ring(pos, size * .81f, Sky, 1, 8);
                if (buffed && i != 2) Beam(Point(units[2].transform.position), pos, Mint, loop, false, 16);
                if (!preview) continue;
                if (intent == EliteAction.Steal || intent == EliteAction.Curse)
                    Beam(pos, hero, Colors[i], loop, true);
                if (intent == EliteAction.Buff)
                    for (int j = 0; j < 2; j++)
                        if (!units[j].IsDead) Beam(pos, Point(homes[j]), Mint, loop, true);
            }
            bool vulnerable = Battle?.IsVulnerable ?? false, defending = Battle?.PlayerGuarding ?? false;
#if UNITY_EDITOR
            if (session)
            {
                vulnerable = session.Battle.Vulnerability > 0;
                defending = session.Hero.Guarded;
            }
#endif
            if (vulnerable) Seal(hero, .84f * size, Violet);
            if (defending) Ring(hero, size * .94f, Sky, 1, 8);
            if (step == null) return;
            Vector2 start = step.Actor ? Point(step.Actor.ProjectileOrigin(Hitbox(step.Actor).bounds.center)) : hero;
            Vector2 end = step.Target ? Point(Aim(step.Target)) : hero;
            Color color = Tint(step.Action);
            switch (step.Action)
            {
                case EliteAction.Steal:
                    if (progress > .5f)
                        for (int j = 0; j < stolen; j++)
                        {
                            float f = Mathf.Clamp01((progress - .5f) * 2.6f - j * .07f);
                            Vector2 coin = Arc(hero, Point(homes[0]), f, 38 + 10 * j);
                            Glow(coin, Gold, 25);
                            Ring(coin, 7, Gold, 1, 12);
                            Line(coin + Vector2.up * 3, coin - Vector2.up * 3, Color.white);
                        }
                    else Beam(start, end, Gold, progress * 2);
                    break;
                case EliteAction.Curse:
                    for (int i = -1; i <= 1; i++) Beam(start, end, Violet, progress, false, 40 + i * 28);
                    Seal(end, size * (.48f + progress * .55f), Violet);
                    break;
                case EliteAction.Buff:
                    foreach (var ally in step.Targets)
                    {
                        Vector2 dest = Point(ally.transform.position);
                        Beam(start, dest, Mint, progress);
                        Ring(dest, size * progress, Mint);
                    }
                    break;
                case EliteAction.Interrupt:
                    for (int i = 0; i < 10; i++)
                    {
                        Vector2 dir = Polar(i * .628f, size);
                        Line(start + dir * progress, start + dir * (progress + .24f), Gold, 4);
                    }
                    break;
                case EliteAction.ManaBurn:
                    Beam(hero, start, Sky, progress);
                    break;
                case EliteAction.MagicAttack:
                case EliteAction.Heal:
                    Beam(start, end, step.Actor ? color : Sky, progress);
                    break;
                case EliteAction.PhysicalAttack:
                    Glow(start, color, size);
                    break;
                default:
                    Seal(start, size * progress, color);
                    break;
            }
        }

        private void DrawPopup()
        {
            float age = Time.time - lastHit;
            if (popup == null || age > .94f || Event.current.type != EventType.Repaint) return;
            Vector2 pos = Point(impact);
            if (age < .3f)
            {
                Glow(pos, hitColor, 105 * (1 - age / .3f));
                for (int i = 0; i < 12; i++)
                {
                    var dir = Polar(i * Mathf.PI / 6, 1);
                    Line(pos + dir * (age * 240), pos + dir * (age * 240 + 13), hitColor, 3);
                }
            }
            var r = new Rect(Mathf.Clamp(pos.x - 102, 0, width - 204), Mathf.Max(66, pos.y - 35 - age * 58), 204, 36);
            Fill(r, new Color(.04f, .04f, .09f, .84f));
            Label(r, popup, hitColor, 21, true);
        }
    }
}
