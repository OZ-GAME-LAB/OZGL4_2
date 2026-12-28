using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class BattleItemCue
    {
        static readonly Color pearl=new Color32(255,247,217,255);
        static readonly Color gold=new Color32(255,185,74,255);
        Rect window;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if(entry==null || gesture==Gesture.None || !isActiveAndEnabled)return;
            window=rectTransform.rect;
            if(reduced || !accepted){
                if(Id!=11034)Glow(vh,center,pitch*.58f,tint,.35f*(1-elapsed/duration));
                return;
            }
            float t=elapsed;
            switch(gesture){
                case Gesture.Shot:Fire(vh,t);break;
                case Gesture.Pulse:case Gesture.Spin:Sequence(vh,t);break;
                case Gesture.Blade:
                    if(InfiniteStrike || Id is 11019 or 11020 or 11021 or 11034)break;
                    if(Id==Gauntlet.Id)Punch(vh,t);
                    else if(Heavy || Dagger)Strike(vh,t);
                    else Slash(vh,t* .198f/ContactAt);
                    break;
                case Gesture.Guard:Block(vh,t);break;
                case Gesture.Cast:Spell(vh,t);break;
                case Gesture.Drink:Pour(vh,t);break;
            }
            if(bound)SignatureLight(vh,t);
            if(bound && Id!=11034 && entry.source.Record.WeaponTier >= 2)
                TierLight(vh, t, entry.source.Record.WeaponTier);
            if(routed)TracePath(vh,t-BranchStart);
            if(gems.Count>0 && bound && t<.54f)DrawRelay(vh,t);
            if(bound)Charges(vh,t);
            if(bound && rewardItem!=null)RewardLight(vh,t-ContactAt);
            if(!InfiniteStrike)ContactFx(vh,t-ContactAt);
        }

        // 가방 안의 무기에 붙는 잔광. 공격 판정·발사 시점·화면 밖 타격 연출과 분리한다.
        void TierLight(VertexHelper vh, float t, int tier)
        {
            bool final = tier == 3;
            float age = t - (gesture == Gesture.Shot ? Launch : ContactAt);
            float pulse = Beat(age, 0, .14f, final ? .245f : .17f);
            if (pulse < .01f) return;
            // 도감의 2티어 은청색과 3티어 금색을 타격 직전부터 구분한다.
            Color ink = final ? new Color32(255,158,47,255) : new Color32(80,192,255,255);
            Vector2 point;
            if (gesture == Gesture.Blade)
            {
                var tr = source.icon.rectTransform;
                Vector2 hand = rectTransform.InverseTransformPoint(tr.TransformPoint(localGrip));
                point = rectTransform.InverseTransformPoint(tr.TransformPoint(localEdge));
                var along = point - hand;
                float axis = Atan2(along.x, along.y) * Rad2Deg;
                float sweep = (strike - windup) * (1 - Step(0, .23f, age));
                if (Dagger)
                {
                    var side = Vector2.Perpendicular(along.normalized) * (.18f * pitch);
                    Ray(vh, point + side, hand + side * .42f, pitch * .076f, ink, pulse);
                    if (final) Ray(vh, point - side, hand - side * .42f, pitch * .064f, gold, pulse);
                }
                else
                {
                    Arc(vh, hand, along.magnitude * .775f, axis + sweep * .92f, axis, 1, pitch * .122f, ink, pulse);
                    if (final)
                        Arc(vh, hand, along.magnitude * .63f, axis + sweep * .72f, axis, 1, pitch * .082f, gold, pulse);
                }
            }
            else if (gesture == Gesture.Shot)
            {
                point = muzzle;
                var side = Vector2.Perpendicular(shotAxis);
                float reach = pitch * (.26f + .51f * Step(-.14f, .12f, age));
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    var wing = point + side * (sign * pitch * .38f);
                    Ray(vh, wing - shotAxis * reach, point, .078f * pitch, ink, pulse);
                    if (final) Ray(vh, wing, point + shotAxis * reach, .055f * pitch, gold, pulse);
                }
            }
            else if (gesture == Gesture.Cast)
            {
                point = SpellFocus();
                float r = pitch * Lerp(.39f, .77f, Step(-.14f, .22f, age));
                for (int i = 0; i < 3; i++)
                {
                    float a = i * 120 + 320 * age;
                    Arc(vh, point, r, a, a + 113, 1, pitch * .115f, ink, pulse);
                    if (final) Star(vh, point + Dir(a) * r, pitch * .20f, gold, pulse, -a);
                }
            }
            else return;
            if (gesture == Gesture.Blade && Heavy && latched) point = impactPoint;
            Star(vh, point, pitch * (final ? .41f : .32f), ink, pulse, final ? 27 : -18);
            if (!final) return;
            float bloom = Peak(-.082f, .035f, .235f, age);
            if (bloom < .01f) return;
            float spread = Ease((age + .055f) / .25f);
            for (int i = 0; i < 5; i++)
            {
                var dir = Dir(72 * i + 24);
                var at = point + dir * (pitch * (.28f + .46f * spread));
                Ray(vh, at, at - dir * (.31f * pitch), .062f * pitch, ink, bloom);
                Glint(vh, at, pitch * .14f, gold, bloom);
            }
        }

        BagItem rewardItem;

        void ShowReward(BagItem reward)
        {
            if(!bound || !accepted || elapsed<ContactAt)return;
            rewardItem=reward;
            if(clips!=null)root.PlayAccent(clips.glint,.46f);
        }

        void RewardLight(VertexHelper vh,float t)
        {
            if(t<0 || t>.44f)return;
            var at=(Vector2)rectTransform.InverseTransformPoint(bag.grid.CellCenter(rewardItem.Position));
            var eye=(Vector2)rectTransform.InverseTransformPoint(source.icon.rectTransform.TransformPoint(Vector3.Lerp(localGrip,localEdge,.79f)));
            var ore=new Color32(157,234,248,255);
            var flash=Beat(t,.055f,.055f,.16f);
            Star(vh,eye,pitch*.28f,ore,flash,31);
            Thread(vh,eye,at,Vector2.up*(pitch*.27f),Step(.09f,.31f,t),Step(.02f,.23f,t),t,ore,.85f*Beat(t,.15f,.15f,.16f),true);
            var glint=Beat(t,.246f,.11f,.183f);
            Halo(vh,at,.45f*pitch,ore,glint*.6f);
            Star(vh,at,pitch*.33f,ore,glint,50+69*t);
        }

        void Punch(VertexHelper vh,float t)
        {
            if(!bound)return;
            var tr=source.icon.rectTransform;
            Vector2 hand=rectTransform.InverseTransformPoint(tr.position);
            Vector2 forward=rectTransform.InverseTransformVector(tr.up);
            var side=Vector2.Perpendicular(forward);
            float strike=Peak(ContactAt-.095f,ContactAt,ContactAt+.13f,t);
            float flare=Peak(ContactAt-.02f,ContactAt+.053f,ContactAt+.28f,t);
            var tip=hand+forward*(artSize.y*.3f);
            for(int i=0;i<4;i++)
            {
                var start=tip+side*((i-1.5f)*pitch*.104f);
                var ink=InfiniteStrike?GauntletEffect.Stone(i):gold;
                Ray(vh,start,start-forward*(pitch*(.62f+.19f*strike)),pitch*.04f,ink,.76f*strike);
                Glint(vh,start+forward*.08f*pitch,pitch*.081f,ink,.74f*flare);
            }
            Glow(vh,tip,pitch*.41f,gold,.5f*flare);
            Star(vh,tip,pitch*.26f,pearl,flare,17);
        }

        void Slash(VertexHelper vh,float t)
        {
            float power=Beat(t,.192f,.105f,.19f);
            float sweep=Ease((t-.082f)/.116f);
            float baseAngle=Atan2(edge.x,edge.y)*Rad2Deg;
            float end=baseAngle-Lerp(windup,strike,sweep);
            float start=baseAngle-Lerp(windup,strike,.72f*Ease((t-.2f)/.23f));
            var icon=source.icon.rectTransform;
            var pivot=(Vector2)rectTransform.InverseTransformPoint(icon.TransformPoint(localGrip));
            var tip=(Vector2)rectTransform.InverseTransformPoint(icon.TransformPoint(localEdge));
            float radius=Vector2.Distance(pivot,tip);
            Glow(vh,center,pitch*.68f,tint,.27f*power);
            var trail=family==Family.Chaos?tint:gold;
            Arc(vh,pivot,radius*1.025f,start,end,1,pitch*.117f,trail,power);
            Arc(vh,pivot,radius*.926f,start,Lerp(start,end,.91f),1,pitch*.037f,pearl,.7f*power);
            Glint(vh,tip,pitch*.18f,tint,power);
            float along=Lerp(.18f,.96f,Ease((t-.067f)/.234f));
            Glint(vh,Vector2.Lerp(pivot,tip,along),.157f*pitch,tint,Beat(t,.225f,.145f,.19f));
            Sparks(vh,pivot+Dir(baseAngle-strike*.51f)*radius*.82f,t-.151f,baseAngle-Sign(strike)*92,85,.83f);
        }

        void Block(VertexHelper vh,float t)
        {
            float flash=Beat(t,.129f,.06f,.193f);
            float scale=Ease((t-.095f)/.33f);
            float radius=pitch*Lerp(.34f,Clamp(artSize.x/pitch*.54f,.55f,1.08f),scale);
            var at=center+Vector2.up*(pitch*.055f);
            Glow(vh,at,radius,tint,.48f*flash);
            float rim=Beat(t,.216f,.11f,.288f);
            for(int i=0;i<2;i++){
                float end=180*i+172*Ease((t-.095f)/.255f);
                Arc(vh,at,radius,end-171,end,1,pitch*.12f,tint,rim);
                Arc(vh,at,radius*.91f,end-144,end-9,1,pitch*.045f,pearl,.63f*rim);
                Glint(vh,at+Dir(end)*radius,pitch*.175f,tint,rim);
            }
            var point=at+new Vector2(.33f,.31f)*pitch;
            Glint(vh,point,pitch*.38f,pearl,flash);
            Sparks(vh,point,t-.108f,34,156,.82f);
            Ward(vh,at,t);
        }

        // 긴 마법 무기는 머리, 책과 구슬은 중심. 회전과 위치 보정까지 적용한 좌표
        Vector2 SpellFocus()
        {
            float head=(family==Family.Magic || ItemLinks.LeavesEcho(entry.source)) && artSize.y>artSize.x*1.45f ? .32f*artSize.y : 0;
            var icon=source.icon.rectTransform;
            var point=(Vector2)rectTransform.InverseTransformPoint(icon.TransformPoint(Vector3.up*head));
            var area=rectTransform.rect;
            float inset=pitch*.31f;
            return new Vector2(Clamp(point.x,area.xMin+inset,area.xMax-inset),
                Clamp(point.y,area.yMin+inset,area.yMax-inset));
        }

        void Spell(VertexHelper vh,float t)
        {
            float charge=Ease(t/.206f);
            float release=Ease((t-.194f)/.311f);
            float power=Beat(t,.194f,.183f,.329f);
            var at=SpellFocus();
            bool curse=family==Family.Weaken;
            if(ItemLinks.LeavesEcho(entry.source))Echo(vh,at,t);
            if(curse)Seal(vh,at,t);
            if(family==Family.Heal || Id==15007)Restore(vh,t);
            Glow(vh,at,pitch*.72f,tint,.47f*power);
            for(int i=0;i<3;i++){
                float end=i*120+(curse?-1:1)*(190*charge+82*release);
                float r=pitch*(.59f-.48f*charge+(curse?.28f:.63f)*release);
                Arc(vh,at,r,end-102,end,.82f,pitch*.1f,tint,power);
                Glint(vh,at+Dir(end,.82f)*r,pitch*.124f,tint,power);
            }
            Glint(vh,at,pitch*.44f,pearl,Beat(t,.205f,.05f,.177f));
            if(curse)Sparks(vh,at,t-.185f,180,107,.73f);
            else if(family==Family.Magic)Sparks(vh,at,t-.185f,0,183,1.06f);
            else Sparks(vh,at,t-.185f,0,360,.94f);
        }

        void Pour(VertexHelper vh,float t)
        {
            var at=center+pitch*new Vector2(.07f,.26f);
            float rise=Ease((t-.15f)/.48f);
            float power=Beat(t,.313f,.207f,.394f);
            Glow(vh,at,pitch*.64f,tint,.46f*power);
            for(int j=0;j<2;j++){
                float end=j*180+rise*262;
                var p=at+Vector2.up*pitch*(rise*.69f-.22f);
                float r=pitch*(.43f-.24f*rise);
                Arc(vh,p,r,end-151,end,.48f,pitch*.09f,tint,.9f*power);
                Glint(vh,p+Dir(end,.48f)*r,pitch*.116f,tint,power);
            }
            Sparks(vh,at,t-.214f,0,84,.92f);
            Restore(vh,t);
        }

        void Sparks(VertexHelper vh,Vector2 at,float t,float direction,float spread,float length)
        {
            for(int i=0;i<14;i++){
                float x=(t-.024f*(i%5))/(.27f+.067f*(i%4));
                if(x<=0 || x>=1)continue;
                float a=direction+spread*(Repeat(.618034f*i,1)-.5f);
                var axis=Dir(a);
                float reach=length*(.47f+.43f*Repeat(.382f*i+.37f,1));
                var p=at+axis*(pitch*reach*(1-Pow(1-x,3)));
                if(gesture!=Gesture.Drink)p.y-=pitch*.34f*x*x;
                float fire=Sin(PI*Pow(x,.63f));
                if(i%3==0)Glint(vh,p,pitch*.062f*fire,tint,fire);
                else Ray(vh,p,p-axis*(pitch*(.17f-.135f*x)),pitch*.024f,tint,fire);
            }
        }

        static Vector2 Dir(float angle,float aspect=1)
            =>new(Sin(angle*Deg2Rad),Cos(angle*Deg2Rad)*aspect);

        // 한 궤적에 밝은 중심선과 빛 번짐을 함께 배치
        void Arc(VertexHelper vh,Vector2 center,float r,float start,float end,float aspect,float width,Color ink,float power)
        {
            if(power<.01f || Abs(end-start)<.01f)return;
            int steps=Max(8,CeilToInt(Abs(end-start)/5));
            for(int i=0;i<=steps;i++){
                float u=(float)i/steps;
                var n=Dir(Lerp(start,end,u),aspect);
                var p=center+n*r;
                float w=width*Sin(PI*u)*(.59f+.71f*u);
                float f=power*Ease(u*1.51f)*(1-Ease((u-.82f)/.18f));
                int k=vh.currentVertCount;
                Vertex(vh,p-n*w,ink,0);
                Vertex(vh,p-n*w*.19f,ink,f*.53f);
                Vertex(vh,p,Color.Lerp(ink,pearl,.88f),f);
                Vertex(vh,p+n*w*.12f,ink,f*.7f);
                Vertex(vh,p+n*w*.54f,ink,0);
                if(i==0)continue;
                for(int j=k;j<k+4;j++){
                    vh.AddTriangle(j-5,j-4,j);
                    vh.AddTriangle(j-4,j+1,j);
                }
            }
        }

        void Glint(VertexHelper vh,Vector2 p,float r,Color ink,float power)
        {
            if(power<.015f)return;
            Glow(vh,p,1.31f*r,ink,.39f*power);
            r*=Sqrt(power);
            var x=Vector2.right*r;var y=Vector2.up*r;
            Ray(vh,p,p+x,r*.16f,pearl,power);
            Ray(vh,p,p-x,r*.16f,pearl,power);
            Ray(vh,p,p+y*.84f,r*.14f,pearl,power);
            Ray(vh,p,p-y*.84f,r*.14f,pearl,power);
        }

        void Ray(VertexHelper vh,Vector2 p,Vector2 tail,float width,Color ink,float power)
        {
            int k=vh.currentVertCount;
            var d=(p-tail).normalized;
            var n=Vector2.Perpendicular(d)*width;
            Vertex(vh,p+d*width,ink,0);
            Vertex(vh,p+n,ink,0);
            Vertex(vh,tail,ink,0);
            Vertex(vh,p-n,ink,0);
            Vertex(vh,p,Color.Lerp(ink,pearl,.47f),power);
            for(int i=0;i<4;i++)vh.AddTriangle(k+i,k+(i+1)%4,k+4);
        }

        void Glow(VertexHelper vh,Vector2 p,float radius,Color ink,float opacity,float mid=.27f)
        {
            if(opacity<.01f)return;
            int first=vh.currentVertCount;
            Vertex(vh,p,ink,opacity);
            for(int j=1;j<=2;j++){
                float r=radius*(j==1?.34f:1);
                for(int i=0;i<24;i++){
                    Vertex(vh,p+Dir(i*15)*r,ink,j==1?opacity*mid:0);
                    int n=first+1+(j-1)*24+i,k=n+(i==23?-23:1);
                    if(j==1)vh.AddTriangle(first,k,n);
                    else{vh.AddTriangle(n-24,k,n);vh.AddTriangle(n-24,k-24,k);}
                }
            }
        }
        void Vertex(VertexHelper vh,Vector2 p,Color ink,float power)
        {
            float border=Min(Min(p.x-window.xMin,window.xMax-p.x),Min(p.y-window.yMin,window.yMax-p.y));
            ink.a=Clamp01(power)*Clamp01(border/Max(1,pitch*.12f));
            vh.AddVert(p,ink,Vector2.zero);
        }
    }
}
