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
        Battle = new TurnBattle(_playerStatus, enemyHP, attack, blockAmount, enemyAttack);
        Refresh();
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

        attackButton.interactable = Battle.CanAct;
        if (blockButton) blockButton.interactable = Battle.CanAct;
        playerBar.SetStatus($"MP {_playerStatus.CurrentMp}/{maxMana}   Block {_playerStatus.CurrentBlock}");
        turnEndButton.interactable = !Battle.Finished;
        enemyBar.SetHealth(Battle.EnemyHP, enemyHP);
        enemyBar.SetStatus(Battle.Finished ? "Battle over" : $"Next: Attack  {Battle.PendingDamage}");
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
