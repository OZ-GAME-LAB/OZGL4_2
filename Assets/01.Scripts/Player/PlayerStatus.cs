using UnityEngine;
using System;

public class PlayerStatus : MonoBehaviour, IDamageable
{
    [SerializeField] private int _maxHp = 100;
    [SerializeField] private int _maxMp = 3;

    public event Action<int, int> HpChanged; 
    public event Action<int, int> MpChanged;
    public event Action<int> BlockChanged;
    public event Action Died;
    public event Action<int, int> Damaged;

    private int _currentHp;
    private int _currentMp;
    private int _currentBlock;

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

    public int CurrentBlock
    {
        get { return _currentBlock; }
    }

    public int MaxHp
    {
        get { return _maxHp; }
    }

    public int MaxMp
    {
        get { return _maxMp; }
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
        OnBlockChanged();
    }

    public void ResetStatus()
    {
        _currentHp = _maxHp;
        _currentMp = _maxMp;
        _currentBlock = 0;
        OnHpChanged();
        OnMpChanged();
        OnBlockChanged();
    }

    public void TakeDamage(int amount)
    {
        if (IsDead || amount <= 0)
        {
            return;
        }

        int blockedAmount = Mathf.Min(_currentBlock, amount);
        _currentBlock -= blockedAmount;
        int remainingDamage = amount - blockedAmount;

        if (blockedAmount > 0)
        {
            OnBlockChanged();
        }

        OnDamaged(blockedAmount, remainingDamage);

        if (remainingDamage <= 0)
        {
            return;
        }

        _currentHp = Mathf.Max(_currentHp - remainingDamage, 0);
        OnHpChanged();

        if (IsDead)
        {
            OnDied();
        }
    }

    public void Heal(int amount)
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

    public void AddBlock(int amount)
    {
        if (IsDead || amount <= 0)
        {
            return;
        }

        _currentBlock += amount;
        OnBlockChanged();
    }

    public void ResetBlock()
    {
        _currentBlock = 0;
        OnBlockChanged();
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

    private void OnBlockChanged()
    {
        if (BlockChanged != null)
        {
            BlockChanged.Invoke(_currentBlock);
        }
    }

    private void OnDamaged(int blockedAmount, int hpDamage)
    {
        if (Damaged != null)
        {
            Damaged.Invoke(blockedAmount, hpDamage);
        }
    }
}
