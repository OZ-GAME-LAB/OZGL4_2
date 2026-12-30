using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using BeatData=OZGL4.BattleCore.BattlePack.ItemBeat;

namespace GameLab.UI
{
    public sealed partial class BattleItemCue
    {
        BeatData signature;
        ItemMechanism severed;
        bool pocketSeen;
        Vector2 pocketPoint;
        static readonly Color wine=new Color32(184,44,46,255);
        static readonly Color antique=new Color32(218,155,76,255);
        static readonly Color ivoryLight=new Color32(255,234,189,255);
        static readonly Color garnet=new Color32(255,79,54,255);
        static readonly Color azure=new Color32(89,186,255,255);
        static readonly Color jade=new Color32(81,250,175,255);
        static readonly Color moon=new Color32(163,168,255,255);
        static readonly Color coal=new Color32(255,116,37,255);

        static Color StoneInk(int n)=>n switch {1=>azure,2=>gold,3=>garnet,_=>pearl};
        static Color LinkInk(BagItem link) => link.Record.id switch {
            11021=>gold,13015=>new Color32(228,209,255,255),13016=>jade,13017=>coal,13019=>moon,
            13020=>garnet,13021=>new Color32(137,249,255,255),13024=>gold,ItemLinks.PrismId=>azure,
            _=>GemColor(link.Record.Effect)
        };
        Color Accent(int id,Color fallback)=>id switch {
            11018=>signature.face>5?gold:pearl,11019=>signature.cut!=null?garnet:pearl,
            11020=>new Color32(135,213,207,255),11021=>gold,11023 or 11030 or 12010=>coal,
            11024=>StoneInk(signature.stone),11025=>signature.meal switch{
                ItemCategory.Armor=>azure,ItemCategory.Gem=>moon,ItemCategory.Consumable or ItemCategory.Support=>jade,
                _=>new Color32(255,155,54,255)},
            11026=>signature.block>0?coal:fallback,11027 or 12008=>new Color32(184,223,255,255),
            11029=>moon,11031=>signature.layers>0?azure:gold,
            11034=>signature.dice.Grade switch{3=>ivoryLight,2=>antique,1=>new Color32(183,131,92,255),_=>wine},
            _=>fallback
        };

        // 예측 때는 정해지지 않은 결과(홀, 약점 파괴와 보석)를 실제 타격 직전에 받는다.
        void RefreshLinks(IReadOnlyList<BagItem> links)
        {
            if(gesture==Gesture.Pulse || gesture==Gesture.Spin)return;
            gems.Clear();linkAccent=0;
            foreach(var link in links){
                if(link==null)continue;
                HearLink(link);
                if(link.Record.Effect==EffectKey.GamblerDie)diceLink=true;
                gems.Add((PointOf(link),LinkInk(link)));
            }
        }

        void EndSignature()
        {
            if(source && source.parts && source.entry?.source==entry?.source)source.parts.ReleasePose();
            if(severed)severed.ReleasePose();
            HideDice();
            strikeQueued=false;linkAccent=0;
            signature=default;
            pocketSeen=false;
        }

        void RememberCut()
        {
            if(reduced || !remnant || signature.cut==null)return;
            var item=signature.cut;
            pocketSeen=true;
            var coord=ItemLinks.Local(entry.source,1,0)+entry.position-entry.source.Position;
            pocketPoint=rectTransform.InverseTransformPoint(bag.grid.CellCenter(coord));
            remnant.sprite=item.Data.Icon;
            remnant.rectTransform.anchoredPosition=pocketPoint;
            remnant.rectTransform.sizeDelta=Vector2.one*(.82f*pitch);
            remnant.rectTransform.localRotation=Quaternion.Euler(0,0,-90*item.QuarterTurns);
            foreach(var view in bag.grid.Items){
                if(!view.isActiveAndEnabled || view.entry?.source!=item)continue;
                remnant.sprite=view.icon.sprite;
                remnant.rectTransform.sizeDelta=view.icon.rectTransform.rect.size;
                remnant.rectTransform.localRotation=view.icon.rectTransform.localRotation;
                pocketPoint=remnant.rectTransform.anchoredPosition=rectTransform.InverseTransformPoint(view.icon.transform.position);
                break;
            }
            remnant.rectTransform.localScale=Vector3.one;
            remnant.color=Color.white;
        }

        void CutAtImpact()
        {
            if(signature.cut==null || reduced || !remnant)return;
            if(!pocketSeen)RememberCut();
            if(!severed)severed=ItemMechanism.For(remnant);
            remnant.enabled=true;
            severed.Sever(0);
        }

        void MoveSignature(float t,ref float turn,ref Vector2 offset,ref float scale)
        {
            float a=t-ContactAt;
            float load=Beat(t,ContactAt*.55f,ContactAt*.55f,ContactAt*.45f);
            float hit=Beat(a,0,ContactAt*.36f,.146f);
            float recoil=Beat(a,.119f,.108f,.21f);
            switch(Id){
                case 11018:
                    source.Parts.Pose(signature,t,ContactAt);
                    turn+=signature.face>5?-7*load:6*load;
                    break;
                case 11019:
                    turn=-1.8f*load+1.7f*recoil;
                    scale=1-.039f*load+.047f*hit;
                    offset=Rotate(new Vector2(.03f,.04f)*pitch*(hit-load),entry.tilt);
                    source.Parts.Snip(WeaponMotion.Jaw(t,ContactAt));
                    if(signature.cut!=null && a>=0){
                        if(!severed || !remnant.enabled)CutAtImpact();
                        if(severed){
                            float u=Step(0,.264f,a);
                            severed.Sever(u);
                            remnant.color=new Color(1,1,1,1-u);
                        }
                    }
                    break;
                case 11020:case 11021:
                    WeaponMotion.Thrust(t,ContactAt,out turn,out var shift,out scale);
                    if(Id==11021){turn*=.28f;shift*=-1;}
                    else turn*=.49f;
                    offset=pitch*Rotate(shift*(Id==11020?1.9f:1.27f),entry.tilt);
                    break;
                case 11023:
                    turn=-6*load+5*hit-2*recoil;
                    scale=1+.052f*load-.093f*hit+.02f*recoil;
                    offset=Rotate(new Vector2(1,.87f)*pitch*(.087f*hit-.049f*load),entry.tilt);
                    break;
                case 11024:case 11029:
                    turn=Id==11024?6*(load-hit):15*load-13*hit+7*recoil;
                    scale=1-.07f*load+.12f*hit-.036f*recoil;
                    offset=Rotate(Vector2.up*pitch*(.108f*hit-.074f*load),entry.tilt);
                    break;
                case 11030:
                    turn*=.4f;
                    offset+=Rotate(Vector2.up*pitch*(.104f*hit-.102f*load),entry.tilt);
                    break;
                case 11031:
                    if(signature.layers>0)offset.y-=pitch*.052f*signature.layers*hit;
                    break;
                case 11034:
                    turn=0;scale=1;offset=Vector2.zero;
                    source.Parts.Pose(signature,t,ContactAt);
                    CastDice(t);
                    break;
            }
        }

        int linkAccent;
        bool strikeQueued;

        // 한 번의 공격이 보석 여러 개를 켜더라도 보석의 잔향은 하나만 낸다.
        void HearLink(BagItem item)
        {
            int id=item.Record.id;
            if(linkAccent==0 && id is 11021 or 13015 or 13016 or 13017 or 13019 or 13020 or 13021 or 13024)
                linkAccent=id;
        }

        // 홀의 실제 추첨 결과는 캐릭터가 명중한 프레임에 도착한다.
        void SoundAtContact(float now)
        {
            if(!strikeQueued || swinging || now<(reduced?Min(.145f,ContactAt):ContactAt))return;
            strikeQueued=false;
            if(WeaponAudio.HasStrike(Id)){
                int variant=Id==11034 ? signature.dice.Grade : signature.stone;
                var clip=WeaponAudio.Contact(Id,variant);
                float gain=Id switch{
                    11018=>signature.face==3?.37f:.54f,
                    11019=>signature.cut!=null?.82f:.60f,
                    11020=>.54f,11021=>.54f,11023=>.53f,11024=>.57f,
                    11025=>signature.firstMeal?.64f:.43f,
                    11026=>signature.block>0?.61f:.39f,
                    11027=>.49f+.053f*signature.layers,
                    11029=>.69f,11030=>.49f+.08f*signature.layers,
                    11031=>.56f+.08f*signature.layers,
                    11034=>variant switch{0=>.55f,1=>.62f,2=>.65f,_=>.76f},
                    12008=>.49f,12010=>.54f,_=>.5f
                };
                if(clip)root.PlayAccent(clip,gain);
            }
            var s=clips;
            if(s==null)return;
            if(Id==11024 && signature.stone==3)At(now+.042f,s.ember,.17f);
            if(linkAccent!=0){
                var tone=linkAccent switch {
                    11021=>s.bell,13015=>s.gleam,13016=>s.silver,13017=>s.ember,
                    13019=>s.wave,13020=>s.bass,13021=>s.arc,13024=>s.charm,_=>null
                };
                At(now+.081f,tone,linkAccent==13020?.21f:.154f);
            }
        }

        void SignatureSound(ItemSounds s,float hit)
        {
            if(gesture==Gesture.Shot && corner>0 && travel>0)
                At(Launch+flightTime*corner/travel-.025f,s.charm,.25f);
            switch(Id){
                case 11018:
                    if(signature.face!=3)At(hit*.16f,s.silver,.22f);
                    break;
                case 11019:
                    At(.012f,s.latch,.24f);
                    if(signature.cut!=null)At(hit+.048f,s.liquid,.27f);
                    break;
                case 11020:
                    At(hit*.41f,s.chain,.32f);
                    if(signature.bonus>0)At(hit+.069f,s.lockBolt,.22f);
                    break;
                case 11021:At(hit*.68f,s.maul,.19f);break;
                case 11023:
                    At(.013f,s.air,.37f);
                    if(signature.burn>0)At(hit-.015f,s.kindle,.30f);
                    break;
                case 11024:At(.018f,s.charm,.23f);break;
                case 11025:if(signature.firstMeal)At(.01f,s.shadow,.24f);break;
                case 11026:if(signature.block>0)At(hit+.051f,s.buckler,.31f);break;
                case 11027:if(signature.layers>0)At(hit*.39f,s.steel,.10f+.05f*signature.layers);break;
                case 11029:
                    At(.04f,s.ring,.185f);
                    if(signature.splinter>0){At(hit+.033f,s.wave,.27f);At(hit+.114f,s.bell,.164f);}
                    break;
                case 11030:if(signature.layers>0)At(hit-.03f,s.ember,.17f+.07f*signature.layers);break;
                case 11031:if(signature.layers>0)At(hit*.38f,s.buckler,.27f);break;
                case 12008:At(hit+.073f,s.silver,.19f);break;
                case 12010:if(signature.layers>0)At(hit,s.kindle,.26f);break;
                case 11034:
                    int grade=signature.dice.Grade;
                    At(.01f,s.die,.19f);
                    At(hit*.35f,WeaponAudio.Clip("Links"),.238f+.06f*grade);
                    if(grade>1)At(hit+.06f,s.gleam,.166f);
                    if(grade==3){At(hit*.77f,s.brass,.191f);At(hit+.135f,s.ring,.136f);}
                    break;
            }
        }
    }
}
