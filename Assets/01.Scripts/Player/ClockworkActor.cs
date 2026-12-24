using UnityEngine;

[RequireComponent(typeof(Animator))]
public sealed class ClockworkActor : MonoBehaviour
{
    public static ClockworkActor Model => Resources.Load<ClockworkActor>("Clockwork02");

    PlayerAnimation host;
    Animator actor;
    PlayerModelVisibility visibility;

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
        var previous = new PlayerModelVisibility(player, current);

        if (!current)
        {
            current = Instantiate(model, player.transform, false);
            current.transform.localScale = model.transform.localScale / player.transform.lossyScale.x;
        }
        current.host = player.GetComponent<PlayerAnimation>();
        current.actor = current.GetComponent<Animator>();
        current.visibility = previous;
        previous.Hide();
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
        visibility.Restore();
    }

    public void OnAttackImpacted() => host?.OnAttackImpacted();
    public void OnAttackFinished() => host?.OnAttackFinished();
    public void OnBattleStartFinished() => host?.OnBattleStartFinished();
}
