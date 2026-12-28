using static GameLab.UI.Details.Inlay;

namespace GameLab.UI.Details
{
    public sealed partial class UiDetails
    {
        void FitRetirement()
        {
            WhenCreated(() => showcase.RetirePrompt, window =>
            {
                var thread = window.KeptThread;
                var metal = Accent(thread.transform, "Spool reflection", 42, 42, (m, t) =>
                {
                    float v = Part(t, .18f, .94f);
                    if (v <= 0 || v >= 1) return;
                    float y = 12 - 23 * Ease(v);
                    m.Glint(-7, y, 9, Rise(v) * .8f, Honey);
                    m.Spark(-10, y, 3.7f, Rise(v) * .84f);
                });
                Listen(thread, first => { if (first) metal.Play(.69f); });
            });
        }
    }
}
