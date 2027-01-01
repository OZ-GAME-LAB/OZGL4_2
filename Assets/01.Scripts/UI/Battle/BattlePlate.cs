using UnityEngine;
using UnityEngine.UI;
using TMPro;
using OZGL4.BattleCore;
using OZGL4.Monsters;
using Key = MonsterActionKey;

namespace GameLab.UI
{
    [System.Serializable]
    public sealed class BattleSymbols
    {
        public Shader plate;
        public Sprite sword, shield, staff, heal, coin, inspect, heart, gem;
    }

    // 명패 하나에 행동 아이콘, 선택 테두리, 체력과 예상 감소량을 한 번에 표시
    internal sealed partial class BattlePlate
    {
        readonly UiWidget widget;
        readonly BattleSymbols art;
        readonly Material panel;
        readonly TMP_Text[] text;
        readonly Image frame;
        readonly int index;
        internal readonly Details.BossPlateRows Rows;
        static readonly int IconId = Shader.PropertyToID("_Icon"), TileId = Shader.PropertyToID("_Tile"),
            BarrierId = Shader.PropertyToID("_Barrier"),
            HealthId = Shader.PropertyToID("_Health"), LossId = Shader.PropertyToID("_Loss"),
            PreviewId = Shader.PropertyToID("_Preview"), StaggerId = Shader.PropertyToID("_Stagger"),
            RecoilId = Shader.PropertyToID("_Recoil");
        Details.UiDetails.PulseClock pulse;
        Vector4 previousPulse, lastGauge;
        int stagger = -1;
        internal bool ShowingGroggy => stagger >= MonsterCondition.Threshold;
        internal int Stagger => Mathf.Max(0,stagger);
        internal int Projection { get; private set; }
        internal int Remaining => Mathf.Max(0,ShownHp-predictedLoss);
        internal int Maximum => maxHealth;
        internal bool Locked { get; private set; }
        internal bool Aiming { get; private set; }
        internal string Timing => text[1].text;
        internal BattleMark Symbol { get; private set; }
        float initialStagger, staggerAt;
        int maxHealth = 1;
        readonly bool originalRichText;
        int predictedLoss;
        float revealStart;
        bool revealing;
        string predictedLabel;
        readonly Material labelSource, healthInk;
        public string Name { get; private set; }
        internal int Barrier { get; private set; }
        float lastBarrier, startBarrier, barrierAt;
        float gleam = 1;
        bool gaining;
        static readonly int IceId = Shader.PropertyToID("_BarrierLight");
        string barrierLabel = "";
        string soulLabel;
        internal bool KnightSoul => soulLabel != null;
        string HealthLabel => soulLabel ?? (Rows.Compact ? ShownHp.ToString() : $"{ShownHp} / {maxHealth}" + barrierLabel);

        internal void ShowBarrier(int value)
        {
            value = Mathf.Max(0,value);
            if (Barrier == value) return;
            gaining = value > Barrier;
            startBarrier = lastBarrier;
            gleam = 0;
            barrierAt = Time.unscaledTime;
            Barrier = value;
            barrierLabel = value > 0 ? $"<color=#79DEFF> +{value}</color>" : "";
            var digits = text[4];
            if (predictedLoss > 0) predictedLabel = ForecastLabel();
            digits.text = predictedLoss > 0 ? predictedLabel : HealthLabel;
        }

        // 실제로 조판된 숫자의 폭을 사용해 체력 중심을 유지한다. 예측 수치도 같은 규칙이다.
        // 매번 원본 정점에서 시작하므로 보호막이 여러 번 줄어도 이전 보정이 누적되지 않는다.
        void PositionHealth(TMP_TextInfo info)
        {
            if (Barrier <= 0) return;
            int plus = -1, end = -1;
            var chars = info.characterInfo;
            for (int i=0; i<info.characterCount; i++)
            {
                if (chars[i].character == '+') { plus=i; break; }
                if (chars[i].isVisible) end=i;
            }
            if (plus<0 || end<0) return;
            var last = chars[info.characterCount-1];
            float shift = (last.xAdvance-chars[end].xAdvance)*.5f;
            float room = text[4].rectTransform.rect.xMax-last.topRight.x;
            shift = Mathf.Min(shift,room);
            float fade = Mathf.SmoothStep(0,1,Mathf.Min(gleam*2,1));
            float pulse = Mathf.Sin(gleam*Mathf.PI);
            for (int i=0; i<info.characterCount; i++)
            {
                var c = chars[i];
                if (!c.isVisible) continue;
                var mesh=info.meshInfo[c.materialReferenceIndex];
                for (int j=c.vertexIndex; j<c.vertexIndex+4; j++)
                {
                    mesh.vertices[j].x += shift;
                    if (i<plus || gleam>=1) continue;
                    mesh.vertices[j].y += gaining ? (fade-1)*1.1f : pulse*.72f;
                    var color = mesh.colors32[j];
                    color.r = (byte)Mathf.Lerp(color.r,220,pulse);
                    if (gaining) color.a = (byte)(color.a*(.62f+.38f*fade));
                    mesh.colors32[j] = color;
                }
            }
        }

        public BattlePlate(UiWidget[] labels, BattleSymbols symbols, int order, Shader finish, BattleMarkStrip template)
        {
            index = order;
            widget = labels[index];
            art = symbols;
            frame = widget.graphic;
            text = widget.texts;
            panel = new Material(finish ? finish : art.plate) { name = "Monster plate " + (index+1) };
            if (finish) panel.EnableKeyword("DETAIL_MONSTER");
            frame.type = Image.Type.Simple;
            frame.sprite = null; // 명패 전체가 0..1인 UV를 사용한다.
            frame.color = Color.white;
            frame.material = panel;
            originalRichText = text[4].richText;
            text[4].richText = true;
            text[4].OnPreRenderText += PositionHealth;
            // 밝은 피격광과 예측 빗금이 지나갈 때도 숫자 외곽에 얇은 어둠을 남긴다.
            labelSource = text[4].fontSharedMaterial;
            if (labelSource && labelSource.HasProperty(ShaderUtilities.ID_OutlineWidth))
            {
                healthInk = new Material(labelSource) { name = "Monster health digits" };
                healthInk.SetFloat(ShaderUtilities.ID_OutlineWidth, .155f);
                healthInk.SetColor(ShaderUtilities.ID_OutlineColor, new Color32(46, 11, 8, 255));
                text[4].fontSharedMaterial = healthInk;
                text[4].UpdateMeshPadding();
            }
            Rows = new Details.BossPlateRows(widget,panel,template);
            panel.SetTexture(IconId,Rows.Marks.Atlas);
        }

        public void Select(bool active) => Rows.Select(active && !Locked);

        ChaTierView acting;
        MonsterUnit actor;
        float queuedUntil;
        internal void Queue(ChaTierView view, MonsterUnit unit)
        {
            acting = view;
            actor = unit;
            queuedUntil = Time.unscaledTime + .13f;
            Rows.Select(false);
            if (text[1].text == "이번턴")
                Rows.Caption("행동중",text[0].text,text[2].text,true);
        }

        internal bool FinishAction()
        {
            if (queuedUntil<=0 || Time.unscaledTime<queuedUntil || acting && acting.Presenting(actor)) return false;
            queuedUntil = 0;
            if (!Aiming && Symbol is not (BattleMark.Stun or BattleMark.Stop)) Rows.Reveal(false);
            return true;
        }

        // 타격 시점에 확정된 수치만 채우고 예상 구간은 따로 표시
        internal void ShowStagger(int next)
        {
            if(next==stagger)return;
            initialStagger=stagger<0 || next<=0?next:lastGauge.x;
            stagger=next;
            staggerAt=Time.unscaledTime;
        }

        internal void DrawStagger(int forecast,bool reduced)
        {
            Projection = forecast;
            if(stagger<0 || !Rows.HasGauge)return;
            const int limit=MonsterCondition.Threshold;
            float amount=reduced?stagger:Mathf.SmoothStep(initialStagger,stagger,(Time.unscaledTime-staggerAt)/.18f);
            var value=new Vector4(amount,forecast>stagger?forecast:0,stagger>=limit?1:0,limit);
            if(lastGauge==value)return;
            lastGauge=value;
            panel.SetVector(StaggerId,value);
        }

        // 예고값을 제외한 실제 체력 변화를 타격 프레임에 맞춰 표시한다.
        internal void DrawChanges(bool reduced)
        {
            Rows.Tick(reduced);
            float target = (float)Barrier/maxHealth;
            if (gleam < 1)
            {
                gleam = reduced ? 1 : Mathf.Clamp01((Time.unscaledTime-barrierAt)/(gaining ? .24f : .19f));
                // TMP는 속성 변경이 없으면 기존 메시를 재사용한다. 마지막 프레임의 위치·알파까지 복원한다.
                if (Barrier>0) text[4].havePropertiesChanged=true;
                panel.SetFloat(IceId,gleam>=1 ? 0 : Mathf.Sin(gleam*Mathf.PI));
            }
            if (lastBarrier != target)
            {
                lastBarrier = reduced ? target : Mathf.SmoothStep(startBarrier,target,(Time.unscaledTime-barrierAt)/(gaining ? .19f : .135f));
                panel.SetFloat(BarrierId,lastBarrier);
            }
            Vector4 next=pulse.Sample((float)ShownHp/maxHealth,lastGauge,reduced);
            if(previousPulse==next)return;
            previousPulse=next;
            panel.SetVector(RecoilId,next);
        }

        internal int ShownHp {get;private set;}
        internal void ShowReassembly(int hp, OZGL4.Monsters.Knights.KnightCombat knights,
            int slot, BattleIntentView details)
        {
            soulLabel = null;
            Locked = Aiming = false;
            Rows.Configure(false, BossAlly.None, Name, false);
            ShowStagger(0);
            ShowHealth(hp);
            var mark = BattleIntentView.KnightMark(knights.Fight.State(slot));
            string label = knights.Hint(slot);
            Intent(mark, label);
            if (details) details.Knight(index, label, knights.Fight, slot, mark);
        }

        internal void ShowHealth(int hp)
        {
            ShownHp=hp;
            panel.SetFloat(HealthId,(float)hp/maxHealth);
            Predict(0,false);
            text[4].text=HealthLabel;
        }

        string ForecastLabel()
        {
            var space=ShownHp>=100?"":" ";
            return $"<color=#F1E2CE>{ShownHp}</color><color=#E6B876>{space}→{space}</color><color=#FFDD88><b>{ShownHp-predictedLoss}</b></color>" + barrierLabel;
        }

        public void Predict(int loss,bool reduced)
        {
            loss=Mathf.Clamp(loss,0,ShownHp);
            if(predictedLoss!=loss){
                predictedLoss=loss;
                panel.SetFloat(LossId,(float)loss/maxHealth);
                revealing=loss>0;
                if(loss==0){
                    text[4].text=HealthLabel;
                    predictedLabel=null;
                    return;
                }
                revealStart=Time.unscaledTime;
                predictedLabel=ForecastLabel();
            }
            if(loss==0)return;
            if(text[4].text!=predictedLabel)text[4].text=predictedLabel;
            if(!revealing)return;
            const float sweep=.42f;
            float elapsed=reduced?sweep:Time.unscaledTime-revealStart;
            float blend=Mathf.SmoothStep(0,1,elapsed/.125f);
            float trace=Mathf.Lerp(1.4f,-.4f,elapsed/sweep);
            panel.SetVector(PreviewId,new Vector4(blend,trace,0,0));
            revealing=elapsed<sweep;
        }

        public void Update(EnemyState enemy, EncounterEnemySide source, BattlePhase phase, string amount,
            BattleIntentView details, bool locked, bool boss, bool numbered)
        {
            bool changed = ShownHp != enemy.Hp || maxHealth != enemy.MaxHp;
            maxHealth = Mathf.Max(1,enemy.MaxHp);
            if (phase == BattlePhase.PlayerTurn) queuedUntil = 0;
            int slot = enemy.Slot;
            var fight = source?.ItemTarget;
            var turn = fight?.Boss;
            var role = turn?.Role(slot) ?? BossAlly.None;
            string label = enemy.MonsterId switch
            {
                23001 => "트렌트",
                24001 => "흑룡",
                _ => text[3].text
            };
            Name = numbered ? $"{slot+1}번 {label}" : label;
            Locked = locked;
            Aiming = false;
            var forest = fight?.Trees;
            ShowBarrier(forest?.Role(slot)==TreantRole.Husk ? forest.Bark(slot) : slot==0 ? turn?.Shield ?? 0 : 0);
            soulLabel = null;
            if (fight?.Knights is { } order && order.IsSoul(slot))
            {
                int to = order.Fight.Redirect(slot);
                soulLabel = to >= 0 && to != slot ? "엄호 중" : "직격 1회";
            }
            Rows.Configure(boss && slot==0, role, Name, locked, hideGauge: KnightSoul);
            if (changed) ShowHealth(enemy.Hp);
            else text[4].text = predictedLoss>0 ? predictedLabel : HealthLabel;
            if (details) details.Prepare(index,this);
            if (Rows.Compact)
            {
                Rows.Caption("","","",false);
                if (details) details.ShowOrb(index,slot);
                return;
            }

            var condition = fight?.Condition(slot);
            bool stun = condition?.SkipAction == true;
            bool hidden = slot==0 && turn?.Hidden == true;
            var step = stun || hidden ? null : source?.PreviewStep(slot);
            var state = source?.ActiveEffects(slot) ?? default;
            var shoal = stun || hidden ? default : FishmanTell.Read(fight, slot, step, state.interrupted, details);
            if (details) details.Show(index,slot,step,state,shoal);
            if (stun)
            {
                Intent(BattleMark.Stun,"기절","","");
                return;
            }
            if (state.interrupted)
            {
                Intent(BattleMark.Stop,shoal.Caption ?? "시전 차단","","");
                return;
            }
            if (phase is BattlePhase.Won or BattlePhase.Lost ||
                phase == BattlePhase.EnemyTurn && source != null && source.Acted(slot))
            {
                Rows.Caption("","","",false);
                return;
            }
            if (slot > 0 && turn?.Bern == true && fight.Condition(0).SkipAction)
            {
                Intent(BattleMark.Stop, "행동 불가", "", "");
                return;
            }
            if (hidden)
            {
                Intent(BattleMark.Unknown,"행동 미공개","","");
                return;
            }
            if (fight?.Knights is { } knights)
            {
                var n=knights.Fight.State(slot);
                var (title,value)=knights.Tell(slot);
                var mark=BattleIntentView.KnightMark(n);
                if (title.Length==0) Rows.Caption("","","",false);
                else Intent(mark,title,value,n.Body ? "이번턴" : "영혼");
                if (details) details.Knight(index,knights.Hint(slot),knights.Fight,slot,mark);
                return;
            }
            if (fight != null)
            {
                var tree = TreantTell.Read(fight.Trees,slot);
                if (step is { TreeRole: TreantRole.Ward or TreantRole.Husk, Strike:false })
                {
                    bool denied=fight.Trees.SealedCover(slot);
                    Intent(denied ? BattleMark.Seal : step.TreeRole==TreantRole.Ward ? BattleMark.Escort : BattleMark.Shield,
                        tree.Intent,denied ? "" : $"+{step.Action.value}");
                    return;
                }
                if (tree.Intent != null && (step == null || step.Strike))
                {
                    var trees=fight.Trees;
                    BattleMark icon = trees.Interrupted(slot) || trees.Spilt(slot) ? BattleMark.Stop :
                        TreantTurn.Binds(trees.Role(slot)) ? BattleMark.Vine :
                        trees.Healing(slot) ? BattleMark.Heal : step==null ? BattleMark.Stop :
                        step.Action.key==Key.HeavyAttack ? BattleMark.Heavy : BattleMark.Sword;
                    Intent(icon,tree.Intent,step == null ? "" : amount);
                    return;
                }
                if (BossTell.Read(fight,art,slot,out var tell))
                {
                    BossIntent(fight, slot, role, tell);
                    return;
                }
                if (shoal.Caption != null)
                {
                    Intent(shoal.Mark, shoal.Caption, shoal.Amount, shoal.Timing);
                    if (details && shoal.Mark == BattleMark.Heal && step != null && step.Target >= 0 &&
                        details.Recipient(step.Target) is { } ally)
                        details.Healing(index, step.Target, Mathf.Min(step.Action.value, ally.MaxHp - ally.Hp));
                    return;
                }
                if (details && step != null && !step.Strike && step.Action.key == Key.Heal && step.Target >= 0 &&
                    details.Recipient(step.Target) is {} receiver)
                {
                    int gain = Mathf.Min(step.Action.value, receiver.MaxHp-receiver.Hp);
                    Intent(BattleMark.Heal,slot == step.Target ? "자신 회복" : "회복","+"+gain);
                    details.Healing(index,step.Target,gain);
                    return;
                }
            }
            if (source?.ItemTarget.Fish is { } fish && !source.IntentHidden && fish.Hint(enemy.Slot) is string hint) {
                Intent(step?.Strike == true ? BattleMark.Sword : BattleMark.Unknown, hint,
                    fish.ShowStrikeValue(enemy.Slot) ? source.ItemTarget.PreviewDamage(enemy.Slot).ToString() : "");
                return;
            }
            if (step == null)
            {
                if (source == null && !string.IsNullOrEmpty(amount)) Intent(BattleMark.Sword,"공격",amount);
                else Intent(BattleMark.Unknown,"행동 미공개","","");
                return;
            }
            var a = step.Action;
            if (step.Strike)
            {
                bool heavy = step.Actor.Released || a.key == Key.HeavyAttack;
                Intent(heavy ? BattleMark.Heavy : BattleMark.Sword,heavy ? "강공격" : "공격",source.IntentHidden ? "?" : amount);
                return;
            }
            switch (a.key)
            {
                case Key.Defend: Intent(BattleMark.Defense,"방어"); break;
                case Key.Taunt: Intent(BattleMark.Taunt,"도발",a.turns+"턴"); break;
                case Key.Heal: Intent(BattleMark.Heal,"회복"); break;
                case Key.ManaBurn: Intent(BattleMark.Mana,"마나 감소",a.value.ToString()); break;
                case Key.StealGold: Intent(BattleMark.Coin,"골드 탈취"); break;
                case Key.ChargeHeavyAttack: Intent(BattleMark.Charge,"강공격 준비"); break;
                case Key.DamageTakenUp: Intent(BattleMark.Broken,"취약",a.value+"%"); break;
                case Key.AllyDamageUp: Intent(BattleMark.Allies,"아군 강화",a.value+"%"); break;
                case Key.SelfBuff: Intent(BattleMark.Power,"공격 강화",a.value+"%"); break;
                case Key.ReflectBuff: Intent(BattleMark.Mirror,"반사",a.value+"%"); break;
                default: Intent(BattleMark.Unknown,a.displayName); break;
            }
        }

        // 같은 힘으로 모두 적중하는 연타만 묶는다. 첫 타 경감이나 중간 차단이 있으면 실제 예측 합계를 쓴다.
        void BossIntent(MonsterEncounter fight, int slot, BossAlly role, BossTell tell)
        {
            var turn = fight.Boss;
            var glyph = BossSymbol(turn, role, tell);
            string title = tell.Short, value = tell.Value, when = "이번턴";
            if (tell.Short == "화상")
            {
                Intent(glyph, title, value, "이번턴");
                return;
            }
            if (turn.Sleeps(slot, fight.Condition(0)))
            {
                Intent(BattleMark.Stop, "행동 불가", "", "");
                return;
            }
            Aiming = tell.Short == "조준";
            if (Aiming)
            {
                Intent(BattleMark.Target, "조준", "", "준비중");
                return;
            }
            int hits = 1;
            switch (role)
            {
                case BossAlly.FireEgg:
                case BossAlly.AshEgg: when = "다음턴"; value = ""; break;
                case BossAlly.Flame: title = "증폭"; break;
                case BossAlly.Scale: when = "다음턴"; title = "방어"; value = ""; break;
                case BossAlly.Ash: when = "다음턴"; value = "+" + value; break;
                case BossAlly.Roth: title = "찌르기"; glyph = BattleMark.Spear; break;
                case BossAlly.Bram:
                case BossAlly.GreatEcho: title = "낙하"; break;
                case BossAlly.LanceEcho: title = "투창"; break;
                case BossAlly.Ethan: hits = 2; break;
                case BossAlly.BladeEcho:
                    hits = turn.Following(slot, 0, false) < 0 ? 1 : 2;
                    if (turn.Direct == 0) { title = "대기"; value = ""; }
                    break;
                case BossAlly.Ine:
                case BossAlly.StaffEcho:
                    if (value == "0") { title = "회복 대기"; value = ""; }
                    break;
                case BossAlly.None when turn.Move == BossMove.Rain && turn.Rain > 0:
                    title = "불비";
                    hits = turn.Rain;
                    break;
                case BossAlly.None when turn.Move == BossMove.Altar:
                    title = "브레스";
                    break;
                case BossAlly.None when turn.Bern && turn.Move != BossMove.Rally:
                    if (turn.Arm == BernArm.Staff && value == "0")
                    {
                        title = "마나 감시"; value = ""; glyph = BattleMark.Mana;
                    }
                    else if (turn.Arm == BernArm.Sword && turn.Move != BossMove.Draw)
                    {
                        title = "베기";
                        hits = 2;
                    }
                    break;
            }
            if (hits > 1 && int.TryParse(value, out int total) && total > 0 && total % hits == 0 &&
                fight.EqualHits(slot))
                value = $"{total / hits}×{hits}";
            Intent(glyph, title, value, when);
        }

        BattleMark BossSymbol(BossTurn turn,BossAlly role,BossTell tell)
        {
            if (tell.Short=="화상") return BattleMark.Burn;
            if (tell.Short=="방어") return BattleMark.Defense;
            if (tell.Short?.StartsWith("강화")==true) return BattleMark.Power;
            if (tell.Short?.StartsWith("공격")==true) return BattleMark.Sword;
            if (tell.Short is "지휘 중단" or "토템 파괴") return BattleMark.Stop;
            if (role!=BossAlly.None) return role switch
            {
                BossAlly.Flower => BattleMark.Flower,
                BossAlly.Spines => BattleMark.Vine,
                BossAlly.FireEgg or BossAlly.AshEgg => BattleMark.Egg,
                BossAlly.Ember or BossAlly.Flame => BattleMark.Burn,
                BossAlly.Ash => BattleMark.Shield,
                BossAlly.Scale => BattleMark.Defense,
                BossAlly.Thorn => BattleMark.Vine,
                BossAlly.Roth or BossAlly.LanceEcho => BattleMark.Spear,
                BossAlly.GreatEcho or BossAlly.Bram => BattleMark.Heavy,
                BossAlly.StaffEcho or BossAlly.Ine => BattleMark.Heal,
                _ => BattleMark.Sword
            };
            return turn.Move switch
            {
                BossMove.Grove or BossMove.Rally => BattleMark.Allies,
                BossMove.Sap => BattleMark.Flower,
                BossMove.Roots when !turn.Cut => BattleMark.Vine,
                BossMove.Dive or BossMove.Slam or BossMove.Gate or BossMove.Prayer or BossMove.Overlap => BattleMark.Heavy,
                BossMove.Rush or BossMove.Memory or BossMove.Brand => BattleMark.Spear,
                BossMove.Kindle or BossMove.Watch or BossMove.Muster => BattleMark.Staff,
                BossMove.Quake or BossMove.Heat => BattleMark.Burst,
                BossMove.Bark => turn.Direct<2 ? BattleMark.Defense : BattleMark.Broken,
                BossMove.Drain => BattleMark.Drain,
                BossMove.Nest => BattleMark.Egg,
                BossMove.Altar => BattleMark.Burn,
                BossMove.Wing => BattleMark.Wing,
                BossMove.Mirror => turn.Direct==0 ? BattleMark.Mirror : BattleMark.Broken,
                BossMove.Rain => turn.Rain==0 ? BattleMark.Stop : BattleMark.Orb,
                BossMove.Eclipse => BattleMark.Mana,
                _ => tell.Icon==art.heal ? BattleMark.Heal : tell.Icon==art.shield ? BattleMark.Defense :
                    tell.Icon==art.staff ? BattleMark.Staff : tell.Icon==art.sword ? BattleMark.Sword : BattleMark.Next
            };
        }

        void Intent(BattleMark symbol, string title, string value="", string timing="이번턴")
        {
            Symbol = symbol;
            Rect uv = BattleMarkStrip.Tile(symbol);
            panel.SetVector(TileId,new Vector4(uv.x,uv.y,uv.width,uv.height));
            var tone = symbol switch
            {
                BattleMark.Shield or BattleMark.Defense => new Color32(170,218,255,255),
                BattleMark.Stun or BattleMark.Target or BattleMark.Charge => BattleIntentView.Stunned,
                BattleMark.Heal or BattleMark.Stop or BattleMark.Allies or BattleMark.Escort => BattleIntentView.Positive,
                BattleMark.Mirror or BattleMark.Heavy or BattleMark.Taunt => new Color32(255,172,142,255),
                _ => new Color32(255,239,215,255)
            };
            text[0].color = text[2].color = tone;
            text[1].color = timing=="다음턴" ? new Color32(153,222,255,255) :
                timing=="준비중" ? BattleIntentView.Positive : new Color32(238,204,164,255);
            Rows.Caption(timing,title ?? "",value ?? "",true);
        }

        public void Release()
        {
            if (Rows.Marks) Rows.Marks.gameObject.SetActive(false);
            if (text[4])
            {
                text[4].OnPreRenderText -= PositionHealth;
                text[4].richText = originalRichText;
                text[4].margin = Vector4.zero;
            }
            if (frame && frame.material == panel)
            {
                frame.material = null;
                frame.sprite = widget.EnemyLayout?.sprite;
                for (int i = 0; i < 5; i++) text[i].enabled = true;
            }
            if (healthInk)
            {
                if (text[4] && text[4].fontSharedMaterial == healthInk)
                {
                    text[4].fontSharedMaterial = labelSource;
                    text[4].UpdateMeshPadding();
                }
                Object.Destroy(healthInk);
            }
            Object.Destroy(panel);
        }
    }
}
