using UnityEngine;

public sealed class GameFlow : MonoBehaviour
{
    [SerializeField] private GameObject titleCanvas, mapCanvas;
    [SerializeField] private GameObject[] battleObjects;
    [SerializeField] private BattleDemo battle;
    [SerializeField] private PlayerStatus player;

    private void Start()
    {
        ShowTitle();
    }

    public void NewGame()
    {
        player.ResetStatus();
        ShowMap();
    }

    public void ShowTitle()
    {
        Show(title: true, map: false, inBattle: false);
    }

    public void ShowMap()
    {
        Show(title: false, map: true, inBattle: false);
    }

    public void ShowBattle()
    {
        Show(title: false, map: false, inBattle: true);
        battle.Begin();
    }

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
