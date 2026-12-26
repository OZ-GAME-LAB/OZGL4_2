using UnityEngine;

// 공격용으로 만든 색에 한 번만 적용한다. 광량과 알파 곡선은 원래 궤적을 따른다.
internal static class ImpactPalette
{
    static readonly Color Cyan = new(.039f, .695f, 1f);
    static readonly Color Ice = new(.36f, .98f, 1f);
    static readonly Color Crimson = new(1f, .044f, .017f);
    static readonly Color Coal = new(1f, .166f, .027f);

    internal static Color Contact(int hero, Color original, bool core) => hero switch
    {
        2 => Clockwork(original, core),
        5 => Greatsword(original, core),
        _ => original
    };

    internal static Color Clockwork(Color original, bool core) =>
        Dye(original, core ? Ice : Cyan, core);

    internal static Color Greatsword(Color original, bool core) =>
        Dye(original, core ? Coal : Crimson, core);

    internal static Color Trail(Color c) => Greatsword(c, c.g > c.r * .45f);

    static Color Dye(Color c, Color tint, bool core)
    {
        float energy = c.maxColorComponent;
        if (energy < .004f) return c;
        float white = Mathf.Min(c.r, Mathf.Min(c.g, c.b)) / energy;
        float blend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.32f, 1f, white));
        Color result = Color.Lerp(tint, Color.white, blend * (core ? .68f : .39f)) * energy;
        result.a = c.a;
        return result;
    }
}
