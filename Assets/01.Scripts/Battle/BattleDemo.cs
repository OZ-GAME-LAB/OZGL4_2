using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class BattleDemo : MonoBehaviour
{
    [SerializeField] private PlayerStatus _playerStatus;
    [SerializeField, Min(1)] private int enemyHP = 40, attack = 5;
    [SerializeField, Min(0)] private int blockAmount = 5, enemyAttack = 16;
    [SerializeField] private OverheadHealthBar playerBar, enemyBar;
    [SerializeField] private Button attackButton, blockButton, turnEndButton, restartButton;
    [SerializeField] private TMP_Text restartText;
    [SerializeField] private UnityEvent won, lost;
    [Tooltip("전투 시작 시 스폰 지점에 몬스터를 생성할 스포너 (선택)")]
    [SerializeField] private MonsterSpawner monsterSpawner;

    public TurnBattle Battle { get; private set; }
    private int maxMana;

    private void Awake()
    {
        if (!_playerStatus)
        {
            Debug.LogError("Assign Player Status on BattleDemo.", this);
            attackButton.interactable = turnEndButton.interactable = false;
            if (blockButton) blockButton.interactable = false;
            enabled = false;
            return;
        }

        _playerStatus.HpChanged += playerBar.SetHealth;
        _playerStatus.MpChanged += OnManaChanged;
        _playerStatus.BlockChanged += OnBlockChanged;
        _playerStatus.Died += Refresh;
    }

    private void OnDestroy()
    {
        if (!_playerStatus) return;
        _playerStatus.HpChanged -= playerBar.SetHealth;
        _playerStatus.MpChanged -= OnManaChanged;
        _playerStatus.BlockChanged -= OnBlockChanged;
        _playerStatus.Died -= Refresh;
    }

    private void Start()
    {
        Begin();
    }

    public void Begin()
    {
        // 스포너가 연결되어 있으면 스폰 지점에 몬스터를 새로 생성하고 그 몬스터들과 싸운다.
        // MonsterUnit 이 있는 몬스터가 하나도 없으면 Inspector 의 enemyHP 로 된 가상의 적과 싸운다.
        var units = monsterSpawner ? SpawnUnits() : null;
        Battle = units != null && units.Count > 0
            ? new TurnBattle(_playerStatus, units, attack, blockAmount)
            : new TurnBattle(_playerStatus, enemyHP, attack, blockAmount, enemyAttack);
        Refresh();
    }

    // 스포너로 몬스터를 생성하고 전투에 쓸 MonsterUnit 목록을 돌려준다.
    private System.Collections.Generic.List<OZGL4.Monsters.MonsterUnit> SpawnUnits()
    {
        monsterSpawner.Spawn();
        return monsterSpawner.GetUnits();
    }

    public void Attack()
    {
        Battle?.Attack();
        Refresh();
    }

    public void Defend()
    {
        Battle?.Defend();
    }

    public void EndTurn()
    {
        Battle?.EndTurn();
        Refresh();
    }

    private void OnManaChanged(int current, int max)
    {
        maxMana = max;
        Refresh();
    }

    private void OnBlockChanged(int block)
    {
        Refresh();
    }

    private void Refresh()
    {
        if (Battle == null) return;

        // 생성된 몬스터 머리 위 체력바를 현재 HP로 갱신한다.
        if (monsterSpawner) monsterSpawner.RefreshHealthBars();

        attackButton.interactable = Battle.CanAct;
        if (blockButton) blockButton.interactable = Battle.CanAct;
        playerBar.SetStatus($"MP {_playerStatus.CurrentMp}/{maxMana}   Block {_playerStatus.CurrentBlock}");
        turnEndButton.interactable = !Battle.Finished;
        // 씬에 공용 적 체력바가 연결되어 있을 때만 전투 전체 HP를 보여 준다.
        if (enemyBar)
        {
            enemyBar.SetHealth(Battle.EnemyHP, Battle.EnemyMaxHP);
            enemyBar.SetStatus(Battle.Finished ? "Battle over" : $"Next: Attack  {Battle.PendingDamage}");
        }
        restartButton.gameObject.SetActive(Battle.Finished);
        if (Battle.Finished)
            restartText.text = _playerStatus.IsDead ? "Defeat / Title" : "Victory / Continue";
    }

    public void Finish()
    {
        if (_playerStatus.IsDead) lost.Invoke();
        else won.Invoke();
    }

    public void Restart()
    {
        var scene = gameObject.scene;
#if UNITY_EDITOR
        if (scene.buildIndex < 0)
        {
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                scene.path, new LoadSceneParameters(LoadSceneMode.Single));
            return;
        }
#endif
        SceneManager.LoadScene(scene.buildIndex);
    }
}
