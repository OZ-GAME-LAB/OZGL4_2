using UnityEngine;
using System;
using UnityEngine.Serialization;

public class PlayerStatus : MonoBehaviour, IDamageable
{
    [SerializeField] private int _maxHp = 100;

    [Header("MP")]
    [Tooltip("새 게임을 시작할 때 최대 MP")]
    [FormerlySerializedAs("_maxMp")]
    [SerializeField, Min(1)] private int _startMaxMp = 3;
    [Tooltip("업그레이드로 올릴 수 있는 최대 MP 의 한계")]
    [SerializeField, Min(1)] private int _maxMpLimit = 10;

    public event Action<int, int> HpChanged; 
    public event Action<int, int> MpChanged;
    public event Action<int> BlockChanged;
    public event Action Died;
    public event Action<int, int> Damaged;
    public event Action StatusReset;

    private int _currentHp;
    private int _currentMp;
    private int _currentMaxMp;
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
        get { return _currentMaxMp; }
    }

    public int MaxMpLimit
    {
        get { return _maxMpLimit; }
    }

    public bool CanIncreaseMaxMp
    {
        get { return _currentMaxMp < _maxMpLimit; }
    }

    private void Awake()
    {
        _currentHp = _maxHp;
        _currentMaxMp = _startMaxMp;
        _currentMp = _currentMaxMp;
    }

    private void Start()
    {
        OnHpChanged();
        OnMpChanged();
        OnBlockChanged();
    }

    private void OnValidate()
    {
        if (_maxMpLimit < _startMaxMp)
        {
            _maxMpLimit = _startMaxMp;
        }
    }

    public void ResetStatus()
    {
        _currentHp = _maxHp;
        // 12/20 전찬우 · 이전 판 최대 마나가 남지 않도록 최대치부터 초기화 · AI 검토 시 사용자에게 공유
        // _currentMp = _startMaxMp;
        _currentMaxMp = _startMaxMp;
        _currentMp = _currentMaxMp;
        _currentBlock = 0;
        OnHpChanged();
        OnMpChanged();
        OnBlockChanged();
        OnStatusReset();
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
        _currentMp = _currentMaxMp;
        OnMpChanged();
    }

    public void RestoreMp(int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        _currentMp = Mathf.Min(_currentMp + amount, _currentMaxMp);
        OnMpChanged();
    }

    public int IncreaseMaxMp(int amount)
    {
        if (amount <= 0 || !CanIncreaseMaxMp)
        {
            return 0;
        }

        int before = _currentMaxMp;
        _currentMaxMp = Mathf.Min(_currentMaxMp + amount, _maxMpLimit);
        OnMpChanged();
        return _currentMaxMp - before;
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
            MpChanged.Invoke(_currentMp, _currentMaxMp);
        }
    }

    private void OnStatusReset()
    {
        if (StatusReset != null)
        {
            StatusReset.Invoke();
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
