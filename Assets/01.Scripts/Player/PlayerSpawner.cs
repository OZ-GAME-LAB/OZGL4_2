using GameLab.UI;
using OZGL4.Monsters;
using UnityEngine;

[DefaultExecutionOrder(-1000)]
public class PlayerSpawner : MonoBehaviour
{
    [Tooltip("플레이어 프리팹")]
    [SerializeField] private PlayerStatus _playerPrefab;
    [Tooltip("생성 위치이자 부모")]
    [SerializeField] private Transform _spawnPoint;

    public PlayerStatus Player { get; private set; }

    private void Awake()
    {
        if (_playerPrefab == null)
        {
            Debug.LogError("PlayerSpawner 에 플레이어 프리팹을 넣어 주세요.", this);
            return;
        }

        WarnScenePlayer();

        Transform parent = _spawnPoint != null ? _spawnPoint : transform;
        Player = Instantiate(_playerPrefab, parent.position, parent.rotation, parent);
        Player.name = _playerPrefab.name;

        InitPlayerUsers(Player);
    }

    private void InitPlayerUsers(PlayerStatus player)
    {
        Transform head = null;

        if (player.TryGetComponent(out PlayerBattlePresenter presenter))
        {
            head = presenter.HeadPoint;
        }

        foreach (BattleDemo battleDemo in FindAll<BattleDemo>())
        {
            battleDemo.InitPlayer(player);
        }

        foreach (BattleHudBridge hudBridge in FindAll<BattleHudBridge>())
        {
            hudBridge.InitPlayer(player, head);
        }

        foreach (GameFlow gameFlow in FindAll<GameFlow>())
        {
            gameFlow.InitPlayer(player);
        }

        foreach (Dungeon.RunFlow runFlow in FindAll<Dungeon.RunFlow>())
        {
            runFlow.InitPlayer(player);
        }

        foreach (MapPanel mapPanel in FindAll<MapPanel>())
        {
            mapPanel.InitPlayer(player);
        }

        foreach (BattlePanel battlePanel in FindAll<BattlePanel>())
        {
            battlePanel.InitPlayer(player);
        }

        foreach (RunSession runSession in FindAll<RunSession>())
        {
            runSession.player = player;
        }

        PlayerBag bag = player.GetComponentInChildren<PlayerBag>(true);
        PlayerLevel level = player.GetComponentInChildren<PlayerLevel>(true);

        foreach (UiShowcase showcase in FindAll<UiShowcase>())
        {
            if (bag != null)
            {
                showcase.testBag = bag;
            }

            if (level != null)
            {
                showcase.testLevel = level;
            }
        }

        if (bag == null || level == null)
        {
            Debug.LogWarning("플레이어 프리팹에 PlayerBag 또는 PlayerLevel 이 없습니다. 가방 화면과 RunSession 이 동작하지 않습니다.", player);
        }

        foreach (ChaTierView tierView in FindAll<ChaTierView>())
        {
            tierView.player = player.transform;
        }
    }

    private void WarnScenePlayer()
    {
        PlayerStatus[] scenePlayerArray = FindAll<PlayerStatus>();

        if (scenePlayerArray.Length > 0)
        {
            Debug.LogWarning("씬에 플레이어(" + scenePlayerArray[0].name + ")가 이미 있습니다. PlayerSpawner 를 쓰면 씬의 플레이어는 지워 주세요.", scenePlayerArray[0]);
        }
    }

    private static T[] FindAll<T>() where T : Object
    {
        return FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
    }
}
