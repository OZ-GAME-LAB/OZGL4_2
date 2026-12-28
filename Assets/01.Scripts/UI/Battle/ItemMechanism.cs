using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Sprites;
using OZGL4.BattleCore;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    // 아이콘의 회전·마스크·강화 재질을 유지한다. 주사위는 3D를 쓸 수 없는 환경에서만 도판으로 표시한다.
    [DisallowMultipleComponent]
    internal sealed class ItemMechanism : BaseMeshEffect
    {
        enum Mode { Plain, Faces, Knife, Shears, Halves, Charge }
        Mode mode;
        Image icon;
        Sprite art;
        BagItem owner;
        int turn, face, from, stacks;
        float changed, roll=1, flip=1, pulse, angle, cut=-1, time, contact;
        bool casting, reducedDice;
        BattlePack.Dice dice;
        Color glow;
        WagerMark mark;
        internal Texture DiceImage => mode==Mode.Faces && mark && mark.isActiveAndEnabled ? mark.texture : null;
        internal bool Rolling => mode==Mode.Faces && !casting && roll<.79f;

        internal static ItemMechanism For(Image image)
        {
            if(!image.TryGetComponent<ItemMechanism>(out var p))p=image.gameObject.AddComponent<ItemMechanism>();
            p.icon=image;
            return p;
        }

        internal void Restore()
        {
            if(!icon)return;
            if(mark)mark.enabled=false;
            if(art)icon.overrideSprite=null;
            art=null;
            owner=null; mode=Mode.Plain;
            turn=face=from=stacks=0; angle=pulse=0;flip=roll=1;
            dice=default;cut=-1;casting=false;
            icon.SetVerticesDirty();
        }

        internal void ReleasePose()
        {
            if(mode==Mode.Halves || mode==Mode.Shears){Restore();return;}
            if(!casting)return;
            casting=false;
            roll=flip=1;
            icon.SetVerticesDirty();
        }

        internal void Pose(BattlePack.ItemBeat beat,float t,float at)
        {
            if(beat.dice.red>0 && mode==Mode.Faces){
                if(mark && mark.enabled && !reducedDice)mark.Draw(t,false,true,at);
                dice=beat.dice;
                roll=1;time=t;contact=at;
            }else if(beat.face>0 && mode==Mode.Knife){
                face=beat.face;
                flip=1;
            }else return;
            casting=true;
            icon.SetVerticesDirty();
        }

        internal void Snip(float degrees)
        {
            angle=degrees;mode=Mode.Shears;casting=true;
            icon.SetVerticesDirty();
        }

        internal void Sever(float progress)
        {
            cut=Clamp01(progress);mode=Mode.Halves;
            icon.SetVerticesDirty();
        }

        internal void Observe(BagEntry entry,BattlePack pack,bool busy,bool reduced)
        {
            bool fresh=owner!=entry.source;
            if(fresh){Restore(); owner=entry.source;}
            if(casting || (busy && !fresh))return;
            float now=Time.unscaledTime;
            var id=owner.Record.id;
            int revision=id==11034 ? pack.WagerRoll : pack.RollTurn;
            bool next=fresh || turn!=revision;
            turn=revision;
            if(id==11034 && entry.faces && pack.Wager.red>0){
                mode=Mode.Faces;
                if(next || dice.red!=pack.Wager.red || dice.ivory!=pack.Wager.ivory){
                    dice=pack.Wager; changed=now; roll=-1;
                    if(!mark)mark=WagerMark.Create(icon);
                    if(!mark.Bind(entry,dice))mark.enabled=false;
                    art=entry.faces;
                    icon.overrideSprite=art;
                }
                reducedDice=reduced;
                float u=reduced?1:Clamp01((now-changed)/.46f);
                if(roll!=u){roll=u; icon.SetVerticesDirty();}
                if(mark && mark.enabled)mark.Draw(now-changed,reduced);
            }
            else if(id==11018 && pack.DaggerFace>0){
                mode=Mode.Knife;
                if(next || face!=pack.DaggerFace){
                    from=face;face=pack.DaggerFace;
                    changed=now;flip=-1;
                    art=(face is 4 or 6 || face==3 && from is 4 or 6)?entry.faces:null;
                    icon.overrideSprite=art;
                }
                float u=reduced || from==0 || face==3 || from==3 || (from>5)==(face>5)?1:Clamp01((now-changed)/.286f);
                if(flip!=u){flip=u;icon.SetVerticesDirty();}
            }
            else{
                int count=id switch {11030 or 12010=>pack.Heat,11031=>pack.Counter,_=>pack.Charged(owner)?1:0};
                if(!fresh && count==0 && stacks==0)return;
                if(count!=stacks){
                    changed=now;stacks=count;
                    glow=id switch{
                        13016=>new Color(.23f,1,.57f),13019=>new Color(.5f,.7f,1),13020=>new Color(1,.12f,.2f),
                        11030 or 12010=>new Color(1,.33f,.03f),11031=>new Color(.58f,.84f,1),_=>new Color(1,.77f,.24f)
                    };
                }
                mode=count>0?Mode.Charge:Mode.Plain;
                pulse=reduced?.3f:.5f+.5f*Cos((now-changed)*4.9f);
                icon.SetVerticesDirty();
            }
        }

        VertexHelper dst;
        Vector4 uv;
        Color ink;
        Vector2 box;

        public override void ModifyMesh(VertexHelper vh)
        {
            if(!IsActive() || !icon || mode==Mode.Plain || vh.currentVertCount==0)return;
            var sprite=icon.overrideSprite;
            if(!sprite)return;
            dst=vh;
            uv=DataUtility.GetOuterUV(sprite);
            ink=icon.color;
            box=icon.rectTransform.rect.size;
            vh.Clear();
            switch(mode){
                case Mode.Faces:if(!mark || !mark.enabled)Dice();break;
                case Mode.Knife:Knife();break;
                case Mode.Shears:Scissors();break;
                case Mode.Halves:Halves(sprite);break;
                case Mode.Charge:
                    var size=Fit(sprite);
                    var halo=ink*glow;
                    halo.a*=.19f+.11f*pulse+.08f*stacks;
                    float spread=1.045f+.03f*pulse;
                    Quad(Vector2.zero,size*spread,0,full,halo);
                    Quad(Vector2.zero,size,0,full,ink);
                    break;
            }
            dst=null;
        }

        static readonly Rect full=new(0,0,1,1);
        Vector2 Fit(Sprite s)
        {
            Vector2 sz=s.rect.size;
            return sz*Min(box.x/sz.x,box.y/sz.y);
        }

        void Add(Vector2 p,float x,float y,Color tint)
        {
            dst.AddVert(p,tint,new Vector2(Lerp(uv.x,uv.z,x),Lerp(uv.y,uv.w,y)));
        }

        void Quad(Vector2 mid,Vector2 size,float degrees,Rect src,Color tint)
        {
            int k=dst.currentVertCount;
            var x=WeaponMotion.Turn(new Vector2(size.x*.5f,0),degrees);
            var y=WeaponMotion.Turn(new Vector2(0,size.y*.5f),degrees);
            Add(mid-x-y,src.xMin,src.yMin,tint);
            Add(mid-x+y,src.xMin,src.yMax,tint);
            Add(mid+x+y,src.xMax,src.yMax,tint);
            Add(mid+x-y,src.xMax,src.yMin,tint);
            dst.AddTriangle(k,k+1,k+2);dst.AddTriangle(k+2,k+3,k);
        }

        void Knife()
        {
            float a=(face>5?180:0)+(flip<1?180*(1-SmoothStep(0,1,flip)):0);
            if(face==3)ink*=new Color(.73f,.73f,.74f,.89f);
            var dims=Fit(icon.overrideSprite);
            float r=Abs(Cos(a*Deg2Rad)),s=Abs(Sin(a*Deg2Rad));
            float fit=Min(1,box.x/(r*dims.x+s*dims.y));
            Quad(Vector2.zero,dims*fit,a,full,ink);
        }

        static Rect Tile(int row,int col) => new((col+.006f)/8,(row+.006f)/2,.988f/8,.988f/2);
        void Dice()
        {
            float cell=Min(box.x*.5f,box.y);
            WeaponMotion.Die PoseAt(int s) => casting ? WeaponMotion.Toss(s,dice.Grade,time,contact) : WeaponMotion.Roll(s,roll);
            var a=PoseAt(-1);var b=PoseAt(1);
            var axis=b.position-a.position;
            float d=axis.magnitude;
            if(d>.46f){
                float span=Max(.25f,d-.58f*Min(a.scale,b.scale));
                Quad((a.position+b.position)*(.5f*cell),new Vector2(span,.37f)*cell,Atan2(axis.y,axis.x)*Rad2Deg,Tile(roll<1 || !casting && dice.Grade==0?0:1,6),ink);
            }
            if(a.scale<b.scale){Cube(a,1,dice.red,cell);Cube(b,0,dice.ivory,cell);}
            else {Cube(b,0,dice.ivory,cell);Cube(a,1,dice.red,cell);}
        }

        void Cube(WeaponMotion.Die p,int row,int value,float cell)
        {
            int col=Clamp(value-1,0,5);
            if(roll<.74f && !casting){
                int step=FloorToInt(roll*14);
                col=step%3==1 ? 7 : (col+step+row*3+1)%6;
            }
            float r=p.angle*Deg2Rad;
            float size=cell*WeaponMotion.FaceSize*p.scale;
            float limit=Min(.5f*box.x-Abs(p.position.x*cell),.5f*box.y-Abs(p.position.y*cell));
            size=Max(0,Min(size,2.12f*limit/(Abs(Cos(r))+Abs(Sin(r)))));
            Quad(p.position*cell,Vector2.one*size,p.angle,Tile(row,col),ink);
        }

        // 원화의 손잡이와 황동 축은 고정하고 두 날만 축을 중심으로 회전한다.
        void Scissors()
        {
            float unit=Min(box.x,box.y)/512;
            Vector2 pivot=new(-136,-86);
            void Piece(float left,float top,float w,float h,float a){
                var p=new Vector2(left+w*.5f-256,256-top-h*.5f);
                var mid=pivot+WeaponMotion.Turn(p-pivot,a);
                Quad(mid*unit,new Vector2(w,h)*unit,a,new Rect(left/512,1-(top+h)/512,w/512,h/512),ink);
            }
            Piece(79,0,87,318,-angle);
            Piece(159,303,353,72,angle);
            Piece(0,317,160,195,0);
            Piece(160,375,37,137,0);
            Piece(92,317,55,49,0);
        }

        void Halves(Sprite sprite)
        {
            var size=Fit(sprite);
            float p=1-Pow(1-cut,2);
            for(int i=-1;i<=1;i+=2){
                float u=i>0?.5f:0;
                var d=new Vector2(i*(.25f+.29f*p),-.21f*cut*cut+i*.068f*p);
                Quad(Vector2.Scale(d,size),new Vector2(.5f*size.x,size.y),-i*p*29,new Rect(u,0,.5f,1),ink);
            }
        }
    }
}
