using System.Linq;
using UnityEngine;

internal readonly struct PlayerModelVisibility
{
    readonly Renderer[] renderers;
    readonly MagicaCloth2.MagicaCloth[] cloth;

    // 새 모델을 만들기 전에 기존 상태를 기록하고, 재사용할 모델은 대상에서 뺀다.
    internal PlayerModelVisibility(PlayerStatus player, Component selected)
    {
        renderers = player.GetComponentsInChildren<Renderer>(true).Where(r =>
            (r is SkinnedMeshRenderer || r is MeshRenderer) && !r.forceRenderingOff &&
            (!selected || !r.transform.IsChildOf(selected.transform)) &&
            !r.GetComponentInParent<ParticleSystem>(true)).ToArray();
        cloth = player.GetComponentsInChildren<MagicaCloth2.MagicaCloth>(true)
            .Where(c => c.enabled && (!selected || !c.transform.IsChildOf(selected.transform))).ToArray();
    }

    internal void Hide()
    {
        foreach (var c in cloth) c.enabled = false;
        foreach (var r in renderers) r.forceRenderingOff = true;
    }

    internal void Restore()
    {
        foreach (var r in renderers) if (r) r.forceRenderingOff = false;
        foreach (var c in cloth) if (c) c.enabled = true;
    }
}
