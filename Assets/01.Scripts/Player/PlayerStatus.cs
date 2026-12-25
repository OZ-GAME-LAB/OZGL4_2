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
    internal event Action<int> Healed;
    public event Action StatusReset;

    private int _currentHp;
    // 새 게임을 시작할 때 되돌아갈 기본 최대 체력
    private int _startMaxHp;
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
        _startMaxHp = _maxHp;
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
        // 지난 판에 늘어난 최대 체력을 기본값으로 되돌린다
        if (_startMaxHp > 0)
        {
            _maxHp = _startMaxHp;
        }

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

    // 저장된 판을 이어 할 때 체력과 마나를 저장된 값으로 맞춘다. 피격이나 회복으로 취급하지 않는다
    internal void RestoreRun(int hp, int maxHp, int mp, int maxMp)
    {
        _maxHp = maxHp;
        _currentHp = hp;
        _currentMaxMp = maxMp;
        _currentMp = mp;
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

        int before = _currentHp;
        _currentHp = Mathf.Min(_currentHp + amount, _maxHp);
        if (_currentHp > before) Healed?.Invoke(_currentHp - before);
        OnHpChanged();
    }

    // 이번 판의 최대 체력을 늘리고 늘어난 만큼 체력도 채운다. 실제로 늘어난 양을 돌려준다
    public int IncreaseMaxHp(int amount)
    {
        if (IsDead || amount <= 0)
        {
            return 0;
        }

        _maxHp += amount;
        _currentHp += amount;
        OnHpChanged();
        return amount;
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
