using OZGL4.Monsters;
using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class BattleCompass
    {
        // Draw on the compass' existing mesh. The silhouette stays readable with motion and color cues off.
        void Seal(BossMove move, float x, float y, Color gold, Color light)
        {
            var dark = Ink(0x1d141c);
            void Line(float a, float b, float c, float d, float w = 2.4f) =>
                Stroke(new Vector2(x + a, y + b), new Vector2(x + c, y + d), w, gold, light);
            void Rune(float a, float b, float w, float h) => Gem(x + a, y + b, w, h, gold, light);
            void Chip(float a, float b, float c, float d, float w)
            {
                var from = new Vector2(x + a, y + b);
                var to = new Vector2(x + c, y + d);
                var normal = Vector2.Perpendicular(to - from).normalized * w;
                var mid = Vector2.Lerp(from, to, .45f);
                int p = Vertex(from, gold);
                Vertex(mid - normal, light);
                Vertex(mid + normal, gold);
                Vertex(to, light);
                Quad(p);
            }
            void Ring(float a, float b, float r, float width = 2.4f) =>
                Arc(x + a, y + b, r, 0, Tau, width, light, 28, 0);
            switch (move)
            {
                case BossMove.Rally:
                    for (int i = 0; i < 4; i++)
                    {
                        float v = Tau * i * .25f;
                        Chip(4 * Cos(v), 4 * Sin(v), 20 * Cos(v), 20 * Sin(v), 4f);
                    }
                    Ring(0, 0, 6, 2.3f);
                    break;
                case BossMove.TwinCut:
                case BossMove.Draw:
                case BossMove.Falling:
                    Chip(-12, 10, 5, -14, 3.1f);
                    Chip(-3, 14, 14, -10, 3.1f);
                    Line(-15, 4, -7, 10, 2);
                    Line(-6, 8, 2, 14, 2);
                    break;
                case BossMove.Rush:
                case BossMove.Memory:
                case BossMove.Brand:
                    Line(-12, -9, 0, -14);
                    Line(0, -14, 12, -9);
                    for (int i = -1; i <= 1; i += 2)
                    {
                        Line(12 * i, -9, 10 * i, 6);
                        Line(10 * i, 6, 0, 15);
                    }
                    Rune(0, -3, 4, 9);
                    break;
                case BossMove.Gate:
                case BossMove.Prayer:
                case BossMove.Overlap:
                    Chip(0, 6, 0, -18, 6);
                    Line(-10, 4, -7, 8);
                    Line(10, 4, 7, 8);
                    Line(-7, 8, 7, 8);
                    Line(0, 7, 0, 16, 3);
                    Rune(0, 16, 3.5f, 3.5f);
                    break;
                case BossMove.Kindle:
                case BossMove.Watch:
                case BossMove.Muster:
                    Rune(0, -7, 4.5f, 8);
                    Arc(x, y - 7, 11, -.44f, 4.02f, 2.8f, light, 22);
                    Line(0, 5, 0, 16);
                    Rune(0, 16, 3, 3);
                    break;
                case BossMove.Grove:
                    for (int i = -1; i <= 1; ++i)
                    {
                        float u = i * 12, v = i == 0 ? -8 : .5f;
                        Rune(u, v, 5, 10);
                        Line(u, v + 7, .5f * u, 12);
                    }
                    Line(-13, 13, 13, 13, 2);
                    break;
                case BossMove.Sap:
                    Line(0, -5, 0, 16);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Chip(0, 8, 18 * s, -7, 5);
                        Chip(0, 14, 15 * s, 7, 3.4f);
                    }
                    Rune(0, -10, 5.1f, 9.8f);
                    break;
                case BossMove.Roots:
                    Rune(0, -11, 6, 8);
                    Line(0, -6, 0, 3, 4);
                    Chip(0, 2, 0, 19, 3);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Line(0, -1, 11 * s, -5);
                        Line(11 * s, -5, 18 * s, -3);
                        Line(0, 1, 9 * s, 6);
                        Line(9 * s, 6, 10 * s, 15);
                        Chip(9 * s, 6, 18 * s, 7, 2.4f);
                    }
                    break;
                case BossMove.Pitch:
                    Ring(5, -3, 11);
                    Arc(x + 5, y - 3, 5.6f, .23f, Tau * .75f, 2.4f, gold, 21, .09f);
                    Line(-18, 2, -7, -9);
                    Line(-14, 12, -5, 3);
                    Line(-8, 16, 0, 8);
                    break;
                case BossMove.Slam:
                    Line(0, -17, 0, 4, 4);
                    Line(-9, -3, 0, 6, 3);
                    Line(9, -3, 0, 6, 3);
                    Line(-16, 11, 16, 11);
                    for (int s = -1; s <= 1; s += 2) Chip(10 * s, 7, 19 * s, -3, 2.3f);
                    break;
                case BossMove.Quake:
                    Line(-18, 2, -10, 2);
                    Line(-10, 2, -5, -10);
                    Line(-5, -10, 1, 14, 3);
                    Line(1, 14, 7, -6, 3);
                    Line(7, -6, 11, 2);
                    Line(11, 2, 18, 2);
                    Rune(-1, -15, 2.8f, 4);
                    break;
                case BossMove.Fog:
                    for (int i = -1; i <= 1; i += 2)
                        Arc(x, y + 13 * i, 22.25f, -PI * i * .5f - .95f, 1.9f, 2.5f, gold, 24);
                    Rune(0, 0, 5.8f, 7.7f);
                    Line(-8, 14, 8, 14, 1.7f);
                    Line(-8, -14, 8, -14, 1.7f);
                    break;
                case BossMove.Bark:
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Line(0, -16, s * 14, -10);
                        Line(s * 14, -10, s * 11, 6, 3);
                        Line(s * 11, 6, 0, 16);
                    }
                    Line(3, -12, -4, 0);
                    Line(-4, 0, 3, 0);
                    Line(3, 0, -2, 11);
                    break;
                case BossMove.Drain:
                    Arc(x, y + 2, 9, -.66f, PI + 1.32f, 3.1f, gold, 24, 0);
                    Line(-7, -4, 0, -17);
                    Line(7, -4, 0, -17);
                    Rune(0, 1, 4, 7);
                    Arc(x, y, 16, -.1f, PI + .2f, 2.2f, light, 24);
                    break;
                case BossMove.Nest:
                    for (int s = -1; s <= 1; s += 2)
                    {
                        var u = s * 8.7f;
                        var v = s * 2.6f;
                        Arc(x + u, y + v + 3, 7, -.44f, PI + .88f, 2.2f, light, 19, 0);
                        Line(u - 6.3f, v + .4f, u - 3.3f, v - 9);
                        Line(u + 6.3f, v + .4f, u + 3.3f, v - 9);
                        Arc(x + u, y + v - 7.6f, 3.45f, -2.75f, 2.39f, 2.4f, gold, 10, 0);
                        Rune(u, v + 1, 2.9f, 5);
                    }
                    break;
                case BossMove.Altar:
                    Line(-17, -1, 17, -1, 3);
                    Line(-9, 1, -6, 11, 3);
                    Line(9, 1, 6, 11, 3);
                    Line(-13, 13, 13, 13, 3);
                    Rune(0, -11, 5.9f, 9.7f);
                    Rune(0, 6, 2.4f, 4.4f);
                    break;
                case BossMove.Dive:
                    for (int i = -1; i <= 1; i++)
                    {
                        float u = i * 9;
                        Chip(u + 6, i == 0 ? -18 : -12, u - 6, i == 0 ? 18 : 12, 3.3f);
                    }
                    break;
                case BossMove.Wing:
                    Line(-12, 13, -15, -5, 3);
                    Line(-15, -5, 15, -15, 3);
                    for (int i = 0; i < 4; i++) Chip(-12, -3 + i * 5.6f, 19 - i * 4.5f, -12 + i * 8, 2.9f);
                    break;
                case BossMove.Mirror:
                    Gem(x, y, 14, 20, gold, light);
                    Gem(x, y, 10.3f, 15, dark, dark);
                    Line(2, -13, -3, -1);
                    Line(-3, -1, 4, 1);
                    Line(4, 1, -2, 14);
                    break;
                case BossMove.Heat:
                    for (int i = 0; i < 2; i++)
                    {
                        int v = i * 8;
                        Line(-13 + v / 2, -5 + v, 0, -14 + v, 3);
                        Line(13 - v / 2, -5 + v, 0, -14 + v, 3);
                    }
                    Rune(0, 10, 6, 9);
                    break;
                case BossMove.Rain:
                    for (int i = -1; i <= 1; i++)
                    {
                        float u = i * 10 - 4, v = i == 0 ? 12 : i * 5 + 2;
                        Ring(u, v, 4, 3);
                        Chip(u + 1, v - 3, u + 9, v - 19, 2.9f);
                    }
                    break;
                case BossMove.Eclipse:
                    Ring(0, 0, 12.4f);
                    Arc(x + 4.3f, y - 4.3f, 11.4f, 1.22f, 2.31f, 3.4f, gold, 21);
                    for (int i = 0; i < 8; ++i)
                    {
                        float a = i * .125f * Tau;
                        Chip(14 * Cos(a), 14 * Sin(a), 20 * Cos(a), 20 * Sin(a), 1.76f);
                    }
                    break;
            }
        }
    }
}
