using System.Linq;
using UnityEngine;

[RequireComponent(typeof(Animator))]
public sealed class ClockworkActor : MonoBehaviour
{
    public static ClockworkActor Model => Resources.Load<ClockworkActor>("Clockwork02");

    PlayerAnimation host;
    Animator actor;
    Renderer[] hidden;
    Behaviour[] paused;

    internal static void Select(PlayerStatus player, ClockworkActor model)
    {
        if (!player) return;
        var current = player.GetComponentInChildren<ClockworkActor>(true);
        if (!model)
        {
            if (current && current.gameObject.activeSelf) current.Restore();
            return;
        }
        if (current && current.gameObject.activeSelf) return;

        var original = player.GetComponent<Animator>();
        var visible = player.GetComponentsInChildren<Renderer>(true).Where(r =>
            (r is SkinnedMeshRenderer || r is MeshRenderer) && !r.forceRenderingOff &&
            (!current || !r.transform.IsChildOf(current.transform)) &&
            !r.GetComponentInParent<ParticleSystem>(true)).ToArray();
        var cloth = player.GetComponentsInChildren<MagicaCloth2.MagicaCloth>(true)
            .Where(c => c.enabled && (!current || !c.transform.IsChildOf(current.transform))).ToArray();

        if (!current)
        {
            current = Instantiate(model, player.transform, false);
            current.transform.localScale = model.transform.localScale / player.transform.lossyScale.x;
        }
        current.host = player.GetComponent<PlayerAnimation>();
        current.actor = current.GetComponent<Animator>();
        current.hidden = visible;
        current.paused = cloth;
        foreach (var c in cloth) c.enabled = false;
        foreach (var r in visible) r.forceRenderingOff = true;
        original.enabled = false;
        current.gameObject.SetActive(true);
        current.host.SetVisualAnimator(current.actor);
    }

    void Restore()
    {
        gameObject.SetActive(false);
        var original = host.GetComponent<Animator>();
        original.enabled = true;
        host.SetVisualAnimator(original);
        foreach (var r in hidden) if (r) r.forceRenderingOff = false;
        foreach (var c in paused) if (c) c.enabled = true;
    }

    public void OnAttackImpacted() => host?.OnAttackImpacted();
    public void OnAttackFinished() => host?.OnAttackFinished();
    public void OnBattleStartFinished() => host?.OnBattleStartFinished();
}
