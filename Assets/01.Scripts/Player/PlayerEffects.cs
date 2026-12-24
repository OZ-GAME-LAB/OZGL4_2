using UnityEngine;
using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

public class PlayerEffects : MonoBehaviour
{
    private class RunningEffect
    {
        public GameObject Instance;
        public CancellationTokenSource HideSource;
    }

    [SerializeField] private PlayerStatus _playerStatus;
    [SerializeField] private Transform _defaultAnchor;
    [SerializeField] private List<PlayerEffectSlot> _effectSlotList = new List<PlayerEffectSlot>();
    [SerializeField] private List<PlayerStatusEffectSlot> _statusEffectSlotList = new List<PlayerStatusEffectSlot>();
    [SerializeField] private GameObject _defaultBuffLoopPrefab;
    [SerializeField] private GameObject _defaultDebuffLoopPrefab;
    [SerializeField] private bool _isLoggingEmptySlot = true;

    private readonly Dictionary<PlayerEffectType, RunningEffect> _runningEffectDictionary = new Dictionary<PlayerEffectType, RunningEffect>();
    private readonly Dictionary<string, GameObject> _statusEffectDictionary = new Dictionary<string, GameObject>();

    private int _previousMp;
    private bool _isStatusReactionEnabled = true;
    private CancellationToken _destroyToken;

    private void Awake()
    {
        if (_playerStatus == null)
        {
            _playerStatus = GetComponent<PlayerStatus>();
        }

        if (_defaultAnchor == null)
        {
            _defaultAnchor = transform;
        }

        _destroyToken = this.GetCancellationTokenOnDestroy();
    }

    private void OnEnable()
    {
        if (_playerStatus == null)
        {
            Debug.LogWarning("PlayerStatus 참조가 비어 있습니다.", this);
            return;
        }

        _playerStatus.Damaged += HandleDamaged;
        _playerStatus.MpChanged += HandleMpChanged;
        _playerStatus.StatusReset += HandleStatusReset;

        _previousMp = _playerStatus.CurrentMp;
    }

    private void OnDisable()
    {
        if (_playerStatus == null)
        {
            return;
        }

        _playerStatus.Damaged -= HandleDamaged;
        _playerStatus.MpChanged -= HandleMpChanged;
        _playerStatus.StatusReset -= HandleStatusReset;
    }

    private void OnDestroy()
    {
        foreach (RunningEffect running in _runningEffectDictionary.Values)
        {
            CancelHide(running);

            if (running.Instance != null)
            {
                Destroy(running.Instance);
            }
        }

        _runningEffectDictionary.Clear();
        _statusEffectDictionary.Clear();
    }

    public void Play(PlayerEffectType type)
    {
        PlayerEffectSlot slot = FindEffectSlot(type);

        if (slot == null || slot.Prefab == null)
        {
            LogEmptySlot(type.ToString());
            return;
        }

        RunningEffect running = GetOrCreateRunning(slot, true);
        Restart(running, slot.Duration);
    }

    public void PlayAt(PlayerEffectType type, Vector3 position)
    {
        PlayerEffectSlot slot = FindEffectSlot(type);

        if (slot == null || slot.Prefab == null)
        {
            LogEmptySlot(type.ToString());
            return;
        }

        RunningEffect running = GetOrCreateRunning(slot, false);
        running.Instance.transform.position = position;
        Restart(running, slot.Duration);
    }

    public void PlayItemUse()
    {
        Play(PlayerEffectType.ItemUse);
    }

    public void ShowStatusEffect(string statusId, bool isBuff)
    {
        if (string.IsNullOrEmpty(statusId))
        {
            return;
        }

        Play(isBuff ? PlayerEffectType.BuffApplied : PlayerEffectType.DebuffApplied);

        if (_statusEffectDictionary.TryGetValue(statusId, out GameObject existing) && existing != null)
        {
            existing.SetActive(true);
            return;
        }

        PlayerStatusEffectSlot slot = FindStatusEffectSlot(statusId);
        GameObject loopPrefab = FindLoopPrefab(slot, isBuff);

        if (loopPrefab == null)
        {
            LogEmptySlot("상태 효과 " + statusId);
            return;
        }

        Transform parent = (slot != null && slot.Anchor != null) ? slot.Anchor : _defaultAnchor;
        GameObject instance = Instantiate(loopPrefab, parent);
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;
        _statusEffectDictionary[statusId] = instance;
    }

    public void HideStatusEffect(string statusId)
    {
        if (string.IsNullOrEmpty(statusId))
        {
            return;
        }

        if (_statusEffectDictionary.TryGetValue(statusId, out GameObject instance) && instance != null)
        {
            instance.SetActive(false);
        }
    }

    public void HideAllStatusEffects()
    {
        foreach (GameObject instance in _statusEffectDictionary.Values)
        {
            if (instance != null)
            {
                instance.SetActive(false);
            }
        }
    }

    public void SetStatusReactionEnabled(bool isEnabled)
    {
        _isStatusReactionEnabled = isEnabled;
    }

    private void HandleDamaged(int blockedAmount, int hpDamage)
    {
        if (_isStatusReactionEnabled == false)
        {
            return;
        }

        PlayHit(blockedAmount, hpDamage);
    }

    public void PlayHit(int blockedAmount, int hpDamage) => PlayHit(blockedAmount, hpDamage, false);

    // 전투에서 접촉광을 그릴 때도 전용 보호막과 파손 동작은 유지한다.
    internal void PlayHit(int blockedAmount, int hpDamage, bool hasContact)
    {
        if (blockedAmount > 0)
        {
            var lucia = GetComponentInChildren<LuciaMagic>();
            if (!lucia || !lucia.TryPlayBarrier(hpDamage > 0))
            {
                var spellblade = GetComponentInChildren<SpellbladeEffects>();
                if ((!spellblade || !spellblade.TryPlayBarrier(hpDamage > 0)) && !hasContact)
                    Play(PlayerEffectType.GuardHit);
            }
        }

        if (hpDamage > 0 && !hasContact)
        {
            Play(PlayerEffectType.Damaged);
        }
    }

    private void HandleStatusReset()
    {
        HideAllStatusEffects();
        _previousMp = _playerStatus.CurrentMp;
    }

    private void HandleMpChanged(int currentMp, int maxMp)
    {
        if (currentMp < _previousMp)
        {
            Play(PlayerEffectType.ManaUsed);
        }

        _previousMp = currentMp;
    }

    private RunningEffect GetOrCreateRunning(PlayerEffectSlot slot, bool isAttachedToPlayer)
    {
        if (_runningEffectDictionary.TryGetValue(slot.Type, out RunningEffect running) && running.Instance != null)
        {
            return running;
        }

        GameObject instance;

        if (isAttachedToPlayer)
        {
            Transform parent = slot.Anchor != null ? slot.Anchor : _defaultAnchor;
            instance = Instantiate(slot.Prefab, parent);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
        }
        else
        {
            instance = Instantiate(slot.Prefab);
        }

        instance.SetActive(false);
        if (instance.TryGetComponent<GameLab.UI.PlayerResponse>(out var response))
            response.Bind(slot.Type, transform);

        running = new RunningEffect();
        running.Instance = instance;
        _runningEffectDictionary[slot.Type] = running;
        return running;
    }

    private void Restart(RunningEffect running, float duration)
    {
        CancelHide(running);

        running.Instance.SetActive(false);
        running.Instance.SetActive(true);

        if (duration <= 0f)
        {
            return;
        }

        running.HideSource = CancellationTokenSource.CreateLinkedTokenSource(_destroyToken);
        HideAfterAsync(running.Instance, duration, running.HideSource.Token).Forget();
    }

    private void CancelHide(RunningEffect running)
    {
        if (running.HideSource == null)
        {
            return;
        }

        running.HideSource.Cancel();
        running.HideSource.Dispose();
        running.HideSource = null;
    }

    private async UniTaskVoid HideAfterAsync(GameObject instance, float duration, CancellationToken cancellationToken)
    {
        bool isCanceled = await UniTask.Delay(TimeSpan.FromSeconds(duration), cancellationToken: cancellationToken).SuppressCancellationThrow();

        if (isCanceled || instance == null)
        {
            return;
        }

        instance.SetActive(false);
    }

    private PlayerEffectSlot FindEffectSlot(PlayerEffectType type)
    {
        for (int i = 0; i < _effectSlotList.Count; i++)
        {
            if (_effectSlotList[i] != null && _effectSlotList[i].Type == type)
            {
                return _effectSlotList[i];
            }
        }

        return null;
    }

    private PlayerStatusEffectSlot FindStatusEffectSlot(string statusId)
    {
        for (int i = 0; i < _statusEffectSlotList.Count; i++)
        {
            if (_statusEffectSlotList[i] != null && _statusEffectSlotList[i].StatusId == statusId)
            {
                return _statusEffectSlotList[i];
            }
        }

        return null;
    }

    private GameObject FindLoopPrefab(PlayerStatusEffectSlot slot, bool isBuff)
    {
        if (slot != null && slot.LoopPrefab != null)
        {
            return slot.LoopPrefab;
        }

        return isBuff ? _defaultBuffLoopPrefab : _defaultDebuffLoopPrefab;
    }

    private void LogEmptySlot(string effectName)
    {
        if (_isLoggingEmptySlot == false)
        {
            return;
        }

        Debug.Log("[PlayerEffects] " + effectName + " 이펙트가 비어 있어 건너뜁니다.", this);
    }
}
