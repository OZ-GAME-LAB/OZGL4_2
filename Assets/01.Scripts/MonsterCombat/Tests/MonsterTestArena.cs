using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace OZGL4.MonsterTest
{
    public sealed partial class MonsterTestArena : MonoBehaviour
    {
        private static readonly Color Background = new Color32(19, 17, 27, 255);
        private static readonly Color Panel = new Color32(27, 24, 38, 255);
        private static readonly Color SelectedPanel = new Color32(48, 38, 61, 255);
        private static readonly Color Line = new Color32(65, 56, 81, 255);
        private static readonly Color Text = new Color32(244, 238, 254, 255);
        private static readonly Color Muted = new Color32(196, 185, 219, 255);
        private static readonly Color Accent = new Color32(205, 185, 255, 255);
        private static readonly Color PlayerColor = new Color32(154, 181, 252, 255);
        private static readonly Color HitColor = new Color32(255, 196, 181, 255);
        private static readonly Color MeleeContactColor = new Color32(255, 219, 151, 255);
        private static readonly Color MagicOrbColor = new Color32(217, 179, 255, 255);
        private static readonly Color ManaSiphonColor = new Color32(153, 213, 255, 255);
        private static readonly Color ChargeColor = new Color32(244, 174, 112, 230);
        private static readonly Color HealColor = new Color32(143, 233, 185, 255);
        private static readonly Color SelectionGold = new Color32(240, 198, 139, 255);
        private static readonly Color GuardColor = new Color32(169, 221, 197, 255);
        private static readonly Color GuardPanel = new Color32(36, 43, 42, 255);
        private const float MagicCastTime = 0.24f;
        private const float MagicHitTime = 0.205f;
        private const float ManaSiphonTime = 0.46f;
        private const float ChargePoseTime = 0.24f;
        private const float ChargeSink = 0.075f;

        [SerializeField] private Camera battleCamera = null;
        [SerializeField] private Transform playerCube = null;
        [SerializeField] private MonsterTestCube[] monsters = Array.Empty<MonsterTestCube>();

        private MonsterBattle battle;
        private MonsterState[] states;
        private Vector3[] homes;
        private BoxCollider playerHitbox;
        private Transform selectionRing;
        private Mesh selectionMesh;
        private Material selectionMaterial;
        private Texture2D effectGlow;
        private Texture2D effectRing;
        private MonsterHit forecast;
        private int forecastStartingHp;
        private int? guardedForecastHp;
        private CancellationTokenSource enemyTurn;
        private float referenceOrthographicSize;
        private Rect referenceViewport;
        private HudLayout layout;
        private int layoutWidth;
        private int layoutHeight;
        private EnemyStrike strike;
        private EnemyHeal heal;
        private ManaSiphon manaSiphon;
        private int preparedSupport = -1;
        private Vector3 chargeGround;
        private double chargeStarted;
        private float chargeProgress;
        private TaskCompletionSource<bool> chargeAnimation;
        private string damageText;
        private double damageUntil;
        private string turnError;
        private GUIStyle heading;
        private GUIStyle label;
        private GUIStyle wrapped;
        private GUIStyle muted;
        private GUIStyle right;
        private GUIStyle actionButton;
        private GUIStyle damage;
        private GUIStyle healing;
        private GUIStyle forecastNumber;
        private Vector2 logScroll;

        private bool InputLocked => enemyTurn != null || battle.IsEnemyTurn;

        private void Awake()
        {
            if (!TryResolvePlayerCube())
            {
                enabled = false;
                return;
            }

#if UNITY_EDITOR
            if (MonsterDbArena.TryStart(this, battleCamera, playerCube,
                monsters.Select(m => m.GetComponent<OZGL4.Monsters.MonsterUnit>()).ToArray(), MonsterGrade.Normal)) return;
#endif
            referenceOrthographicSize = battleCamera.orthographicSize;
            referenceViewport = battleCamera.rect;
            homes = monsters.Select(monster => monster.transform.localPosition).ToArray();
            CreateSelectionRing();
            ResetBattle();
            UpdateLayout();
        }

        private void OnEnable()
        {
            if (battle != null && !InputLocked)
                RefreshForecast();
        }

        private bool TryResolvePlayerCube()
        {
            const string PlayerRootName = "Player Cube";
            var scene = gameObject.scene;
            if (playerCube == null)
            {
                // An already-open scene can still have the older serialized fields.
                Transform candidate = null;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    if (root.name != PlayerRootName)
                        continue;

                    if (candidate != null)
                    {
                        Debug.LogError($"'{scene.name}' 씬에 루트 '{PlayerRootName}'가 여러 개 있습니다. 전투 아레나의 Player Cube 참조를 지정하세요.", this);
                        return false;
                    }

                    candidate = root.transform;
                }

                if (candidate == null)
                {
                    Debug.LogError($"'{scene.name}' 씬에서 참조할 루트 '{PlayerRootName}'를 찾을 수 없습니다.", this);
                    return false;
                }

                playerCube = candidate;
            }

            if (playerCube.gameObject.scene != scene)
            {
                Debug.LogError($"전투 아레나의 Player Cube 참조가 '{scene.name}' 씬에 속하지 않습니다.", this);
                return false;
            }

            if (!playerCube.TryGetComponent(out playerHitbox) || !playerHitbox.enabled || !playerCube.gameObject.activeInHierarchy)
            {
                Debug.LogError($"Player Cube로 지정한 '{playerCube.name}'에 활성 BoxCollider가 필요합니다.", this);
                return false;
            }

            Vector3 size = playerHitbox.bounds.size;
            if (size.x <= 0f || size.z <= 0f)
            {
                Debug.LogError($"Player Cube로 지정한 '{playerCube.name}'의 BoxCollider 폭과 깊이는 0보다 커야 합니다.", this);
                return false;
            }

            return true;
        }

        private void OnDisable()
        {
            if (selectionRing != null)
                selectionRing.gameObject.SetActive(false);
            enemyTurn?.Cancel();
            if (strike != null)
                FinishStrike(strike, true);
            if (heal != null)
                FinishHeal(heal, true);
            if (manaSiphon != null)
                FinishManaSiphon(manaSiphon, true);
            ClearCharge();
            if (homes == null)
                return;

            ResetStage();
            if (battleCamera != null)
            {
                battleCamera.rect = referenceViewport;
                battleCamera.orthographicSize = referenceOrthographicSize;
                battleCamera.ResetAspect();
            }
            layoutWidth = 0;
        }

        private void OnDestroy()
        {
            battle?.Dispose();
            if (selectionMesh != null)
                Destroy(selectionMesh);
            if (selectionMaterial != null)
                Destroy(selectionMaterial);
            if (effectGlow != null)
                Destroy(effectGlow);
            if (effectRing != null)
                Destroy(effectRing);
        }

        private void ResetBattle()
        {
            if (battle != null && InputLocked)
                return;

            ClearCharge();
            battle?.Dispose();
            states = monsters.Select(monster => monster.CreateState()).ToArray();
            battle = new MonsterBattle(states);
            battle.StateChanged += RefreshCubes;
            ResetStage();
            turnError = null;
            RefreshCubes();
        }

        private void ResetStage()
        {
            for (int i = 0; i < monsters.Length; i++)
            {
                if (monsters[i] != null && i != preparedSupport)
                    monsters[i].transform.localPosition = homes[i];
            }

            damageText = null;
        }

        private void RefreshCubes()
        {
            if (preparedSupport >= 0 && (battle.IsOver || !states[preparedSupport].IsAlive))
                ClearCharge();

            for (int i = 0; i < monsters.Length; i++)
            {
                if (!states[i].IsAlive)
                    monsters[i].transform.localPosition = homes[i];
                monsters[i].SetAlive(states[i].IsAlive);
            }

            RefreshForecast();
            RefreshSelectionRing();
            logScroll = Vector2.zero;
        }

        private void Update()
        {
            if (battle == null)
                return;

            UpdateLayout();
            UpdateStrike();
            UpdateHeal();
            UpdateManaSiphon();
            UpdateCharge();
            RefreshSelectionRing();

            var mouse = Mouse.current;
            if (InputLocked || battle.IsOver || mouse == null || !mouse.leftButton.wasPressedThisFrame)
                return;

            SelectAtScreenPoint(mouse.position.ReadValue());
        }

        private void SelectAtScreenPoint(Vector2 screenPoint)
        {
            if (!layout.Arena.Contains(ToHudPoint(screenPoint)))
                return;

            Ray ray = battleCamera.ScreenPointToRay(screenPoint);
            float nearest = float.PositiveInfinity;
            MonsterState target = null;
            for (int i = 0; i < monsters.Length; i++)
            {
                if (!states[i].IsAlive || !monsters[i].TryHit(ray, out var hit) || hit.distance >= nearest)
                    continue;

                nearest = hit.distance;
                target = states[i];
            }

            if (target != null && battle.Select(target))
                RefreshSelectionRing();
        }

        private void CreateSelectionRing()
        {
            const int segments = 48;
            const float innerRadius = 0.91f;
            var vertices = new Vector3[segments * 2];
            var triangles = new int[segments * 6];
            for (int i = 0; i < segments; i++)
            {
                float angle = i * (Mathf.PI * 2f / segments);
                Vector3 outer = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                int inner = i * 2;
                int next = (i + 1) % segments * 2;
                vertices[inner] = outer * innerRadius;
                vertices[inner + 1] = outer;
                int triangle = i * 6;
                triangles[triangle] = inner;
                triangles[triangle + 1] = next;
                triangles[triangle + 2] = inner + 1;
                triangles[triangle + 3] = inner + 1;
                triangles[triangle + 4] = next;
                triangles[triangle + 5] = next + 1;
            }

            selectionMesh = new Mesh { name = "Monster selection ring", vertices = vertices, triangles = triangles };
            selectionMesh.RecalculateNormals();
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            selectionMaterial = unlit != null
                ? new Material(unlit)
                : new Material(monsters[0].GetComponentInChildren<MeshRenderer>(true).sharedMaterial);
            selectionMaterial.color = SelectionGold;

            var ring = new GameObject("Monster Target Ring");
            selectionRing = ring.transform;
            selectionRing.SetParent(transform, false);
            ring.AddComponent<MeshFilter>().sharedMesh = selectionMesh;
            MeshRenderer renderer = ring.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = selectionMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ring.SetActive(false);
        }

        private void RefreshSelectionRing()
        {
            int selected = Array.IndexOf(states, battle.Target);
            ShowSelection(selected, !battle.IsOver);
        }

        private void ShowSelection(int selected, bool active)
        {
            bool show = active && selected >= 0 && states[selected].IsAlive;
            if (show)
            {
                MonsterTestCube monster = monsters[selected];
                Vector3 extents = monster.HitBounds.extents;
                float radius = Mathf.Max(extents.x, extents.z) * 1.58f;
                selectionRing.position = monster.HitCenter + Vector3.up * (0.018f - extents.y);
                if (selected == preparedSupport)
                    selectionRing.position = new Vector3(selectionRing.position.x, chargeGround.y + 0.018f, selectionRing.position.z);
                selectionRing.localScale = new Vector3(radius, 1f, radius);
            }

            if (selectionRing.gameObject.activeSelf != show)
                selectionRing.gameObject.SetActive(show);
        }

        private void RefreshForecast()
        {
            forecastStartingHp = battle.PlayerHp;
            forecast = battle.PreviewIncomingDamage(battle.PlayerGuarding);
            guardedForecastHp = null;
            if (!battle.HasActed && !battle.IsOver)
            {
                MonsterHit guarded = battle.PreviewIncomingDamage(true);
                if (guarded.Amount < forecast.Amount)
                    guardedForecastHp = forecastStartingHp - guarded.Amount;
            }
        }

        private async void BeginEnemyTurn()
        {
            if (InputLocked || battle.IsOver)
                return;

            var turn = new CancellationTokenSource();
            enemyTurn = turn;
            turnError = null;
            logScroll = Vector2.zero;
            try
            {
                await battle.EndTurnAsync(
                    (actor, action, impact) => AnimateAttack(actor, action, impact, turn.Token), turn.Token,
                    (actor, target, impact) => AnimateHeal(actor, target, impact, turn.Token),
                    animateUtility: (actor, action, impact) => AnimateUtility(actor, action, impact, turn.Token));
            }
            catch (OperationCanceledException) when (turn.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                turnError = "적 행동을 마치지 못했습니다. 다시 시작할 수 있습니다.";
                Debug.LogException(exception, this);
            }
            finally
            {
                enemyTurn = null;
                turn.Dispose();
                if (this != null && isActiveAndEnabled)
                {
                    ResetStage();
                    RefreshCubes();
                }
            }
        }

        private Task AnimateAttack(MonsterState actor, MonsterAction action, Func<MonsterHit> impact, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            int index = Array.IndexOf(states, actor);
            MonsterTestCube monster = monsters[index];
            bool heavy = action == MonsterAction.HeavyAttack;
            if (index == preparedSupport)
                ClearCharge();
            bool ranged = actor.Kind == MonsterKind.Magic;
            Vector3 start = ranged ? monster.ProjectileOrigin : monster.transform.position;
            Vector3 contact = ranged ? playerHitbox.ClosestPoint(start) : GetMeleeContact(monster, start);
            string label = ranged ? actor.DisplayName : actor.DisplayName + (heavy ? " 강공격" : " 공격");
            strike = new EnemyStrike(index, monster.transform, start, contact, ranged ? 0f : monster.HitBounds.extents.y,
                label, heavy, ranged, impact);
            damageText = null;
            return strike.Done.Task;
        }

        private Vector3 GetMeleeContact(MonsterTestCube monster, Vector3 start) =>
            start + MonsterContact.Offset(monster.HitBounds, playerHitbox.bounds);

        private void UpdateStrike()
        {
            EnemyStrike current = strike;
            if (current == null)
                return;

            if (!states[current.Index].IsAlive)
            {
                FinishStrike(current, false);
                return;
            }
            double now = Time.realtimeSinceStartupAsDouble;
            float elapsed = (float)(now - current.PhaseStarted);
            switch (current.Phase)
            {
                case StrikePhase.Casting:
                    if (elapsed >= MagicCastTime)
                    {
                        current.Phase = StrikePhase.Flight;
                        current.PhaseStarted = now;
                    }
                    break;
                case StrikePhase.Flight:
                {
                    float progress = Mathf.Clamp01(elapsed / 0.42f);
                    current.ProjectilePosition = Vector3.LerpUnclamped(current.Start, current.Contact, progress);
                    if (progress >= 1f)
                        ApplyStrikeImpact(current, now);
                    break;
                }
                case StrikePhase.Approach:
                {
                    float progress = Mathf.Clamp01(elapsed / (current.Heavy ? 0.62f : 0.56f));
                    current.Attacker.position = Vector3.LerpUnclamped(current.Start, current.Contact, Mathf.SmoothStep(0f, 1f, progress));
                    if (progress >= 1f)
                        ApplyStrikeImpact(current, now);
                    break;
                }
                case StrikePhase.Contact:
                    if (elapsed >= (current.Ranged ? MagicHitTime : current.Heavy ? 0.23f : 0.19f))
                    {
                        if (current.Ranged)
                            FinishStrike(current, false);
                        else
                        {
                            current.Phase = StrikePhase.Recovery;
                            current.PhaseStarted = now;
                        }
                    }
                    break;
                case StrikePhase.Recovery:
                {
                    float progress = Mathf.Clamp01(elapsed / (current.Heavy ? 0.39f : 0.36f));
                    current.Attacker.position = Vector3.LerpUnclamped(current.Contact, current.Start, Mathf.SmoothStep(0f, 1f, progress));
                    if (progress >= 1f)
                        FinishStrike(current, false);
                    break;
                }
            }
        }

        private void ApplyStrikeImpact(EnemyStrike current, double now)
        {
            MonsterHit hit = current.Impact();
            damageText = hit.Amount > 0 ? $"−{hit.Amount} HP" : "피해 없음";
            if (hit.Blocked > 0)
                damageText += $"  ·  막은 피해 {hit.Blocked}";
            damageUntil = now + 0.85;
            logScroll = Vector2.zero;
            current.Phase = StrikePhase.Contact;
            current.PhaseStarted = now;
        }

        private void FinishStrike(EnemyStrike current, bool canceled)
        {
            if (!current.Ranged && current.Attacker != null)
                current.Attacker.localPosition = homes[current.Index];
            strike = null;
            if (canceled)
                current.Done.TrySetCanceled();
            else
                current.Done.TrySetResult(true);
        }

        private Task AnimateHeal(MonsterState actor, MonsterState target, Func<int> impact, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            Vector3 start = monsters[Array.IndexOf(states, actor)].ProjectileOrigin;
            MonsterTestCube recipient = monsters[Array.IndexOf(states, target)];
            heal = new EnemyHeal(actor, target, start, recipient.HitPoint, recipient.HitBounds.max.y, impact);
            damageText = null;
            return heal.Done.Task;
        }

        private void UpdateHeal()
        {
            EnemyHeal current = heal;
            if (current == null)
                return;

            if (!current.Actor.IsAlive || !current.Target.IsAlive)
            {
                FinishHeal(current, false);
                return;
            }

            double now = Time.realtimeSinceStartupAsDouble;
            float elapsed = (float)(now - current.PhaseStarted);
            if (current.Restored.HasValue)
            {
                if (elapsed >= 0.68f)
                    FinishHeal(current, false);
                return;
            }

            current.Progress = Mathf.Clamp01(elapsed / 0.62f);
            if (current.Progress >= 1f)
            {
                current.Restored = current.Impact();
                current.PhaseStarted = now;
                logScroll = Vector2.zero;
            }
        }

        private void FinishHeal(EnemyHeal current, bool canceled)
        {
            heal = null;
            if (canceled)
                current.Done.TrySetCanceled();
            else
                current.Done.TrySetResult(true);
        }

        private Task AnimateUtility(MonsterState actor, MonsterAction action, Func<int> impact, CancellationToken cancellationToken) =>
            action switch
            {
                MonsterAction.ManaBurn => AnimateManaBurn(actor, impact, cancellationToken),
                MonsterAction.Charge => AnimateCharge(actor, impact, cancellationToken),
                _ => Task.CompletedTask
            };

        private Task AnimateManaBurn(MonsterState actor, Func<int> impact, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            MonsterTestCube recipient = monsters[Array.IndexOf(states, actor)];
            manaSiphon = new ManaSiphon(recipient, impact);
            damageText = null;
            if (battle != null && battle.PlayerMana == 0)
                ApplyManaBurn(manaSiphon, Time.realtimeSinceStartupAsDouble);
            return manaSiphon.Done.Task;
        }

        private void UpdateManaSiphon()
        {
            ManaSiphon current = manaSiphon;
            if (current == null)
                return;

            double now = Time.realtimeSinceStartupAsDouble;
            float elapsed = (float)(now - current.PhaseStarted);
            if (current.Burned.HasValue)
            {
                if (elapsed >= 0.2f)
                    FinishManaSiphon(current, false);
            }
            else
            {
                current.Progress = Mathf.Clamp01(elapsed / ManaSiphonTime);
                if (current.Progress >= 1f)
                    ApplyManaBurn(current, now);
            }
        }

        private void ApplyManaBurn(ManaSiphon current, double now)
        {
            current.Burned = current.Impact();
            current.PhaseStarted = now;
            logScroll = Vector2.zero;
        }

        private void FinishManaSiphon(ManaSiphon current, bool canceled)
        {
            manaSiphon = null;
            if (canceled)
                current.Done.TrySetCanceled();
            else
                current.Done.TrySetResult(true);
        }

        private Task AnimateCharge(MonsterState actor, Func<int> impact, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            preparedSupport = Array.IndexOf(states, actor);
            MonsterTestCube monster = monsters[preparedSupport];
            chargeGround = new Vector3(monster.HitCenter.x, monster.HitBounds.min.y, monster.HitCenter.z);
            chargeProgress = 0f;
            chargeStarted = Time.realtimeSinceStartupAsDouble;
            chargeAnimation = new TaskCompletionSource<bool>();
            impact();
            return chargeAnimation.Task;
        }

        private void UpdateCharge()
        {
            if (chargeAnimation == null)
                return;

            if ((battle != null && battle.IsOver) || !states[preparedSupport].IsAlive)
            {
                ClearCharge();
                return;
            }

            float elapsed = (float)(Time.realtimeSinceStartupAsDouble - chargeStarted);
            chargeProgress = Mathf.Clamp01(elapsed / ChargePoseTime);
            monsters[preparedSupport].transform.localPosition = homes[preparedSupport] -
                Vector3.up * Mathf.SmoothStep(0f, ChargeSink, chargeProgress);
            if (chargeProgress >= 1f)
            {
                TaskCompletionSource<bool> complete = chargeAnimation;
                chargeAnimation = null;
                complete.TrySetResult(true);
            }
        }

        private void ClearCharge()
        {
            if (preparedSupport < 0)
                return;

            Transform actor = monsters[preparedSupport].transform;
            actor.localPosition = homes[preparedSupport];
            preparedSupport = -1;
            TaskCompletionSource<bool> complete = chargeAnimation;
            chargeAnimation = null;
            complete?.TrySetCanceled();
        }

        private void UpdateLayout()
        {
            int width = Mathf.Max(1, Screen.width);
            int height = Mathf.Max(1, Screen.height);
            if (width == layoutWidth && height == layoutHeight)
                return;

            layoutWidth = width;
            layoutHeight = height;
            layout = new HudLayout(width, height);
            Rect arena = layout.ScreenArena;
            battleCamera.rect = new Rect(arena.x / width, (height - arena.yMax) / height, arena.width / width, arena.height / height);
            float aspect = arena.width / arena.height;
            battleCamera.aspect = aspect;
            battleCamera.orthographicSize = referenceOrthographicSize * Mathf.Max(1f, (16f / 9f) / aspect);
        }

        private Vector2 ToHudPoint(Vector2 screenPoint)
        {
            return (new Vector2(screenPoint.x, layoutHeight - screenPoint.y) - layout.Offset) / layout.Scale;
        }

        private void OnGUI()
        {
            if (battle == null)
                return;

            UpdateLayout();
            CreateStyles();
            Matrix4x4 previous = GUI.matrix;
            DrawBackdrop(layout.ScreenArena);
            GUI.matrix = Matrix4x4.TRS(layout.Offset, Quaternion.identity, new Vector3(layout.Scale, layout.Scale, 1f));
            DrawHeader();
            DrawCards();
            DrawStage();
            DrawControls();
            DrawManaSiphon();
            DrawStageHelp();
            DrawTimeline();
            GUI.matrix = previous;
        }

        private void DrawBackdrop(Rect viewport)
        {
            DrawRect(new Rect(0f, 0f, layoutWidth, viewport.yMin), Background);
            DrawRect(new Rect(0f, viewport.yMin, viewport.xMin, viewport.height), Background);
            DrawRect(new Rect(viewport.xMax, viewport.yMin, layoutWidth - viewport.xMax, viewport.height), Background);
            DrawRect(new Rect(0f, viewport.yMax, layoutWidth, layoutHeight - viewport.yMax), Background);
        }

        private void DrawHeader()
        {
            Rect area = layout.Header;
            DrawPanel(area);
            GUI.Label(new Rect(area.x + 14f, area.y + 13f, 238f, 31f), "큐브 전투 HUD", heading);
            string phase = battle.HasWon ? "승리" : battle.HasLost ? "패배" : InputLocked ? "몬스터 턴" : "플레이어 턴";
            GUI.Label(new Rect(area.xMax - 450f, area.y + 14f, 215f, 28f), $"{battle.Round} 라운드  ·  {phase}", right);
            int alive = states.Count(monster => monster.IsAlive);
            GUI.Label(new Rect(area.xMax - 232f, area.y + 14f, 105f, 28f), $"생존 {alive} / {states.Length}", right);
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && !InputLocked;
            if (GUI.Button(layout.ResetButton, "다시 시작", actionButton))
                ResetBattle();
            GUI.enabled = enabled;
        }

        private void DrawCards()
        {
            bool enabled = GUI.enabled;
            for (int i = 0; i < states.Length; i++)
            {
                MonsterState monster = states[i];
                Rect card = layout.Card(i, states.Length);
                bool selected = battle.Target == monster && monster.IsAlive && !battle.IsOver;
                Color color = monster.IsAlive ? MonsterColor(monster.Kind) : Muted;
                DrawPanel(card, selected ? SelectionGold : Line, selected ? SelectedPanel : Panel);
                GUI.enabled = enabled && !InputLocked && !battle.IsOver && monster.IsAlive &&
                    (battle.Taunter == null || battle.Taunter == monster);
                if (GUI.Button(card, GUIContent.none, GUIStyle.none) && battle.Select(monster))
                    RefreshSelectionRing();
                GUI.enabled = enabled;

                GUI.Label(new Rect(card.x + 12f, card.y + 8f, card.width - 92f, 26f),
                    selected ? monster.DisplayName + " · 대상" : monster.DisplayName, label);
                GUI.Label(new Rect(card.xMax - 78f, card.y + 8f, 66f, 26f), $"{monster.Hp} / {monster.MaxHp}", right);
                GUI.Label(new Rect(card.x + 12f, card.y + 34f, card.width - 24f, 41f), IntentText(monster), wrapped);
                DrawBar(new Rect(card.x + 12f, card.yMax - 12f, card.width - 24f, 4f), monster.Hp, monster.MaxHp, color);
            }
        }

        private string IntentText(MonsterState monster)
        {
            if (!monster.IsAlive)
                return "전투 불능";
            if (battle.IsOver)
                return "전투 종료";

            string action = monster.NextAction switch
            {
                MonsterAction.Attack => $"공격 {monster.NextAmount}",
                MonsterAction.Guard => $"방어 · 피해 {monster.NextAmount}% 감소",
                MonsterAction.Heal => $"회복 +{monster.NextAmount}/{MonsterBattle.HealLimit}" + (monster.HealTarget == null ? "" : $" · 대상 {monster.HealTarget.DisplayName}"),
                MonsterAction.Taunt => "도발",
                MonsterAction.ManaBurn => $"마나번 −{monster.NextAmount}",
                MonsterAction.Charge when preparedSupport >= 0 && states[preparedSupport] == monster
                    => $"준비 중 · 다음 턴 강공격 {monster.NextAmount}",
                MonsterAction.Charge => $"쉬기 · 다음 턴 강공격 {monster.NextAmount}",
                MonsterAction.HeavyAttack when preparedSupport >= 0 && states[preparedSupport] == monster
                    => $"강공격 {monster.NextAmount} · 준비 완료",
                MonsterAction.HeavyAttack => $"강공격 {monster.NextAmount}",
                _ => ""
            };
            return monster.IsGuarding ? "방어 중 · " + action : action;
        }

        private void DrawStage()
        {
            Rect arena = layout.Arena;
            DrawBorder(arena, Line);
            GUI.BeginGroup(arena);

            if (preparedSupport >= 0)
                DrawChargeCracks(arena);

            if (heal != null)
                DrawHeal(arena);
            else if (manaSiphon != null)
            {
                string status = manaSiphon.Burned switch
                {
                    null => "마법형 · 마나 흡수 중",
                    0 => "마법형 · 감소한 마나 없음",
                    int burned => $"마법형 · 마나 −{burned}"
                };
                DrawStageStatus(arena, status, 230f);
            }
            else if (strike != null)
            {
                if (strike.Ranged)
                    DrawMagicProjectile(arena);
                else
                {
                    Vector3 contact = strike.Contact - Vector3.up * strike.FootOffset;
                    Vector2 point = ToHudPoint(battleCamera.WorldToScreenPoint(contact)) - arena.position;
                    DrawBorder(new Rect(point.x - 9f, point.y - 5f, 18f, 10f),
                        strike.Phase == StrikePhase.Contact ? HitColor : MeleeContactColor);
                }

                DrawStageStatus(arena, StrikeStatus(strike), 230f);
            }
            else if (GetHealPreviewTarget() is MonsterState target)
                DrawHealPreview(arena, target);
            else if (chargeAnimation != null)
                DrawStageStatus(arena, "버퍼형 · 강공격 준비", 230f);

            if (damageText != null && Time.realtimeSinceStartupAsDouble < damageUntil)
            {
                Vector2 anchor = StagePoint(arena, playerCube.position + Vector3.up * 0.9f);
                DrawStageCallout(arena, anchor, damageText, HitColor, damage, 196f, 34f, 8f);
            }

            GUI.EndGroup();
        }

        private Vector2 StagePoint(Rect arena, Vector3 world) =>
            ToHudPoint(battleCamera.WorldToScreenPoint(world)) - arena.position;

        private void DrawChargeCracks(Rect arena)
        {
            if (Event.current.type != EventType.Repaint)
                return;

            Bounds bounds = monsters[preparedSupport].HitBounds;
            float extent = Mathf.Max(bounds.extents.x, bounds.extents.z);
            float length = Mathf.Lerp(0.36f, 0.84f, chargeProgress) * extent;
            for (int i = 0; i < 3; i++)
            {
                float angle = 0.35f + i * 2.1f;
                Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 jag = Vector3.Cross(Vector3.up, direction) * (extent * 0.28f);
                float edge = Mathf.Min(bounds.extents.x / Mathf.Abs(direction.x), bounds.extents.z / Mathf.Abs(direction.z));
                Vector3 start = chargeGround + direction * (edge + extent * 0.06f);
                Vector3 point = start + direction * length;
                Vector3 bend = Vector3.Lerp(start, point, 0.55f) + jag;
                Vector2 a = StagePoint(arena, start);
                Vector2 b = StagePoint(arena, bend);
                Vector2 c = StagePoint(arena, point);
                DrawCrackSegment(a, b, 3f);
                DrawCrackSegment(b, c, 2f);
            }
        }

        private static void DrawCrackSegment(Vector2 start, Vector2 end, float width)
        {
            Vector2 direction = end - start;
            Matrix4x4 matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg, start);
            DrawRect(new Rect(start.x, start.y - width / 2f, direction.magnitude, width), ChargeColor);
            GUI.matrix = matrix;
        }

        private void DrawManaSiphon()
        {
            if (manaSiphon == null || manaSiphon.Burned == 0 || Event.current.type != EventType.Repaint)
                return;

            Vector2 target = ToHudPoint(battleCamera.WorldToScreenPoint(manaSiphon.Recipient.HitCenter));
            if (manaSiphon.Burned.HasValue)
            {
                DrawEffect(target, 39f, ManaSiphonColor, true);
                DrawEffect(target, 16f, ManaSiphonColor);
                return;
            }

            Rect meter = ManaMeter;
            Vector2 start = battle == null ? new Vector2(234f, layout.Arena.yMax + 20f) :
                new Vector2(meter.x + meter.width * ((battle.PlayerMana - 0.5f) / battle.PlayerMaxMana), meter.y + 27.5f);
            Vector2 bend = Vector2.Lerp(start, target, 0.5f) - Vector2.right * 68f;
            float progress = Mathf.SmoothStep(0f, 1f, manaSiphon.Progress);
            DrawEffect(start, 24f, ManaSiphonColor, true);
            for (int i = 4; i >= 0; i--)
            {
                float t = Mathf.Max(0f, progress - i * 0.065f);
                Vector2 point = Vector2.Lerp(Vector2.Lerp(start, bend, t), Vector2.Lerp(bend, target, t), t);
                Color color = ManaSiphonColor;
                color.a *= 1f - i * 0.19f;
                DrawEffect(point, 21f - i * 2.5f, color);
                if (i == 0)
                    DrawEffect(point, 8f, Color.white);
            }
        }

        private void DrawStageStatus(Rect arena, string text, float width)
        {
            Rect status = new Rect(arena.width - width - 8f, 8f, width, 27f);
            DrawPanel(status);
            GUI.Label(new Rect(status.x + 8f, status.y + 1f, status.width - 16f, status.height - 2f), text, right);
        }

        private void DrawStageCallout(Rect arena, Vector2 anchor, string text, Color color, GUIStyle style,
            float width, float height, float top)
        {
            Rect popup = new Rect(Mathf.Clamp(anchor.x - width / 2f, 6f, arena.width - width - 6f),
                Mathf.Clamp(anchor.y - height - 5f, top, arena.height - height - 8f), width, height);
            DrawPanel(popup, color, Background);
            GUI.Label(popup, text, style);
        }

        private MonsterState GetHealPreviewTarget()
        {
            if (battle == null || InputLocked || battle.IsOver)
                return null;

            foreach (MonsterState monster in states)
            {
                if (monster.IsAlive && monster.NextAction == MonsterAction.Heal &&
                    monster.HealTarget is { IsAlive: true } target && target.Hp < target.MaxHp)
                    return target;
            }

            return null;
        }

        private void DrawHealPreview(Rect arena, MonsterState target)
        {
            MonsterTestCube recipient = monsters[Array.IndexOf(states, target)];
            Vector2 center = StagePoint(arena, recipient.HitCenter);
            DrawEffect(center, 36f, HealColor, true);
            Vector2 badge = StagePoint(arena, new Vector3(recipient.HitCenter.x, recipient.HitBounds.max.y, recipient.HitCenter.z));
            DrawStageCallout(arena, badge, "회복 대상", HealColor, healing, 101f, 27f, 8f);
        }

        private void DrawHeal(Rect arena)
        {
            Vector2 start = StagePoint(arena, heal.Start);
            Vector2 target = StagePoint(arena, heal.Contact);
            Vector2 tip = Vector2.Lerp(start, target, heal.Progress);
            bool arrived = heal.Restored.HasValue;
            string status = !arrived ? "회복 중" : heal.Restored > 0 ? "회복 완료" : "회복 없음";
            DrawStageStatus(arena, $"{heal.Actor.DisplayName} → {heal.Target.DisplayName} · {status}", 256f);
            DrawEffect(target, arrived ? 49f : 32f, HealColor, true);

            if (!arrived)
            {
                DrawHealingStroke(start, tip);
                DrawEffect(tip, 23f, HealColor);
                DrawEffect(tip, 8f, Color.white);
                return;
            }

            if (heal.Restored > 0)
            {
                DrawEffect(target, 30f, HealColor);
                Vector2 badge = StagePoint(arena, new Vector3(heal.Contact.x, heal.TargetTop, heal.Contact.z));
                DrawStageCallout(arena, badge, $"+{heal.Restored} HP", HealColor, healing, 104f, 31f, 36f);
            }
        }

        private void DrawHealingStroke(Vector2 start, Vector2 tip)
        {
            if (Event.current.type != EventType.Repaint)
                return;

            // Overlap soft stamps inside the arena group without rotating the HUD matrix.
            int spans = Mathf.CeilToInt(Vector2.Distance(start, tip) / 2.5f);
            Color lineColor = new Color(HealColor.r, HealColor.g, HealColor.b, 0.62f);
            for (int i = 0; i < spans; i++)
                DrawEffect(Vector2.Lerp(start, tip, (float)i / spans), 9f, lineColor);
        }

        private static string StrikeStatus(EnemyStrike current) =>
            current.Label + " · " + (current.Phase switch
            {
                StrikePhase.Casting => "제자리 시전",
                StrikePhase.Flight => "마법 발사",
                StrikePhase.Approach => "접근",
                StrikePhase.Contact => current.Ranged ? "마법 적중" : "타격",
                _ => "복귀"
            });

        private void DrawMagicProjectile(Rect arena)
        {
            if (Event.current.type != EventType.Repaint)
                return;

            Vector2 point = StagePoint(arena, strike.ProjectilePosition);
            float elapsed = (float)(Time.realtimeSinceStartupAsDouble - strike.PhaseStarted);
            switch (strike.Phase)
            {
                case StrikePhase.Casting:
                    DrawEffect(point, Mathf.Lerp(42f, 15f, elapsed / MagicCastTime), MagicOrbColor, true);
                    DrawEffect(point, 11f, MagicOrbColor);
                    break;
                case StrikePhase.Flight:
                    Vector2 launch = StagePoint(arena, strike.Start);
                    Vector2 travel = point - launch;
                    for (int i = 3; i > 0; i--)
                    {
                        float offset = i * 7f;
                        if (travel.sqrMagnitude > offset * offset)
                            DrawEffect(point - travel.normalized * offset, 19f - 3f * i,
                                new Color(MagicOrbColor.r, MagicOrbColor.g, MagicOrbColor.b, 0.62f - 0.12f * i));
                    }
                    DrawEffect(point, 31f, MagicOrbColor);
                    DrawEffect(point, 10f, Color.white);
                    break;
                case StrikePhase.Contact:
                    float fade = 1f - Mathf.Clamp01(elapsed / MagicHitTime);
                    DrawEffect(point, Mathf.Lerp(50f, 32f, fade), new Color(0.91f, 0.81f, 1f, fade), true);
                    DrawEffect(point, 27f, new Color(1f, 0.94f, 1f, fade));
                    break;
            }
        }

        private void DrawEffect(Vector2 point, float size, Color color, bool ring = false)
        {
            if (Event.current.type != EventType.Repaint)
                return;

            Texture2D texture = ring ? (effectRing ??= CreateEffectTexture(true)) : (effectGlow ??= CreateEffectTexture(false));
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(point.x - size / 2f, point.y - size / 2f, size, size), texture);
            GUI.color = previous;
        }

        private static Texture2D CreateEffectTexture(bool ring)
        {
            const int size = 48;
            var pixels = new Color[size * size];
            float radius = size / 2f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float distance = new Vector2(x + 0.5f - radius, y + 0.5f - radius).magnitude / radius;
                Color color = Color.white;
                float alpha = ring ? Mathf.Abs(distance - 0.78f) / 0.15f : Mathf.InverseLerp(0.18f, 1f, distance);
                color.a = 1f - Mathf.SmoothStep(0f, 1f, alpha);
                pixels[y * size + x] = color;
            }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = ring ? "Battle effect ring" : "Battle effect glow" };
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private void DrawControls()
        {
            DrawPanel(layout.Controls);
            Rect stats = layout.Stats;
            GUI.Label(new Rect(stats.x, stats.y, stats.width, 28f), "플레이어", heading);
            DrawMeter(new Rect(stats.x, stats.y + 34f, stats.width, 34f),
                "HP", battle.PlayerHp, battle.PlayerMaxHp, PlayerColor);
            DrawMeter(ManaMeter, "마나", battle.PlayerMana, battle.PlayerMaxMana, Accent);

            Rect actions = layout.Actions;
            DrawRect(new Rect(actions.x, actions.y, actions.width, 1f), Line);
            GUI.Label(new Rect(actions.x, actions.y + 7f, 54f, 24f), "대상", muted);
            GUI.Label(new Rect(actions.x + 54f, actions.y + 7f, actions.width - 54f, 24f),
                battle.Target?.DisplayName ?? "없음", right);
            bool enabled = GUI.enabled;
            Color background = GUI.backgroundColor;
            GUI.enabled = enabled && !InputLocked && !battle.IsOver && !battle.HasActed;
            if (GUI.Button(layout.Command(0), "공격", actionButton))
                battle.Attack();
            if (battle.PlayerGuarding)
                GUI.backgroundColor = GuardColor;
            if (GUI.Button(layout.Command(1), "방어", actionButton) && battle.Guard())
            {
                RefreshForecast();
                logScroll = Vector2.zero;
            }

            GUI.enabled = enabled && !InputLocked && !battle.IsOver;
            GUI.backgroundColor = SelectionGold;
            if (GUI.Button(layout.Command(2), "턴 종료", actionButton))
                BeginEnemyTurn();
            GUI.backgroundColor = background;
            GUI.enabled = enabled;

            DrawForecast();
        }

        private void DrawForecast()
        {
            Rect area = layout.Forecast;
            bool guarding = battle.PlayerGuarding;
            DrawPanel(area, guarding ? GuardColor : Line, guarding ? GuardPanel : SelectedPanel);
            GUI.Label(new Rect(area.x + 10f, area.y + 7f, 156f, 24f), "피격 후 예상 HP", label);

            if (!InputLocked && battle.IsOver)
            {
                GUI.Label(new Rect(area.x + 10f, area.y + 35f, area.width - 20f, 24f), "전투 종료", muted);
                return;
            }

            string mode = InputLocked ? "적 행동 전 예고" : guarding ? "방어 적용" : "";
            GUI.Label(new Rect(area.xMax - 108f, area.y + 7f, 98f, 24f), mode, right);
            forecastNumber.normal.textColor = guarding ? GuardColor : HitColor;
            GUI.Label(new Rect(area.x + 10f, area.y + 35f, area.width - 20f, 38f),
                $"{forecastStartingHp} → {forecastStartingHp - forecast.Amount}", forecastNumber);

            string detail = forecast.Amount > 0 ? $"받는 피해 {forecast.Amount}" : "받는 피해 없음";
            if (forecast.Blocked > 0)
                detail += $" · 막는 피해 {forecast.Blocked}";
            GUI.Label(new Rect(area.x + 10f, area.y + 77f, area.width - 20f, 27f), detail, muted);
            if (!InputLocked && guardedForecastHp.HasValue)
                GUI.Label(new Rect(area.x + 10f, area.y + 104f, area.width - 20f, 24f),
                    $"방어 시 {guardedForecastHp.Value} HP", label);
        }

        private void DrawStageHelp()
        {
            string help = turnError ?? (InputLocked ? "적 행동이 끝나면 조작할 수 있습니다." :
                battle.IsOver ? "다시 시작을 누르면 새 전투가 열립니다." :
                battle.Taunter != null ? "도발로 공격 대상이 고정됐습니다." :
                battle.HasActed ? "턴 종료를 눌러 적 행동을 시작하세요." :
                "큐브나 카드에서 공격 대상을 선택하세요.");
            Rect arena = layout.Arena;
            GUI.Label(new Rect(arena.x + 3f, arena.yMax + 4f, arena.width - 6f, 22f), help, muted);
        }

        private void DrawMeter(Rect area, string title, int value, int maximum, Color color)
        {
            GUI.Label(new Rect(area.x, area.y, area.width / 2f, 21f), title, muted);
            GUI.Label(new Rect(area.center.x, area.y, area.width / 2f, 21f), $"{value} / {maximum}", right);
            DrawBar(new Rect(area.x, area.y + 25f, area.width, 5f), value, maximum, color);
        }

        private Rect ManaMeter => new Rect(layout.Stats.x, layout.Stats.y + 76f, layout.Stats.width, 34f);

        private void DrawTimeline()
        {
            Rect area = layout.Timeline;
            DrawPanel(area);
            GUI.Label(new Rect(area.x + 12f, area.y + 8f, 150f, 28f), "전투 기록", heading);
            var events = battle.Events;
            Rect scroll = new Rect(area.x + 132f, area.y + 9f, area.width - 143f, area.height - 18f);
            float rowWidth = scroll.width - 19f;
            float textWidth = rowWidth - 63f;
            float totalHeight = 0f;
            for (int i = 0; i < events.Count; i++)
                totalHeight += TimelineRowHeight(events[i], textWidth);

            logScroll = GUI.BeginScrollView(scroll, logScroll, new Rect(0f, 0f, rowWidth, totalHeight), false, true);
            float top = 0f;
            for (int i = 0; i < events.Count; i++)
            {
                MonsterBattleEvent entry = events[i];
                string text = TimelineText(entry);
                float rowHeight = wrapped.CalcHeight(new GUIContent(text), textWidth) + 13f;
                DrawRect(new Rect(0f, top, rowWidth, 1f), Line);
                GUI.Label(new Rect(3f, top + 5f, 57f, 23f), $"{entry.Round} 라운드", muted);
                GUI.Label(new Rect(63f, top + 5f, textWidth, rowHeight - 7f), text, wrapped);
                top += rowHeight;
            }
            GUI.EndScrollView();
        }

        private float TimelineRowHeight(MonsterBattleEvent entry, float textWidth) =>
            wrapped.CalcHeight(new GUIContent(TimelineText(entry)), textWidth) + 13f;

        private static string TimelineText(MonsterBattleEvent entry) => entry.Kind switch
        {
            "round" => $"{entry.Actor} 턴 시작",
            "attack" or "heavyAttack" => $"{entry.Actor} {(entry.Kind == "heavyAttack" ? "강공격" : "공격")} · {entry.Target} 피해 {entry.Amount}" +
                (entry.Blocked > 0 ? $" · 막은 피해 {entry.Blocked}" : ""),
            "guard" => $"{entry.Actor} 방어 · {(entry.Actor == "플레이어" ? "적 턴 피해" : "받는 피해")} {entry.Amount}% 감소",
            "heal" when entry.Amount > 0 => $"{entry.Actor} 회복 · {entry.Target} HP +{entry.Amount}",
            "taunt" => $"{entry.Actor} 도발 · 다음 플레이어 턴 대상 고정",
            "manaBurn" => $"{entry.Actor} 마나번 · " + (entry.Amount > 0 ? $"플레이어 마나 −{entry.Amount}" : "감소한 마나 없음"),
            "charge" => $"{entry.Actor} · 다음 턴 강공격 준비",
            _ => entry.Text
        };

        private void CreateStyles()
        {
            if (heading != null)
                return;

            var font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Nanum Gothic", "Noto Sans CJK KR" }, 18);
            heading = new GUIStyle(GUI.skin.label) { font = font, fontSize = 20, fontStyle = FontStyle.Bold, normal = { textColor = Text } };
            label = new GUIStyle(GUI.skin.label) { font = font, fontSize = 16, normal = { textColor = Text } };
            wrapped = new GUIStyle(label) { fontSize = 15, wordWrap = true, alignment = TextAnchor.UpperLeft, clipping = TextClipping.Clip };
            muted = new GUIStyle(label) { fontSize = 14, normal = { textColor = Muted } };
            right = new GUIStyle(label) { fontSize = 14, alignment = TextAnchor.MiddleRight };
            actionButton = new GUIStyle(GUI.skin.button) { font = font, fontSize = 16, fontStyle = FontStyle.Bold };
            damage = new GUIStyle(heading) { fontSize = 19, alignment = TextAnchor.MiddleCenter, normal = { textColor = HitColor } };
            healing = new GUIStyle(damage) { normal = { textColor = HealColor } };
            forecastNumber = new GUIStyle(heading) { fontSize = 26, normal = { textColor = HitColor } };
        }

        private static Color MonsterColor(MonsterKind kind) => kind switch
        {
            MonsterKind.Physical => new Color32(243, 189, 119, 255),
            MonsterKind.Magic => new Color32(195, 167, 255, 255),
            _ => new Color32(156, 228, 197, 255)
        };

        private static void DrawPanel(Rect rect) => DrawPanel(rect, Line, Panel);

        private static void DrawPanel(Rect rect, Color border, Color fill)
        {
            DrawRect(rect, fill);
            DrawBorder(rect, border);
        }

        private static void DrawBorder(Rect rect, Color color)
        {
            DrawRect(new Rect(rect.xMin, rect.yMin, rect.width, 1f), color);
            DrawRect(new Rect(rect.xMin, rect.yMax - 1f, rect.width, 1f), color);
            DrawRect(new Rect(rect.xMin, rect.yMin, 1f, rect.height), color);
            DrawRect(new Rect(rect.xMax - 1f, rect.yMin, 1f, rect.height), color);
        }

        private static void DrawBar(Rect rect, int value, int maximum, Color color)
        {
            DrawRect(rect, Line);
            rect.width *= Mathf.Clamp01((float)value / maximum);
            if (rect.width > 0f)
                DrawRect(rect, color);
        }

        private static void DrawRect(Rect rect, Color color)
        {
            if (rect.width <= 0f || rect.height <= 0f)
                return;

            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private enum StrikePhase
        {
            Casting,
            Flight,
            Approach,
            Contact,
            Recovery
        }

        private sealed class EnemyStrike
        {
            public readonly int Index;
            public readonly Transform Attacker;
            public readonly Vector3 Start;
            public readonly Vector3 Contact;
            public readonly float FootOffset;
            public readonly string Label;
            public readonly bool Heavy;
            public readonly bool Ranged;
            public readonly Func<MonsterHit> Impact;
            public readonly TaskCompletionSource<bool> Done = new TaskCompletionSource<bool>();
            public Vector3 ProjectilePosition;
            public StrikePhase Phase;
            public double PhaseStarted;

            public EnemyStrike(int index, Transform attacker, Vector3 start, Vector3 contact, float footOffset,
                string label, bool heavy, bool ranged, Func<MonsterHit> impact)
            {
                Index = index;
                Attacker = attacker;
                Start = start;
                Contact = contact;
                FootOffset = footOffset;
                Label = label;
                Heavy = heavy;
                Ranged = ranged;
                Impact = impact;
                ProjectilePosition = start;
                Phase = ranged ? StrikePhase.Casting : StrikePhase.Approach;
                PhaseStarted = Time.realtimeSinceStartupAsDouble;
            }
        }

        private sealed class EnemyHeal
        {
            public readonly MonsterState Actor;
            public readonly MonsterState Target;
            public readonly Vector3 Start;
            public readonly Vector3 Contact;
            public readonly float TargetTop;
            public readonly Func<int> Impact;
            public readonly TaskCompletionSource<bool> Done = new TaskCompletionSource<bool>();
            public double PhaseStarted = Time.realtimeSinceStartupAsDouble;
            public float Progress;
            public int? Restored;

            public EnemyHeal(MonsterState actor, MonsterState target, Vector3 start, Vector3 contact, float targetTop, Func<int> impact)
            {
                Actor = actor;
                Target = target;
                Start = start;
                Contact = contact;
                TargetTop = targetTop;
                Impact = impact;
            }
        }

        private sealed class ManaSiphon
        {
            public readonly MonsterTestCube Recipient;
            public readonly Func<int> Impact;
            public readonly TaskCompletionSource<bool> Done = new TaskCompletionSource<bool>();
            public double PhaseStarted = Time.realtimeSinceStartupAsDouble;
            public float Progress;
            public int? Burned;

            public ManaSiphon(MonsterTestCube recipient, Func<int> impact)
            {
                Recipient = recipient;
                Impact = impact;
            }
        }

        private readonly struct HudLayout
        {
            public readonly float Scale;
            public readonly Vector2 Offset;
            public readonly Rect Header;
            public readonly Rect Cards;
            public readonly Rect Arena;
            public readonly Rect Controls;
            public readonly Rect Stats;
            public readonly Rect Actions;
            public readonly Rect Forecast;
            public readonly Rect Timeline;

            public Rect ScreenArena => new Rect(Arena.position * Scale + Offset, Arena.size * Scale);
            public Rect ResetButton => new Rect(Header.xMax - 111f, Header.y + 10f, 99f, 36f);

            public HudLayout(Rect field, float scale) : this()
            {
                Arena = field;
                Scale = scale;
                Offset = Vector2.zero;
            }

            public HudLayout(int screenWidth, int screenHeight)
            {
                float aspect = (float)screenWidth / screenHeight;
                bool stacked = aspect < 1.2f;
                float width = aspect < 1.5f ? 960f : 1280f;
                float height = Mathf.Clamp(width / aspect, 720f, 1060f);
                Scale = Mathf.Min(screenWidth / width, screenHeight / height);
                Offset = new Vector2((screenWidth - width * Scale) / 2f, (screenHeight - height * Scale) / 2f);

                float contentWidth = width - 40f;
                float controlsWidth = width >= 1280f ? 292f : 258f;
                float stageLeft = stacked ? 20f : 20f + controlsWidth + 12f;
                float stageWidth = stacked ? contentWidth : contentWidth - controlsWidth - 12f;
                float timelineHeight = stacked ? 132f : 114f;
                float timelineTop = height - 18f - timelineHeight;
                float bodyBottom = timelineTop - 12f;
                float controlTop = stacked ? bodyBottom - 168f : 82f;

                Header = new Rect(20f, 14f, contentWidth, 56f);
                Cards = new Rect(stageLeft, 82f, stageWidth, 85f);
                Controls = new Rect(20f, controlTop, stacked ? contentWidth : controlsWidth, bodyBottom - controlTop);
                Timeline = new Rect(20f, timelineTop, contentWidth, timelineHeight);
                float stageBottom = (stacked ? controlTop - 12f : bodyBottom) - 28f;
                Arena = new Rect(stageLeft, Cards.yMax + 10f, stageWidth, stageBottom - Cards.yMax - 10f);

                if (stacked)
                {
                    Stats = new Rect(Controls.x + 12f, Controls.y + 12f, 214f, 116f);
                    Forecast = new Rect(Controls.xMax - 300f, Controls.y + 12f, 288f, 144f);
                    Actions = new Rect(Stats.xMax + 14f, Controls.y + 12f, Forecast.xMin - Stats.xMax - 28f, 126f);
                }
                else
                {
                    Stats = new Rect(Controls.x + 12f, Controls.y + 12f, Controls.width - 24f, 116f);
                    Actions = new Rect(Stats.x, Controls.y + 136f, Stats.width, 126f);
                    Forecast = new Rect(Stats.x, Controls.y + 273f, Stats.width, 140f);
                }
            }

            public Rect Card(int index, int count)
            {
                float width = (Cards.width - 8f * (count - 1)) / count;
                return new Rect(Cards.x + index * (width + 8f), Cards.y, width, Cards.height);
            }

            public Rect Command(int index)
            {
                if (index == 2)
                    return new Rect(Actions.x, Actions.y + 78f, Actions.width, 41f);

                float width = (Actions.width - 7f) / 2f;
                return new Rect(Actions.x + index * (width + 7f), Actions.y + 35f, width, 37f);
            }
        }
    }
}
