using UnityEngine;

public sealed class GameFlow : MonoBehaviour
{
    [SerializeField] private GameObject titleCanvas, mapCanvas;
    [SerializeField] private GameObject[] battleObjects;
    [SerializeField] private BattleDemo battle;
    [SerializeField] private PlayerStatus player;

    // 12/18 신영준 추가 · 플레이어를 실행 중에 생성하므로 생성하는 쪽(PlayerSpawner)이 Awake 전에 넘김
    public void InitPlayer(PlayerStatus playerStatus)
    {
        player = playerStatus;
    }

    private void Start()
    {
        ShowTitle();
    }

    public void NewGame() => NewGame(showMap: true);

    internal void NewGame(bool showMap)
    {
        player.ResetStatus();
        Show(title: false, map: showMap, inBattle: false);
    }

    public void ShowTitle()
    {
        Show(title: true, map: false, inBattle: false);
    }

    public void ShowMap()
    {
        Show(title: false, map: true, inBattle: false);
    }

    // 칸 정보 없이 전투 화면을 켠다. (버튼 등에서 바로 전투를 열 때)
    public void ShowBattle()
    {
        Show(title: false, map: false, inBattle: true);
        battle.Begin();
    }

    // 지도 칸 정보로 전투 화면을 켠다. 칸의 층·종류에 맞는 몬스터가 나온다.
    public void ShowBattle(Dungeon.MapNode node) => ShowBattle(node, 1f);

    internal void ShowBattle(Dungeon.MapNode node, float goldMultiplier)
    {
        Show(title: false, map: false, inBattle: true);
        battle.Begin(node, goldMultiplier);
    }

    // 12/22 전찬우 · 첫 무리 생성은 ArenaRun이 담당하므로 여기서는 무대만 전환. AI 검토 시 사용자에게 공유
    public void ShowArenaStage() => Show(title: false, map: false, inBattle: true);

    public void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void Show(bool title, bool map, bool inBattle)
    {
        titleCanvas.SetActive(title);
        mapCanvas.SetActive(map);
        foreach (var target in battleObjects)
            target.SetActive(inBattle);
    }
}
