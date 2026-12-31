using System;
using System.Collections;
using UnityEngine;

public interface ICielPattern
{
    Transform CombatTarget { get; set; }
    event Action CombatImpact;
    bool IsReady { get; }
    bool IsPlaying { get; }
    void BeginForecast();
    void Strike();
    void CancelAttack();
}

[DefaultExecutionOrder(100), DisallowMultipleComponent]
public sealed class CielCombatBridge : MonoBehaviour
{
    public enum Pattern { FirstStitch, NeedleRain, VerticalStitch, FinalCut }
    [Min(.1f)] public float stopDistance = 1.35f;
    [Min(0)] public float holdSeconds = .26f;
    public bool IsBusy => active != null;
    ICielPattern active;
    Action present;
    Vector3 home, travel;
    int ticket;

    ICielPattern FindPattern(Pattern id)
    {
        switch (id)
        {
            case Pattern.FirstStitch: return GetComponent<CielFirstStitch>();
            case Pattern.NeedleRain: return GetComponent<CielNeedleRain>();
            case Pattern.VerticalStitch: return GetComponent<CielVerticalStitch>();
            case Pattern.FinalCut: return GetComponent<CielFinalCut>();
            default: return null;
        }
    }

    // Pass a world-space chest marker. Only the battle system owns damage.
    public IEnumerator PlayAttack(Pattern id, Transform chest, Action onContact)
    {
        var p = FindPattern(id);
        if (IsBusy || !isActiveAndEnabled || !chest || !(p is MonoBehaviour component)
            || !component || !component.isActiveAndEnabled) yield break;
        foreach (var other in GetComponents<MonoBehaviour>())
            if (other is ICielPattern pattern && pattern.IsPlaying) yield break;
        int key = ++ticket;
        home = transform.position;
        Vector3 delta = Vector3.ProjectOnPlane(chest.position-home,Vector3.up);
        travel = delta.normalized * Mathf.Max(0,delta.magnitude-stopDistance);
        active = p;
        present = onContact;
        p.CombatTarget = chest;
        p.CombatImpact += Contact;
        float deadline = Time.time+15;
        try
        {
            p.BeginForecast();
            while (key==ticket && p.IsPlaying && !p.IsReady && Time.time<deadline) yield return null;
            if (key!=ticket || !p.IsReady) yield break;
            float until = Time.time+holdSeconds;
            while (key==ticket && p.IsReady && Time.time<until && Time.time<deadline) yield return null;
            if (key!=ticket || !p.IsReady || !chest) yield break;
            p.Strike();
            while (key==ticket && p.IsPlaying && Time.time<deadline) yield return null;
        }
        finally { if (key==ticket) Cancel(); }
    }

    void Contact()
    {
        var callback = present;
        present = null;
        callback?.Invoke();
    }

    void LateUpdate()
    {
        if (!IsBusy) return;
        if (!active.CombatTarget) { Cancel(); return; }
        if (active is CielFinalCut cut)
        {
            float t = cut.DashTime;
            float advance = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.46f,t));
            float retreat = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.66f,.98f,t));
            transform.position = home + travel*(advance-retreat);
        }
    }

    public void Cancel()
    {
        if (!IsBusy) return;
        ++ticket;
        var p = active;
        active = null;
        present = null;
        p.CombatImpact -= Contact;
        p.CombatTarget = null;
        if (p is CielFinalCut) transform.position = home;
        if (p is MonoBehaviour component && component && p.IsPlaying) p.CancelAttack();
    }

    void OnDisable() => Cancel();
}
