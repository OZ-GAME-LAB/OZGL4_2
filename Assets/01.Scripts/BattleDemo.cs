using UnityEngine;

public sealed class BattleDemo : MonoBehaviour
{
    [SerializeField, Min(1)] int playerHP = 30, enemyHP = 40, maxMana = 3, attack = 5;
    [SerializeField, Min(0)] int guard = 8, enemyAttack = 16;
    [SerializeField] bool showTestPanel = true;

    public TurnBattle Battle { get; private set; }
    void Awake() => Restart();
    public void Restart() => Battle = new TurnBattle(playerHP, enemyHP, maxMana, attack, guard, enemyAttack);
    public void Attack() => Battle.Attack();
    public void Defend() => Battle.Defend();

    // 팀 UI 연결 후 Inspector에서 테스트 패널을 끌 수 있다.
    void OnGUI()
    {
        if (!showTestPanel) return;
        var old = GUI.matrix;
        float scale = Mathf.Min(Screen.width / 480f, Screen.height / 320f);
        GUI.matrix = Matrix4x4.TRS(new Vector3(Screen.width / 2f, Screen.height / 2f, 0),
            Quaternion.identity, Vector3.one * scale);
        GUILayout.BeginArea(new Rect(-215, -130, 430, 260), GUI.skin.box);
        GUILayout.Label(Battle.Finished ? (Battle.EnemyHP == 0 ? "VICTORY" : "DEFEAT") : $"ROUND  {Battle.Round}",
            new GUIStyle(GUI.skin.label) { fontSize = 23, alignment = TextAnchor.MiddleCenter });
        GUILayout.Label($"Enemy    HP {Battle.EnemyHP}/{enemyHP}     Next attack  {enemyAttack}");
        GUILayout.Label($"Player    HP {Battle.PlayerHP}/{playerHP}     Mana  {Battle.Mana}/{maxMana}     Guard  {Battle.Shield}");
        GUILayout.Space(8);
        GUILayout.Label(Battle.Message);
        GUILayout.Label("Each action costs 1 mana. At zero, the enemy attacks.");
        GUILayout.BeginHorizontal();
        GUI.enabled = !Battle.Finished;
        if (GUILayout.Button($"Attack  {attack}", GUILayout.Height(42))) Attack();
        if (GUILayout.Button($"Defend  +{guard}", GUILayout.Height(42))) Defend();
        GUI.enabled = true;
        GUILayout.EndHorizontal();
        if (GUILayout.Button("Restart", GUILayout.Height(28))) Restart();
        GUILayout.EndArea();
        GUI.matrix = old;
    }
}