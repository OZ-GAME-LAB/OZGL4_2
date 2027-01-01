using TMPro;
using UnityEngine;

namespace GameLab.UI
{
    public enum BattleValue { Damage, Hurt, Heal, Block, Status, Mana }

    // The HUD owns the instances and the material. The combat layer supplies the actual result.
    sealed class BattleNumbers
    {
        const int Capacity=12;
        readonly CanvasGroup layer;
        readonly Rect[] nameplates;
        readonly Material ink;
        readonly Entry[] entries=new Entry[Capacity];
        Entry beamGuard;

        sealed class Entry
        {
            public TMP_Text label;
            public BattleValue kind;
            public float time,duration,halfWidth,hold;
            public bool minimal, pulse;
            public Vector2 origin,offset;
            public bool Active=>time<duration;
        }

        // The same fast rise and rebound as the Feel preset, softened for a turn-based HUD.
        static readonly AnimationCurve Rise=Curve(0,0,.16f,.66f,.44f,.9f,1,1);
        static readonly AnimationCurve Strike=Curve(0,.66f,.105f,1.25f,.25f,.95f,.4f,1.026f,1,.955f);
        static readonly AnimationCurve Hurt=Curve(0,.8f,.08f,1.18f,.2f,1,1,1);
        static readonly AnimationCurve Gain=Curve(0,.9f,.14f,1.04f,.3f,1,1,1);
        static AnimationCurve Curve(params float[] pairs)
        {
            var keys=new Keyframe[pairs.Length/2];
            for(int i=0;i<keys.Length;i++)keys[i]=new Keyframe(pairs[2*i],pairs[2*i+1]);
            return new AnimationCurve(keys);
        }

        public BattleNumbers(CanvasGroup parent,TMP_Text source,TMP_FontAsset font,Rect[] occupied)
        {
            layer=parent;
            nameplates=occupied;
            layer.alpha=0;
            layer.interactable=layer.blocksRaycasts=false;
            ink=new Material(font.material){name="Battle ink",hideFlags=HideFlags.HideAndDontSave};
            ink.SetColor("_OutlineColor",new Color32(24,15,16,250));
            ink.SetFloat("_OutlineWidth",.122f);
            ink.SetFloat("_FaceDilate",.155f);
            ink.EnableKeyword("UNDERLAY_ON");
            ink.SetColor("_UnderlayColor",new Color32(17,10,11,221));
            ink.SetFloat("_UnderlayOffsetY",-.51f);
            ink.SetFloat("_UnderlayDilate",.17f);
            ink.SetFloat("_UnderlaySoftness",.32f);
            source.gameObject.SetActive(false);
            source.font=font;
            source.fontSharedMaterial=ink;
            source.enableVertexGradient=true;
            source.enableAutoSizing=false;
            source.raycastTarget=false;
            source.alignment=TextAlignmentOptions.Midline;
            source.characterSpacing=-1.6f;
            source.textWrappingMode=TextWrappingModes.NoWrap;
            source.richText=true;
            source.UpdateMeshPadding();
            for(int i=0;i<entries.Length;i++)
                entries[i]=new Entry{label=i==0?source:Object.Instantiate(source,layer.transform,false)};
        }

        Entry Rent()
        {
            var oldest=entries[0];
            foreach(var entry in entries){
                if(!entry.Active)return entry;
                if(entry.time>oldest.time)oldest=entry;
            }
            return oldest;
        }

        // Fan successive hits away from the same target without moving any existing numbers.
        Vector2 Offset(Entry next)
        {
            float half=next.halfWidth;
            var bounds=((RectTransform)layer.transform).rect;
            // 같은 곳의 연타는 세 개씩 펼친다. 명패를 지날 때만 옆 칸을 더 쓴다.
            float stride=Mathf.Max(75f,half*2+13f);
            float direction=next.origin.y-3*84f < -bounds.height+48f ? 1f : -1f;
            for(int row=0;row<4;row++){
                for(int column=0,usable=0;column<5 && usable<3;column++){
                    int slot=column switch { 1=>-1, 2=>1, 3=>-2, 4=>2, _=>0 };
                    var pos=next.origin+new Vector2(slot*stride,row*84f*direction);
                    if(pos.x<half || pos.x>bounds.width-half || pos.y < -bounds.height+30 || pos.y > -30)continue;
                    bool free=true;
                    if(next.kind==BattleValue.Damage){
                        // 위로 48, 바깥으로 13만큼 움직이는 전체 경로를 확인한다.
                        var travel=Rect.MinMaxRect(pos.x-half-13,pos.y-26,pos.x+half+13,pos.y+74);
                        foreach(var plate in nameplates)
                            if(plate.width>0 && travel.Overlaps(plate)){ free=false; break; }
                    }
                    if(!free)continue;
                    usable++;
                    foreach(var other in entries){
                        if(other==next || !other.Active)continue;
                        var delta=other.origin+other.offset-pos;
                        if(Mathf.Abs(delta.y)<62.4f && Mathf.Abs(delta.x)<half+other.halfWidth){free=false;break;}
                    }
                    if(free)return pos-next.origin;
                }
            }
            return Vector2.zero;
        }

        // 피해량만 뜰 때는 원래 문자열을 그대로 쓴다. 수치가 섞이면 부호와 숫자는 같은 크기로 남긴다.
        static string FormatWords(string text,ref float size)
        {
            bool letters=false, digits=false;
            foreach(char c in text){
                if(c=='<')return text;
                if(char.IsLetter(c))letters=true;
                if(char.IsDigit(c))digits=true;
            }
            if(!letters)return text;
            int smaller=Mathf.RoundToInt(size*5f/6f);
            if(!digits){
                size=smaller;
                return text;
            }
            return System.Text.RegularExpressions.Regex.Replace(text,@"\p{L}+(?: +\p{L}+)*",$"<size={smaller}>$0</size>");
        }

        public void Show(BattleValue kind,string text,Vector2 at,bool minimal,Color tint,float fontSize=0,float hold=0,int pulse=0)
        {
            if(string.IsNullOrEmpty(text))return;
            // 연속 방어는 한 자리에 횟수만 갱신한다. 마지막 방어 이후부터 서서히 지운다.
            bool guard=kind==BattleValue.Block && pulse>0;
            var e=guard && beamGuard is {Active:true,kind:BattleValue.Block,pulse:true} ? beamGuard : Rent();
            e.kind=kind;e.origin=at;e.minimal=minimal;
            e.time=0;
            if(kind==BattleValue.Status && hold==0)hold=.57f;
            e.hold=hold;
            e.duration=kind switch {BattleValue.Heal or BattleValue.Mana=>1f,BattleValue.Damage=>.78f,_=>.72f};
            e.pulse = pulse > 0;
            if(guard){
                beamGuard=e;
                e.minimal=true;
                e.duration=.43f;
            }
            else if(e.pulse) e.duration = minimal ? .12f : .31f;
            e.duration+=hold;
            Color high=kind switch {
                BattleValue.Heal=>new Color32(209,255,229,255), BattleValue.Block=>new Color32(245,248,255,255),
                BattleValue.Mana=>new Color32(219,249,255,255), BattleValue.Status=>tint,_=>new Color32(255,246,217,255)};
            Color low=kind switch {
                BattleValue.Damage=>new Color32(242,205,140,255), BattleValue.Hurt=>new Color32(246,108,83,255),
                BattleValue.Mana=>new Color32(87,164,255,255),
                BattleValue.Heal=>new Color32(102,221,165,255),BattleValue.Block=>new Color32(114,184,234,255),_=>tint};
            var label=e.label;
            float size=fontSize>0 ? fontSize : kind switch {BattleValue.Damage=>40, BattleValue.Hurt=>36, _=>24};
            if(kind!=BattleValue.Damage && (kind!=BattleValue.Hurt || fontSize>0))text=FormatWords(text,ref size);
            label.fontSize=size;
            label.colorGradient=new VertexGradient(high,high,low,low);
            if(guard)label.SetText(text,pulse);
            else label.text=text;
            label.gameObject.SetActive(true);
            label.transform.SetAsLastSibling();
            e.halfWidth=label.preferredWidth*.55f+6f;
            int lane = (pulse - 1) % 3;
            e.offset = guard ? new Vector2(-82,98) :
                e.pulse ? new Vector2(-42 - 51 * lane, 15 + lane * 6) : Offset(e);
            layer.transform.SetAsLastSibling();
            layer.alpha=1;
            Draw(e);
        }

        static void Draw(Entry e)
        {
            // 이름을 읽는 동안만 정지한다. 뜨고 사라지는 속도와 다른 피해 숫자의 리듬은 유지한다.
            float pause=Mathf.Clamp(e.time-.27f,0,e.hold);
            float r=(e.time-pause)/(e.duration-e.hold);
            bool hit=e.kind==BattleValue.Damage,hurt=e.kind==BattleValue.Hurt,heal=e.kind is BattleValue.Heal or BattleValue.Mana;
            float y=hit||hurt?Rise.Evaluate(r):heal?Mathf.SmoothStep(0,1,r):1-Mathf.Pow(1-r,3);
            float direction=e.offset.x<0?-1:1;
            float x=hit?13*direction*Mathf.Sin(r*Mathf.PI*.5f):0;
            float alpha=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(hit?.48f:heal?.64f:.57f,1,r));
            var t=e.label.rectTransform;
            var travel = e.pulse ? new Vector2(-16*r, 109*r + 14*Mathf.Sin(Mathf.PI*r))
                : new Vector2(x,(hit?48:heal?40:28)*y);
            t.anchoredPosition=e.origin+e.offset+(e.minimal?Vector2.zero:travel);
            t.localScale=Vector3.one*(e.minimal?1:(hit?Strike:hurt?Hurt:Gain).Evaluate(r));
            t.localRotation=hit&&!e.minimal?Quaternion.Euler(0,0,direction*5*(1-Mathf.SmoothStep(0,1,r*2))):Quaternion.identity;
            e.label.color=new Color(1,1,1,alpha);
        }

        public void Tick(float dt)
        {
            if(layer.alpha==0)return;
            bool any=false;
            foreach(var e in entries){
                if(!e.Active)continue;
                e.time += e.pulse ? Time.deltaTime : dt;
                if(!e.Active){e.label.gameObject.SetActive(false);continue;}
                Draw(e);any=true;
            }
            if(!any)layer.alpha=0;
        }

        public void Clear()
        {
            foreach(var e in entries){
                e.time=e.duration;
                if(e.label)e.label.gameObject.SetActive(false);
            }
            layer.alpha=0;
        }

        public void Release()=>Object.Destroy(ink);
    }
}
