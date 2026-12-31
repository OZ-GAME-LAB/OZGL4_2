using OZGL4.BattleCore;
using OZGL4.Monsters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

namespace GameLab.UI
{
    // 전투 진행은 한 프레임에 끝나므로 다음 턴 표시는 마지막 적 모션에 맞춤
    [DefaultExecutionOrder(170)]
    public sealed class BattleTurnBanner : MonoBehaviour
    {
        public Image ribbon;
        public Shader shader;
        public TMP_Text title;
        public CanvasGroup opacity;

        Material foil;
        BattleCompass compass;
        bool opening;
        float dismissAt;
        TMP_Text[] stamp;
        UiRoot root;
        ChaTierView actors;
        BattleController battle;
        BattleHud hud;
        UiControl endTurn;
        ManaStrip mana;
        int damage;
        int enemyTurn;
        internal bool ShowingEnemy => enemyTurn > 0;
        internal bool WaitingForImpact => actors && actors.Tracks(battle) && actors.PendingHits;
        internal event System.Action PlayerReady;
        float elapsed;
        bool reveal, announced;
        static readonly int Phase=Shader.PropertyToID("_Phase");
        static readonly int Enemy=Shader.PropertyToID("_Enemy");
        internal int EnemyTurn => enemyTurn;
        float Life => root.BattlePercent switch
        {
            125 => 1.12f, 150 => 1.02f, 200 => .90f, 300 => .80f, _ => 1.28f
        };

        internal void Bind(BattleController next,ChaTierView presentation,UiPanel panel,UiRoot owner)
        {
            Unbind();
            battle=next;
            actors=presentation;
            root=owner;
            hud=panel.battle;
            endTurn=panel.bag.action;
            mana=panel.bag.mana;
            stamp=panel.Find("hud_turn-stamp_0").texts;
            if(!foil){
                foil=new Material(shader){name="Turn illumination"};
                ribbon.material=foil;
            }
            if (!compass) compass = BattleCompass.Attach(panel.transform);
            transform.SetAsLastSibling();
            battle.EnemyActed+=EnemyAction;
            battle.KnightTurnStarted+=BeginEnemyDisplay;
            battle.TurnStarted+=PlayerTurn;
        }

        internal void Unbind()
        {
            if(battle!=null){
                battle.EnemyActed-=EnemyAction;
                battle.KnightTurnStarted-=BeginEnemyDisplay;
                battle.TurnStarted-=PlayerTurn;
            }
            battle=null;
            opening = false;
            if (compass) compass.Hide();
            if(opacity)opacity.alpha=0;
            if(mana)mana.PendingTurn=false;
            mana=null;
            if(ShowingEnemy)ResetActions();
            enemyTurn=0;
            reveal=announced=false;
        }

        void OnDestroy()
        {
            Unbind();
            if(foil)Destroy(foil);
        }

        void EnemyAction(EnemyTurnStep step)
        {
            hud.Guide?.ActionQueued(step.Slot,actors);
            if(!actors || !actors.Tracks(battle))damage+=step.PlayerDamage;
            BeginEnemyDisplay();
        }

        void BeginEnemyDisplay()
        {
            if(enemyTurn==battle.Turn)return;
            enemyTurn=battle.Turn;
            if(mana)mana.PendingTurn=true;
            hud.Guide?.EnemyResult(true,0);
            endTurn.button.interactable=false;
            endTurn.gameObject.SetActive(false);
            endTurn.Refresh();
            Show(true);
        }

        void PlayerTurn(int turn)
        {
            if(enemyTurn==0)Show(false, turn==1);
            else hud.Guide?.EnemyResult(true,damage);
        }

        void ResetActions()
        {
            damage=0;
            if(hud)hud.Guide?.EnemyResult(false,0);
            // if(!endTurn)return;
            if(!endTurn || battle==null || battle.Finished)return;
            endTurn.button.interactable=true;
            endTurn.gameObject.SetActive(true);
            endTurn.Refresh();
        }

        void Show(bool enemy, bool first = false)
        {
            // 첫 턴에도 우측 표시는 실제 차례를 가리킨다. 가운데 제목만 한 번 바꾼다.
            opening = first && compass;
            if (!first && !battle.Finished && root.Sounds)
                root.PlayContact(enemy ? root.Sounds.enemyTurn : root.Sounds.playerTurn, enemy ? 1.21f : .88f, .23f);
            if (opening)
            {
                dismissAt = -1;
                compass.Begin(root, false, "전투 시작");
            }
            else if (compass) compass.Hide();
            title.text=enemy?"적의 턴":"나의 턴";
            title.color=enemy?new Color32(255,216,177,255):new Color32(255,239,199,255);
            foil.SetFloat(Enemy,enemy?1:0);
            elapsed=0;
            reveal=true;
            announced=false;
            opacity.alpha=0;
        }

        void LateUpdate()
        {
            if(battle==null || (battle.Finished && !ShowingEnemy) || root.IsBlocked || root.HasModal)return;
            if(enemyTurn>0 && battle.Phase==BattlePhase.PlayerTurn &&
               !battle.Finished && elapsed>=Life && (!actors || !actors.PlayingActions && !WaitingForImpact)){
                enemyTurn=0;
                ResetActions();
                Show(false);
                if(mana)mana.PendingTurn=false;
                PlayerReady?.Invoke();
            }
            if(!announced){
                hud.ShowTurn(stamp,enemyTurn>0?enemyTurn:battle.Turn,title.text);
                announced=true;
            }
            if(!reveal)return;
            // 전투를 여는 프레임의 로딩 시간이 첫 소리와 다음 소리 사이를 건너뛰지 않도록 한다.
            float step = BattleOrnament.FrameStep;
            elapsed += opening && elapsed == 0f ? Mathf.Min(step, 1f / 30f) : step;
            if (opening)
            {
                // 클릭은 가방과 전투로 그대로 전달한다. 빠른 첫 공격은 남은 잔광과 소리만 거둔다.
                if (dismissAt < 0 && (Pointer.current?.press.wasPressedThisFrame == true ||
                    Mouse.current?.rightButton.wasPressedThisFrame == true))
                    dismissAt = elapsed;
                float fade = dismissAt < 0 ? 1 : 1 - Mathf.SmoothStep(0, 1, (elapsed - dismissAt) / .105f);
                if (elapsed < BattleCompass.OpeningTime && fade > 0)
                    compass.Sample(elapsed, root.reduceMotion, fade);
                else
                {
                    compass.Hide();
                    opening = reveal = false;
                }
                return;
            }
            float x=Mathf.Clamp01(elapsed/Life);
            bool fast=root.BattlePercent>100;
            float enter=Mathf.SmoothStep(0,1,fast ? elapsed/.105f : x/.21f);
            float exit=Mathf.SmoothStep(0,1,fast ? (elapsed-Life+.15f)/.15f : (x-.71f)/.29f);
            bool reduced=root.reduceMotion;
            opacity.alpha=enter*(1-exit);
            title.rectTransform.anchoredPosition=Vector2.up*(reduced ? 0 : fast ? 4*(enter-1)+3*exit : 8*(enter-1)+5*exit);
            foil.SetFloat(Phase,reduced?.46f:x);
            if(x>=1)reveal=false;
        }
    }
}
