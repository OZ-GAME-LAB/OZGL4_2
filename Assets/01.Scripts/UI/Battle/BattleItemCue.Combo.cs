using System.Collections.Generic;
using BeatData = OZGL4.BattleCore.BattlePack.ItemBeat;
using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class BattleItemCue
    {
        // readonly Queue<(BagItem item,IReadOnlyList<BagItem> links,ItemLinks.ProjectilePath path,System.Action hit,int echo,int rage,bool fire,int mana,BeatData beat)> chain=new();
        // 차례를 기다리는 장비 연출. point 는 그 장비가 노리는 적의 화면 위치, leg 는 전류가 그 장비로 들어온 구간의 순번, slot 은 노리는 적의 번호다.
        readonly Queue<(BagItem item,IReadOnlyList<BagItem> links,ItemLinks.ProjectilePath path,System.Action hit,int echo,int rage,bool fire,int mana,BeatData beat,Vector3? point,int leg,int slot)> chain=new();
        readonly List<(Vector2 from,Vector2 to)> route=new();
        int chainFrame=-1;
        BagItem chainHead;
        Vector2 shotAxis, muzzle, gateCenter, outgoing;
        float corner;
        Vector2 ShotPoint(float d) => corner>0 && d>corner
            ? muzzle+shotAxis*corner+outgoing*(d-corner) : muzzle+shotAxis*d;
        Vector2 ShotDirection(float d)=>corner>0 && d>=corner ? outgoing : shotAxis;
        float travel, flightTime, passageTime;
        ItemLinks.Passage passage;
        bool bow=>entry.source.Record.Effect==EffectKey.WindBow;
        float Launch=>bow?.26f:.15f;
        int openMask;
        float stride;

        internal BattleBagStatus Indicators {get;set;}

        GauntletEffect growth;
        InventoryLibrary growthArt;
        Vector3? targetPoint;

        // 가방은 입력부터 반응. 실제 타격과 보상은 PlayItem에서 한 번만 전달
        PlayerBattlePresenter swinging;
        internal void BeginSwing(BagItem item, OZGL4.BattleCore.BattlePack.Strike preview, PlayerBattlePresenter actor, int mana)
        {
            if (!isActiveAndEnabled || !bag || bag.Folded) return;
            FinishSequence();
            StartCue(item,preview.links,preview.path,null,0,0,false,mana,preview.beat,actor);
            if (accepted && bound) swinging=actor;
        }

        // 코어에서 첫 무기로 전력이 흐르는 동안 전투 모션을 함께 진행한다.
        int pulseContactFrame = -1;
        // internal void BeginPulse(BagItem core, IReadOnlyList<BagItem> pipes, BagItem first, PlayerBattlePresenter actor)
        internal void BeginPulse(BagItem core, OZGL4.BattleCore.BattlePack.Plan plan, PlayerBattlePresenter actor)
        {
            if (!isActiveAndEnabled || !bag || bag.Folded) return;
            FinishSequence();
            ClearLevels();
            // StartCue(core, pipes, default, null, 0, 0, false, 0);
            StartCue(core, plan.pipes, default, null, 0, 0, false, 0);
            if (!accepted || !bound) return;
            // BuildPath(first);
            currentLegs = plan.legs;
            currentLevels = plan.levels;
            BuildPath(plan.arrivals[0]);
            ScoreBranch();
            swinging = actor;
            BeginWinding(plan.steps[0],actor);
        }

        // 마지막 장비가 발동한 뒤 남은 전류를 벽까지 흘려보내는 연출
        OZGL4.BattleCore.BattlePack drainPack;
        bool draining;
        internal void DrainAfter(OZGL4.BattleCore.BattlePack pack) => currentPack = drainPack = pack;

        // 남은 전류가 지나갈 구간을 만들고 시작했으면 true
        bool BeginDrain()
        {
            if (draining || drainPack == null || chainHead == null || chain.Count > 0 || swinging || reduced || !accepted) return false;
            // 마지막 장비의 타격이 끝나기 전에는 기다린다.
            if (elapsed < BranchStart) return false;
            var ends = drainPack.CurrentEnds;
            drainPack = null;
            if (ends == null || ends.Count == 0) return false;
            var offset = entry.position - entry.source.Position;
            Vector2 Cell(Vector2Int at) => CellPoint(at, offset);
            var path = new List<(Vector2 from, Vector2 to)>();
            foreach (var tail in ends)
            {
                BuildPath(tail.leg, path.Count);
                path.AddRange(route);
                // 벽은 마지막 칸의 가운데에서 반 칸 더 나아간 자리다.
                var edge = Cell(tail.end);
                path.Add((Cell(tail.last), edge + (Cell(tail.end + tail.step) - edge) * .5f));
            }
            route.Clear();
            route.AddRange(path);
            routed = draining = true;
            ScoreBranch();
            return true;
        }

        // 벽까지 흐르는 연출이 아직 남아 있는지 확인한다.
        bool Draining => BeginDrain() || draining && elapsed < BranchStart + (route.Count + 1.5f) * Leg;

        internal void BeforeStrike(InventoryLibrary library, Vector3? target)
        {
            growthArt=library;
            targetPoint=target;
        }

        // 다음에 등록할 장비 연출이 향할 적의 위치를 바꾼다.
        internal void AimAt(Vector3 target)=>targetPoint=target;

        internal void PlayItem(BagItem item,IReadOnlyList<BagItem> links,ItemLinks.ProjectilePath path,
            int echo=0,int rage=0,bool fire=false,int mana=0,BeatData beat=default)
        {
            var hit=waiting;
            waiting=null;
            Indicators?.Capture(item,ref hit);
            // 코어와 룰렛도 실제 타격 시점에 해당 보상만 강조
            if (!isActiveAndEnabled || bag.Folded){hit?.Invoke();return;}
            if(item.Record.id==11016 && Indicators?.StrikeReward is {} reward)
                hit+=()=>ShowReward(reward);
            if(item.Record.id==Gauntlet.Id && Indicators?.StrikeReward==item)
            {
                if(!reduced && growthArt)
                {
                    growth??=new GauntletEffect(root,bag.grid,rectTransform);
                    growth.Arm(item,growthArt,targetPoint,Indicators.Absorbed);
                    hit+=()=>growth?.Land(item,contacts.Count>0 ? contacts[0] : (Vector3?)null);
                }
                else if(clips!=null)hit+=()=>root.PlayAccent(clips.gleam,.46f);
            }
            // 잘린 물약을 빼면서 격자를 다시 그려도 이미 닫힌 날을 처음부터 재생하지 않는다.
            if (swinging && accepted && !bound && beat.cut != null && entry?.source == item)
            {
                foreach (var view in bag.grid.Items)
                {
                    if (!view.isActiveAndEnabled || view.entry?.source != item) continue;
                    bool follow = hover == source;
                    Take(view);
                    if (follow) hover = view;
                    originalOrder = view.transform.GetSiblingIndex();
                    view.transform.SetAsLastSibling();
                    view.Select(true);
                    break;
                }
            }
            if (swinging && accepted && bound && entry.source==item)
            {
                swinging=null;
                signature=beat;
                if(Id==11019)CutAtImpact();
                RefreshLinks(links);
                tint=Accent(Id,tint);
                if (gesture == Gesture.Pulse)
                {
                    chainHead = item;
                    pulseContactFrame = chainFrame = Time.frameCount;
                    // ItemLinks.Trace(CueInventory, item, edge:(from,to)=>predecessors[to]=from);
                }
                consumedEcho=echo;
                spentRage=rage;
                if (echo>0) Indicators?.Spend(item,echo,0);
                if (fire) Ignite();
                elapsed=ContactAt;
                PlayDue(elapsed);
                hit?.Invoke();
                return;
            }
            var key=item.Record.Effect;
            if (pulseContactFrame == Time.frameCount && ItemLinks.Direct(item))
            {
                // 첫 무기만 검격에 맞춰 즉시 표시하고 다음 장비부터 원래 연계 순서를 따른다.
                pulseContactFrame = -1;
                nextLeg = arrival;
                StartCue(item, links, path, hit, echo, rage, fire, mana, beat);
                if (bound && accepted)
                {
                    elapsed = ContactAt;
                    PlayDue(elapsed);
                    Land();
                }
                return;
            }
            // 코어 안의 추첨도 발동 순서에 맞춰 재생
            if (key==EffectKey.BladeWheel && chainHead?.Record.Effect==EffectKey.PulseCore && chainFrame==Time.frameCount)
            {
                // chain.Enqueue((item,links,path,hit,echo,rage,fire,mana,beat));
                chain.Enqueue((item,links,path,hit,echo,rage,fire,mana,beat,targetPoint,arrival,strikeSlot));
                return;
            }
            if (key is EffectKey.PulseCore or EffectKey.BladeWheel)
            {
                FinishSequence();
                if (key==EffectKey.PulseCore) ClearLevels();
                chainFrame=Time.frameCount;
                chainHead=item;
            }
            else if (chainFrame==Time.frameCount && chainHead!=null)
            {
                // chain.Enqueue((item,links,path,hit,echo,rage,fire,mana,beat));
                chain.Enqueue((item,links,path,hit,echo,rage,fire,mana,beat,targetPoint,arrival,strikeSlot));
                return;
            }
            else FinishSequence();
            StartCue(item,links,path,hit,echo,rage,fire,mana,beat);
        }

        void StartCue(BagItem item,IReadOnlyList<BagItem> links,ItemLinks.ProjectilePath path,System.Action hit,int echo,int rage,bool fire,int mana,BeatData beat=default,PlayerBattlePresenter actor=null)
        {
            int leg=nextLeg;
            nextLeg=-1;
            Prepare(item);
            if (!bound){hit?.Invoke();return;}
            active=hit;
            cueLeg=leg;
            signature=beat;
            if(Id==11019 && signature.cut!=null)RememberCut();
            if(Id is 11018 or 11034)source.Parts.Pose(signature,0,1);
            strikeMana=mana;
            if(strikeMana>0 && !reduced)
            {
                infinity??=new GauntletEffect(root,bag.grid,rectTransform);
                infinity.BeginStrike(source.icon,ChargedSnap);
            }
            var key=item.Record.Effect;
            route.Clear();
            // if(key==EffectKey.PulseCore)
            // {
            //     predecessors.Clear();
            //     ItemLinks.Trace(CueInventory,item,edge:(from,to)=>predecessors[to]=from);
            // }
            // else foreach (var link in links)
            // 코어가 지나갈 길은 전투 판정이 넘겨준 구간으로 그린다.
            if(key!=EffectKey.PulseCore)foreach (var link in links)
            {
                foreach(var view in bag.grid.Items)
                {
                    if(!view.isActiveAndEnabled || view.entry.source!=link)continue;
                    if(link.Record.Effect==EffectKey.GamblerDie)diceLink=true;
                    HearLink(link);
                    var pos=(Vector2)rectTransform.InverseTransformPoint(view.icon.transform.position);
                    if (key==EffectKey.BladeWheel) route.Add((center,pos));
                    else gems.Add((pos,LinkInk(link)));
                    break;
                }
            }
            spellbladeSwing = actor && actor.TryGetComponent<PlayerAnimation>(out var anim) && anim.Spellblade;
            Resolve(true,false,true,path);
            if(accepted){
                if(!actor && Id==11034 && targetPoint.HasValue)
                    AimDice(growthArt,targetPoint.Value,null);
                consumedEcho=echo;
                // Indicators?.Spend(item,echo,ContactAt);
                // 캐릭터가 공격하는 장비의 잔향 소모와 점화는 실제로 닿을 때 보여 준다.
                if(!actor)Indicators?.Spend(item,echo,ContactAt);
                spentRage=rage;
                // if(fire)Ignite();
                if(fire && !actor)Ignite();
            }
            // if(reduced || !accepted)Land();
            // 캐릭터가 공격하는 장비는 동작 줄이기에서도 실제로 닿을 때 피해를 보여 준다.
            if(reduced && !actor || !accepted)Land();
        }

        Vector2 PointOf(BagItem item)
        {
            foreach(var view in bag.grid.Items)
                if(view.isActiveAndEnabled && view.entry.source==item)
                    return rectTransform.InverseTransformPoint(view.icon.transform.position);
            return center;
        }

        bool ContinueChain()
        {
            // if(chain.Count==0 || chainHead==null) return false;
            // 지금 공격이 적에게 닿기 전에는 다음 장비로 넘어가지 않는다.
            if(chain.Count==0 || chainHead==null || swinging) return false;
            // if(!routed){BuildPath(chain.Peek().item);ScoreBranch();}
            // if(!routed){BuildPath(chain.Peek().leg);ScoreBranch();}
            // float delay=BranchStart+route.Count*Leg+.046f;
            var peek=chain.Peek();
            bool motion=NeedsMotion(peek.item,peek.slot);
            if(!routed)BuildPath(peek.leg);
            float flow=route.Count*Leg+.046f;
            bool winding = motion && WindDelayedWeapon();
            if(motion && !winding && HoldFlow(flow))return false;
            if(!flowing){flowing=true;ScoreBranch();}
            float delay=BranchStart+flow;
            if(elapsed<(reduced?.14f:delay))return false;
            // 앞선 타격 콜백이 끝난 뒤 전류가 도착한 무기를 한 번만 발동한다.
            if(motion && striker.IsPlayingAction)return false;
            var next=chain.Dequeue();
            routed=flowing=false;
            // 이 장비가 실제로 맞힌 적을 향해 재생한다.
            targetPoint=next.point;
            nextLeg=next.leg;
            // StartCue(next.item,next.links,next.path,next.hit,next.echo,next.rage,next.fire,next.mana,next.beat);
            // 캐릭터가 움직일 수 없으면 가방 연출만으로 피해를 보여 준다.
            strikeFire=next.fire;
            var actor=motion && startStrike(next.item,next.slot,()=>LandStrike(next.item)) ? striker : null;
            if (winding && clockwork) clockwork.ConfirmLink(this,actor);
            StartCue(next.item,next.links,next.path,next.hit,next.echo,next.rage,next.fire,next.mana,next.beat,actor);
            if(actor && accepted && bound)
            {
                swinging=actor;
                chainSwing=true;
                if(Id==11034 && targetPoint.HasValue)AimDice(growthArt,targetPoint.Value,null);
            }
            if(entry==null)FinishSequence();
            return true;
        }

        void Aim(ItemLinks.ProjectilePath path)
        {
            var cell=path.origin+entry.position-entry.source.Position;
            muzzle=rectTransform.InverseTransformPoint(bag.grid.CellCenter(cell));
            Vector2 step=(Vector2)rectTransform.InverseTransformPoint(bag.grid.CellCenter(cell+path.step))-muzzle;
            shotAxis=step.normalized;
            outgoing=new Vector2(path.exit.x,-path.exit.y).normalized;
            corner=step.magnitude*path.bend;
            travel=step.magnitude*(path.length+(path.crystal!=null?.93f:.42f));
            stride=step.magnitude;
            openMask=0;
            for(int i=1;i<=path.length;i++)
                if(CueInventory.ItemAt(path.CellAt(i))==null)openMask|=1<<i;
            flightTime=(bow?.12f:.108f)+(bow?.071f:.059f)*path.length;
            passage=path.Effect;
            gateCenter=ShotPoint(stride*path.distance);
            passageTime=passage==ItemLinks.Passage.None ? 0 : Launch+flightTime*stride*path.distance/travel;
        }

        Color GateTint => passage switch {
            ItemLinks.Passage.Burn=>new Color32(255,125,49,255),
            ItemLinks.Passage.Stagger=>new Color32(98,215,255,255),
            _=>new Color32(128,237,169,255)
        };

        void Fire(VertexHelper vh,float t)
        {
            float draw=Peak(0,Launch,Launch+.073f,t);
            var normal=Vector2.Perpendicular(shotAxis);
            float span=pitch*(entry.source.Record.Effect==EffectKey.WindBow?1.08f:1.23f);
            var pull=muzzle-shotAxis*(pitch*.38f*draw);
            for(int sign=-1;sign<=1;sign+=2)
            {
                var tip=muzzle+normal*span*sign;
                Ray(vh,pull,tip,pitch*.027f,tint,.75f*draw);
                Star(vh,tip,pitch*.16f,tint,draw,8);
            }
            Glow(vh,muzzle,pitch*.48f,tint,.52f*Peak(.055f,Launch,Launch+.154f,t));
            Trail(vh,t,normal);
            if(t<Launch)return;
            float u=Clamp01((t-Launch)/flightTime);
            float pulse=1-Step(Launch+flightTime,Launch+flightTime+.075f,t);
            float age=t-passageTime;
            bool crossed=passage!=ItemLinks.Passage.None && age>=0;
            var ink=crossed?GateTint:bow?tint:new Color32(148,222,255,255);
            if(corner>0){
                float bendTime=t-Launch-flightTime*corner/travel;
                float turn=Peak(-.057f,.027f,.262f,bendTime);
                var knee=ShotPoint(corner);
                Star(vh,knee,pitch*.31f,azure,turn,41);
                for(int j=-1;j<=1;j++){
                    var p=knee+Vector2.Perpendicular(outgoing)*j*.064f*pitch;
                    Ray(vh,p+outgoing*.56f*pitch,p,pitch*.039f,j<0?garnet:j==0?jade:moon,turn);
                }
            }
            if(pulse>.01f)
            {
                float end=travel*u, start=travel*Clamp01((t-Launch-.095f)/flightTime);
                var head=ShotPoint(end);
                var tail=ShotPoint(start);
                var direction=ShotDirection(end);
                normal=Vector2.Perpendicular(direction);
                if(start<corner && end>corner){
                    var knee=ShotPoint(corner);
                    Ray(vh,knee,tail,pitch*.098f,ink,pulse);
                    Ray(vh,knee,tail,pitch*.031f,pearl,pulse);
                    tail=knee;
                }
                Ray(vh,head,tail,pitch*.13f,ink,pulse);
                Ray(vh,head,tail,pitch*.04f,pearl,pulse);
                var back=head-direction*(pitch*.21f);
                Ray(vh,head,back+normal*(pitch*.095f),pitch*.04f,ink,pulse);
                Ray(vh,head,back-normal*(pitch*.095f),pitch*.04f,ink,pulse);
                Star(vh,head,.205f*pitch,ink,pulse,18);
                Halo(vh,head,.33f*pitch,ink,.57f*pulse);
            }
            if(!crossed)return;
            float power=1-Step(.06f,.36f,age);
            Gate(vh,age,ink,power);
            float radius=pitch*(.23f+.34f*Step(0,.29f,age));
            for(int i=0;i<2;i++)
                Orbit(vh,gateCenter,radius,age*530+i*180,153,pitch*.08f,ink,power);
            Glow(vh,gateCenter,pitch*.74f,ink,.58f*power);
            Glint(vh,gateCenter,.48f*pitch,ink,1-Step(.016f,.185f,age));
            for(int j=0;j<6;j++)
            {
                var direction=Axis(j*60+age*86);
                var point=gateCenter+direction*radius*(1.12f+.13f*(j%2));
                Star(vh,point,.128f*pitch,ink,power*(1-.1f*j),j*37);
            }
        }

        void Sequence(VertexHelper vh,float t)
        {
            bool spin=gesture==Gesture.Spin;
            float u=Step(.02f,spin?.49f:.27f,t);
            float power=Peak(.015f,.164f,.62f,t);
            float angle=spin?610f*(1-Pow(1-u,3)):u*164f;
            float r=pitch*(.23f+.22f*u);
            for(int i=0;i<3;i++)
            {
                float a=angle+i*120;
                Orbit(vh,center,r,a,88,.048f*pitch,tint,power);
                Star(vh,center+Axis(a)*r,pitch*.12f,gold,power,a);
            }
            Halo(vh,center,r*1.36f,tint,.54f*power);
            if(spin && route.Count>0){
                var delta=route[0].to-center;
                float facing=Atan2(delta.y,delta.x)*Rad2Deg;
                var axis=Axis(facing-554f*Pow(1-Step(0,.46f,t),2));
                var p=center+axis*(pitch*.56f);
                var back=p-axis*(.164f*pitch);
                for(int side=-1;side<=1;side+=2)
                    Ray(vh,p,back+Vector2.Perpendicular(axis)*(side*.112f*pitch),.053f*pitch,pearl,power);
                Glint(vh,p,.2f*pitch,gold,Peak(.32f,.464f,.61f,t));
            }
        }
    }
}
