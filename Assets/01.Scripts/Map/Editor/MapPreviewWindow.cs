using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Dungeon.EditorTools
{
    // 2026-12-21 한승범 | 추가: 맵 미리보기 + 규칙 검사 창 (Tools > Map > 맵 미리보기)
    /// <summary>
    /// 플레이하지 않고 지도를 만들어 본다.
    /// - 시드·규칙을 바꾸면 바로 다시 그린다
    /// - 규칙 위반 칸은 빨간 테두리, 아래에 문제 목록
    /// - "여러 판 검사": 시드 N개를 한 번에 만들어 위반 수·평균 칸 수·칸 종류 비율·갈림길 비율을 보여 준다
    /// </summary>
    public class MapPreviewWindow : EditorWindow
    {
        [SerializeField] private MapRules rules = new MapRules();
        [SerializeField] private int seed = 1;
        [SerializeField] private int batchCount = 1000;
        [SerializeField] private bool showRules = true;

        private SerializedObject serialized;
        private MapData map;
        private List<string> problems = new List<string>();
        private readonly HashSet<MapNode> badNodes = new HashSet<MapNode>();
        private MapValidator.Stats stats;
        private BatchResult batch;
        private Vector2 scroll;
        private MapNode hovered;

        private class BatchResult
        {
            public int Count, FirstSeed, FailedMaps;
            public double AverageNodes, BranchRate, ElapsedSeconds;
            public float[] TypeRates;
            public readonly List<(int seed, string problem)> Failures = new List<(int, string)>();
        }

        // 칸 그리기 설정
        const float CellWidth = 64f, RowHeight = 40f, NodeSize = 26f, LabelWidth = 44f, Padding = 24f;

        [MenuItem("Tools/Map/맵 미리보기")]
        private static void Open() => GetWindow<MapPreviewWindow>("맵 미리보기");

        [MenuItem("Tools/Map/맵 규칙 검사 (기본 규칙 1000판)")]
        private static void QuickCheck()
        {
            var rules = new MapRules();
            int failed = 0;
            string first = null;
            for (int s = 0; s < 1000; s++)
            {
                var p = MapValidator.Validate(MapGenerator.Generate(s, rules), rules);
                if (p.Count == 0) continue;
                failed++;
                if (first == null) first = $"시드 {s}: {p[0]}";
            }
            if (failed == 0) UnityEngine.Debug.Log("[맵 검사] 기본 규칙 1000판 모두 통과");
            else UnityEngine.Debug.LogError($"[맵 검사] 1000판 중 {failed}판 규칙 위반. 첫 번째 → {first}");
        }

        private void OnEnable()
        {
            serialized = new SerializedObject(this);
            wantsMouseMove = true;
            Generate();
        }

        private void OnGUI()
        {
            serialized.Update();

            DrawToolbar();

            showRules = EditorGUILayout.Foldout(showRules, "규칙 (MapRules)", true);
            if (showRules)
            {
                // MapRules 안의 항목을 하나씩 그린다 (Header·Tooltip·Range 가 인스펙터와 똑같이 보임)
                EditorGUI.indentLevel++;
                var property = serialized.FindProperty("rules");
                var end = property.GetEndProperty();
                if (property.NextVisible(true))
                {
                    while (!SerializedProperty.EqualContents(property, end))
                    {
                        EditorGUILayout.PropertyField(property, true);
                        if (!property.NextVisible(false)) break;
                    }
                }
                EditorGUI.indentLevel--;
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("씬의 MapController 규칙 가져오기")) CopyFromScene();
                    if (GUILayout.Button("기본값으로", GUILayout.Width(90)))
                    {
                        Undo.RecordObject(this, "맵 규칙 기본값");
                        rules = new MapRules();
                        serialized.Update();
                        Generate();
                    }
                }
            }

            if (serialized.ApplyModifiedProperties()) Generate();

            DrawResult();
            DrawBatch();

            EditorGUILayout.Space(4);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            DrawMap();
            EditorGUILayout.EndScrollView();

            if (Event.current.type == EventType.MouseMove) Repaint();
        }

        // ───────────── 위쪽 버튼 ─────────────

        private void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginChangeCheck();
                int newSeed = EditorGUILayout.IntField("시드", seed);
                if (GUILayout.Button("◀", GUILayout.Width(28))) newSeed = seed - 1;
                if (GUILayout.Button("▶", GUILayout.Width(28))) newSeed = seed + 1;
                if (GUILayout.Button("무작위", GUILayout.Width(60))) newSeed = Random.Range(1, int.MaxValue);
                if (EditorGUI.EndChangeCheck() || newSeed != seed)
                {
                    seed = newSeed;
                    Generate();
                }
                if (GUILayout.Button("다시 생성", GUILayout.Width(70))) Generate();
            }
        }

        private void CopyFromScene()
        {
            var controller = FindFirstObjectByType<MapController>(FindObjectsInactive.Include);
            if (controller == null)
            {
                ShowNotification(new GUIContent("열린 씬에 MapController 가 없음"));
                return;
            }
            var field = typeof(MapController).GetField("rules", BindingFlags.Instance | BindingFlags.NonPublic);
            if (field?.GetValue(controller) is MapRules sceneRules)
            {
                Undo.RecordObject(this, "씬 규칙 가져오기");
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(sceneRules), rules);
                serialized.Update();
                Generate();
                ShowNotification(new GUIContent($"{controller.name} 의 규칙을 가져옴"));
            }
        }

        // ───────────── 생성·검사 ─────────────

        private void Generate()
        {
            badNodes.Clear();
            map = MapGenerator.Generate(seed, rules);
            problems = MapValidator.Validate(map, rules, badNodes);
            stats = MapValidator.Collect(map);
            Repaint();
        }

        private void DrawResult()
        {
            EditorGUILayout.Space(4);
            if (problems.Count == 0)
                EditorGUILayout.HelpBox("규칙 위반 없음", MessageType.Info);
            else
            {
                int shown = Mathf.Min(problems.Count, 8);
                string text = $"규칙 위반 {problems.Count}건\n" + string.Join("\n", problems.GetRange(0, shown));
                if (problems.Count > shown) text += $"\n… 외 {problems.Count - shown}건";
                EditorGUILayout.HelpBox(text, MessageType.Error);
            }

            EditorGUILayout.LabelField(
                $"칸 {stats.NodeCount}개   ·   {TypeSummary(stats.TypeCounts, stats.NodeCount)}   ·   " +
                $"갈림길 {stats.BranchRate * 100f:0.0}%   ·   경로 {stats.PathCount:N0}가지",
                EditorStyles.miniLabel);
        }

        private void DrawBatch()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                batchCount = Mathf.Clamp(EditorGUILayout.IntField("여러 판 검사", batchCount), 1, 100000);
                if (GUILayout.Button($"시드 {seed}부터 {batchCount}판 검사", GUILayout.Width(190))) RunBatch();
            }
            if (batch == null) return;

            string summary =
                $"{batch.Count}판 (시드 {batch.FirstSeed} ~ {batch.FirstSeed + batch.Count - 1})   ·   위반 {batch.FailedMaps}판   ·   {batch.ElapsedSeconds:0.00}초\n" +
                $"평균 칸 {batch.AverageNodes:0.0}개   ·   갈림길 {batch.BranchRate * 100:0.0}%\n" +
                RateSummary(batch.TypeRates);
            EditorGUILayout.HelpBox(summary, batch.FailedMaps == 0 ? MessageType.Info : MessageType.Error);

            foreach (var (failSeed, problem) in batch.Failures)
                if (GUILayout.Button($"시드 {failSeed}: {problem}", EditorStyles.miniButtonLeft))
                {
                    seed = failSeed;
                    Generate();
                }
        }

        private void RunBatch()
        {
            var result = new BatchResult { Count = batchCount, FirstSeed = seed };
            var typeTotals = new long[System.Enum.GetValues(typeof(NodeType)).Length];
            long nodeTotal = 0, branchNodes = 0, branchCandidates = 0;
            var watch = Stopwatch.StartNew();

            try
            {
                for (int i = 0; i < batchCount; i++)
                {
                    if (i % 500 == 0 && EditorUtility.DisplayCancelableProgressBar("맵 검사", $"{i} / {batchCount}", (float)i / batchCount))
                    {
                        result.Count = i;
                        break;
                    }

                    int s = seed + i;
                    var m = MapGenerator.Generate(s, rules);
                    var p = MapValidator.Validate(m, rules);
                    if (p.Count > 0)
                    {
                        result.FailedMaps++;
                        if (result.Failures.Count < 10) result.Failures.Add((s, p[0]));
                    }

                    var st = MapValidator.Collect(m);
                    nodeTotal += st.NodeCount;
                    branchNodes += st.BranchNodes;
                    branchCandidates += st.BranchCandidates;
                    for (int t = 0; t < typeTotals.Length; t++) typeTotals[t] += st.TypeCounts[t];
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            watch.Stop();
            int count = Mathf.Max(1, result.Count);
            result.ElapsedSeconds = watch.Elapsed.TotalSeconds;
            result.AverageNodes = (double)nodeTotal / count;
            result.BranchRate = branchCandidates == 0 ? 0 : (double)branchNodes / branchCandidates;
            result.TypeRates = new float[typeTotals.Length];
            for (int t = 0; t < typeTotals.Length; t++)
                result.TypeRates[t] = nodeTotal == 0 ? 0f : (float)typeTotals[t] / nodeTotal;
            batch = result;
        }

        private static string TypeSummary(int[] counts, int total)
        {
            if (counts == null) return "";
            var parts = new List<string>();
            for (int t = 0; t < counts.Length; t++)
                if (counts[t] > 0) parts.Add($"{MapValidator.TypeName((NodeType)t)} {counts[t]}");
            return string.Join("  ", parts);
        }

        private static string RateSummary(float[] rates)
        {
            var parts = new List<string>();
            for (int t = 0; t < rates.Length; t++) parts.Add($"{MapValidator.TypeName((NodeType)t)} {rates[t] * 100f:0.0}%");
            return "칸 비율 (고정 층 포함): " + string.Join("  ", parts);
        }

        // ───────────── 지도 그리기 ─────────────

        private void DrawMap()
        {
            if (map == null || map.FloorCount == 0) return;

            int columns = Mathf.Max(1, rules.columns);
            float width = LabelWidth + Padding * 2 + CellWidth * (columns - 1) + NodeSize;
            float height = Padding * 2 + RowHeight * (map.FloorCount - 1) + NodeSize + 22f;
            Rect area = GUILayoutUtility.GetRect(width, height, GUILayout.ExpandWidth(false));

            Vector2 Center(MapNode n) => new Vector2(
                area.x + LabelWidth + Padding + n.Lane * CellWidth + NodeSize * 0.5f,
                area.y + Padding + (map.FloorCount - n.Floor) * RowHeight + NodeSize * 0.5f);

            Event e = Event.current;
            if (e.type == EventType.MouseMove || e.type == EventType.Repaint)
            {
                hovered = null;
                foreach (var floor in map.Floors)
                    foreach (var node in floor)
                        if (NodeRect(Center(node)).Contains(e.mousePosition)) hovered = node;
            }

            if (e.type != EventType.Repaint) return;

            EditorGUI.DrawRect(area, new Color(0.13f, 0.13f, 0.13f));

            // 층 번호
            var floorStyle = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleRight, normal = { textColor = Color.gray } };
            for (int f = 1; f <= map.FloorCount; f++)
            {
                float y = area.y + Padding + (map.FloorCount - f) * RowHeight + NodeSize * 0.5f;
                GUI.Label(new Rect(area.x, y - 8f, LabelWidth - 6f, 16f), $"{f}층", floorStyle);
            }

            // 선 (마우스를 올린 칸의 선은 밝게)
            foreach (var floor in map.Floors)
                foreach (var node in floor)
                    foreach (var next in node.Next)
                    {
                        bool lit = hovered != null && (node == hovered || next == hovered);
                        Handles.color = lit ? Color.white : new Color(0.55f, 0.55f, 0.55f, 0.7f);
                        Handles.DrawAAPolyLine(lit ? 3.5f : 2f, (Vector3)Center(node), (Vector3)Center(next));
                    }

            // 칸
            var nodeStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 11,
                normal = { textColor = Color.black },
            };
            foreach (var floor in map.Floors)
                foreach (var node in floor)
                {
                    Rect r = NodeRect(Center(node));
                    if (badNodes.Contains(node)) EditorGUI.DrawRect(Expand(r, 3f), Color.red);
                    else if (node == hovered) EditorGUI.DrawRect(Expand(r, 2f), Color.white);
                    EditorGUI.DrawRect(r, TypeColor(node.Type));
                    GUI.Label(r, ShortName(node.Type), nodeStyle);
                }

            // 아래쪽 안내
            string info = hovered == null
                ? "칸에 마우스를 올리면 정보가 보여요.   전=전투  ?=랜덤  휴=휴식  상=상점  중=중간 보스  보=최종 보스"
                : $"{MapValidator.Describe(hovered)}   ·   다음 칸 {hovered.Next.Count}개";
            GUI.Label(new Rect(area.x + 6f, area.yMax - 20f, area.width - 12f, 18f), info, EditorStyles.miniLabel);
        }

        private static Rect NodeRect(Vector2 center) =>
            new Rect(center.x - NodeSize * 0.5f, center.y - NodeSize * 0.5f, NodeSize, NodeSize);

        private static Rect Expand(Rect r, float amount) =>
            new Rect(r.x - amount, r.y - amount, r.width + amount * 2f, r.height + amount * 2f);

        private static string ShortName(NodeType type)
        {
            switch (type)
            {
                case NodeType.Fight: return "전";
                case NodeType.Random: return "?";
                case NodeType.Rest: return "휴";
                case NodeType.Shop: return "상";
                case NodeType.MidBoss: return "중";
                case NodeType.FinalBoss: return "보";
                default: return "·";
            }
        }

        private static Color TypeColor(NodeType type)
        {
            switch (type)
            {
                case NodeType.Fight: return new Color(0.80f, 0.62f, 0.55f);
                case NodeType.Random: return new Color(0.70f, 0.60f, 0.95f);
                case NodeType.Rest: return new Color(0.50f, 0.85f, 0.55f);
                case NodeType.Shop: return new Color(0.98f, 0.85f, 0.35f);
                case NodeType.MidBoss: return new Color(1.00f, 0.55f, 0.25f);
                case NodeType.FinalBoss: return new Color(1.00f, 0.30f, 0.30f);
                default: return Color.gray;
            }
        }
    }
}
