using System;
using System.Collections.Generic;

namespace OZGL4.Collection
{
    internal static class BagCatalog
    {
        internal const int CharmCount = 50;
        internal const int LegacyCharmCount = 34;
        internal const int Crescent = 18;
        // 고리 순서 및 빈칸도 이전 차림 판별에 쓰는 v1 자료다.
        static readonly Dictionary<string, int[]> slots = new()
        {
            ["base"] = new[] { -1, -1, 11, 12 },
            ["bread"] = new[] { 0, -1, 13, -1 },
            ["release"] = new[] { -1, 1, 14 },
            ["hunger"] = new[] { 2, -1, 15 },
            ["survivor"] = new[] { -1, -1, 3 },
            ["void"] = new[] { 4, -1, 20, -1 },
            ["bin"] = new[] { -1, 5, 22 },
            ["dragon"] = new[] { 6, -1, 19, -1 },
            ["wood"] = new[] { 7, 17, -1 },
            ["stars"] = new[] { -1, 8, 18 },
            ["shroom"] = new[] { 9, -1, 23 },
            ["oven"] = new[] { -1, -1, 13, 0 },
            ["loom"] = new[] { -1, 14, 1 },
            ["bell"] = new[] { 15, 2 },
            ["left"] = new[] { -1, -1, 16, 10 },
            ["oak"] = new[] { 17, -1, 7 },
            ["moon"] = new[] { 18, -1, -1, 21 },
            ["scale"] = new[] { 19, -1, 6 },
            ["sun"] = new[] { -1, 20, 11, 23 },
            ["letter"] = new[] { -1, 12, 0 },
            ["watch"] = new[] { 11, -1, -1, 18 },
            ["eclipse"] = new[] { 18, -1, -1, 4 },
            ["light"] = new[] { 24, 25 },
            ["dark"] = new[] { 26, 27 },
            ["myth"] = new[] { 28, 29 },
            ["cosmos"] = new[] { 30, 31 },
            ["witch"] = new[] { 32, 33 },
            ["hero"] = new[] { 36, 37 },
            ["clock"] = new[] { 38, 39 },
            ["spell"] = new[] { 40, 41 },
            ["lucia"] = new[] { 42, 43 },
            ["fury"] = new[] { 44, 45 },
            ["shade"] = new[] { 46, 47 },
            ["hour"] = new[] { 48, 49 },
            ["theatre"] = new[] { 34, 35 },
        };

        internal static string ClassSkin(int adventurer) => adventurer switch
        {
            1 => "hero",
            2 => "clock",
            3 => "spell",
            4 => "lucia",
            5 => "fury",
            6 => "shade",
            _ => null
        };

        internal static bool Ending(string id) => id is "bread" or "release" or "hunger" or "survivor";

        internal static bool Known(string id) => id != null && slots.ContainsKey(id);
        internal static int[] Initial(string id) => (int[])slots[id].Clone();
        internal static int Grade(string id) => id switch
        {
            "light" or "dark" or "myth" or "cosmos" or "witch" or "hour" or "theatre" => 2,
            "base" or "bin" or "shroom" or "oven" or "loom" or "oak" or "scale" or "letter" => 0,
            _ => 1
        };

        internal static bool Valid(string id, int[] pins)
        {
            if (!Known(id) || pins == null || pins.Length != slots[id].Length) return false;
            for (int i = 0; i < pins.Length; i++)
            {
                int n = pins[i];
                if (n < -1 || n >= CharmCount || n >= 0 && Array.IndexOf(pins, n, 0, i) >= 0) return false;
            }
            return true;
        }
    }
}
