using UnityEngine;
using System;

public class PlayerStatus : MonoBehaviour, IDamageable
{
    [SerializeField] private int _maxHp = 100;
    [SerializeField] private int _maxMp = 3;

    public event Action<int, int> HpChanged;
    public event Action<int, int> MpChanged;
    public event Action Died;

    private int _currentHp;
    private int _currentMp;

    public int CurrentHp
    {
        get { return _currentHp; }
    }

    public int CurrentMp
    {
        get { return _currentMp; }
    }

    public bool IsDead
    {
        get { return _currentHp <= 0; }
    }

    private void Awake()
    {
        _currentHp = _maxHp;
        _currentMp = _maxMp;
    }

    private void Start()
    {
        OnHpChanged();
        OnMpChanged();
    }

    public void TakeDamage(int amount)
    {
        if (IsDead || amount <= 0)
        {
            return;
        }

        _currentHp = Mathf.Max(_currentHp - amount, 0);
        OnHpChanged();

        if (IsDead)
        {
            OnDied();
        }
    }

    public void Heal (int amount)
    {
        if (IsDead || amount <= 0)
        {
            return;
        }

        _currentHp = Mathf.Min(_currentHp + amount, _maxHp);
        OnHpChanged();
    }

    public bool CanUseMp(int amount)
    {
        return _currentMp >= amount;
    }

    public void UseMp(int amount)
    {
        if (amount <= 0 || !CanUseMp(amount))
        {
            return;
        }

        _currentMp -= amount;
        OnMpChanged();
    }

    public void RefillMp()
    {
        _currentMp = _maxMp;
        OnMpChanged();
    }

    public void RestoreMp(int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        _currentMp = Mathf.Min(_currentMp + amount, _maxMp);
        OnMpChanged();
    }

    private void OnHpChanged()
    {
        if (HpChanged != null)
        {
            HpChanged.Invoke(_currentHp, _maxHp);
        }
    }

    private void OnMpChanged()
    {
        if (MpChanged != null)
        {
            MpChanged.Invoke(_currentMp, _maxMp);
        }
    }

    private void OnDied()
    {
        if (Died != null)
        {
            Died.Invoke();
        }
    }
}
