using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using OZGL4.BattleCore;

namespace GameLab.UI
{
    internal sealed partial class BattleGuide
    {
        readonly List<(BagItem weapon,ItemLinks.ProjectilePath path)> shots=new();
        readonly List<RawImage> rays=new();
        readonly List<(int index,int start,int length,Vector2Int direction)> segments=new();
        bool SharedGate=>shots.Count>1 && inspected.source.Record.Effect==EffectKey.Gate;
        TMP_Text passageLabel;
        bool shotsVisible, showPassage, settled;
        float shotStart;

        void PrepareShots(BagItem item,BattlePack pack,int slot,BattlePack.Strike hit)
        {
            if(item.Record.Effect==EffectKey.Gate || item.Record.id is 13021 or ItemLinks.PrismId)
            {
                foreach(var gear in pack.Inventory.Items)
                {
                    var shot=ItemLinks.Shot(pack.Inventory,gear,pack.Captured);
                    if(shot.gate==item || shot.prism==item || shot.crystal==item)shots.Add((gear,shot));
                }
                return;
            }
            if(hit==null || projected==null || hit.path.step==Vector2Int.zero)return;
            foreach(var step in projected.Steps)
            {
                if(step.Item!=item)continue;
                var shot=step.Path;
                shots.Add((item,shot));
                if(shot.gate==null)return;

                // 직격 처치나 상태 상한으로 추가 효과가 없으면 경로만 표시
                var target=projected.Targets[slot];
                var before=pack.Condition(slot);
                var after=target.Condition;
                if(target.Hp==0)return;
                showPassage=shot.Effect switch
                {
                    ItemLinks.Passage.Burn=>after.Burn>before.Burn || after.BurnsLeft>before.BurnsLeft,
                    ItemLinks.Passage.Stagger=>after.Stagger>before.Stagger+hit.stagger,
                    ItemLinks.Passage.Weaken=>after.Weakness>before.Weakness || after.WeakTurns>before.WeakTurns,
                    _=>false
                };
                return;
            }
        }

        void HideShots()
        {
            if(!shotsVisible)return;
            foreach(var ray in rays)if(ray)ray.enabled=false;
            if(passageLabel)passageLabel.enabled=false;
            shotsVisible=false;
        }

        void ReleaseShots()
        {
            foreach(var ray in rays)
            {
                if(!ray)continue;
                Object.Destroy(ray.material);
                Object.Destroy(ray.gameObject);
            }
            rays.Clear();
            if(passageLabel)Object.Destroy(passageLabel.gameObject);
        }

        void PreviewShots(Material style,bool reduced)
        {
            if(!shotsVisible)
            {
                segments.Clear();
                for(int j=0;j<shots.Count;j++)
                {
                    var path=shots[j].path;
                    int length=SharedGate?path.distance:path.length;
                    bool turn=path.bend>0 && path.bend<=length;
                    segments.Add((j,0,turn?path.bend:length,path.step));
                    if(turn)segments.Add((j,path.bend,length-path.bend,path.exit));
                }
                for(int i=0;i<segments.Count;i++)
                {
                    if(i==rays.Count)
                    {
                        var ray=new GameObject("Shot preview",typeof(RectTransform),typeof(CanvasRenderer),typeof(RawImage)).GetComponent<RawImage>();
                        ray.rectTransform.SetParent(grid.content,false);
                        ray.raycastTarget=ray.maskable=false;
                        ray.material=new Material(style);
                        ray.material.EnableKeyword("BAG_FLIGHT");
                        rays.Add(ray);
                    }
                    var seg=segments[i];
                    PlaceShot(rays[i],shots[seg.index].weapon,shots[seg.index].path,seg.start,seg.length,seg.direction);
                }
                shotStart=Time.unscaledTime;
                shotsVisible=true;
                settled=false;
            }
            if(settled)return;
            settled=true;
            float age=Time.unscaledTime-shotStart;
            for(int i=0;i<segments.Count;i++)
            {
                if(!rays[i].enabled)continue;
                var seg=segments[i];
                var path=shots[seg.index].path;
                float duration=.235f+.068f*(SharedGate?path.distance:path.length);
                float t=reduced?1:Mathf.Clamp01(age/duration);
                if(t<1)settled=false;
                float progress=t*(1.15f-.15f*t);
                float along=path.bend>0?Mathf.Clamp01((progress*((SharedGate?path.distance:path.length)+1.06f)-seg.start)/(seg.length+1.06f)):progress;
                rays[i].material.SetVector("_PulseSpec",new Vector4(along,reduced?1:age,seg.direction.x,-seg.direction.y));
                if(showPassage && passageLabel)
                {
                    float crossing=(path.distance+.19f)/(path.length+1.06f);
                    passageLabel.alpha=Mathf.SmoothStep(0,1,Mathf.InverseLerp(crossing-.18f,crossing+.11f,progress));
                }
            }
        }

        void PlaceShot(RawImage ray,BagItem weapon,ItemLinks.ProjectilePath path,int skip,int count,Vector2Int dir)
        {
            ray.enabled=false;
            foreach(var view in grid.Items)
            {
                if(!view.isActiveAndEnabled || view.entry?.source!=weapon)continue;
                var start=path.CellAt(skip)+view.entry.position-weapon.Position;
                var origin=(Vector2)grid.content.InverseTransformPoint(grid.CellCenter(start));
                var delta=new Vector2(dir.x*grid.CellStep.x,-dir.y*grid.CellStep.y);
                var pitch=delta.magnitude;
                // 여러 무기를 한 문에서 볼 때는 입구까지만 연결
                bool shared=SharedGate;
                int distance=path.distance>skip && path.distance<=skip+count ? path.distance-skip : 0;
                var bag=battle.Pack.Inventory;
                int open=0;
                for(int i=1;i<=count;i++)
                    if(bag.ItemAt(path.CellAt(i+skip))==null)open|=1<<i;
                var end=path.CellAt(skip+count+1);
                bool blocked=!shared && (path.bend==0 || skip>0) && bag.IsOpen(end) && bag.ItemAt(end)!=null;
                bool reverse=inspected.source==path.gate;
                var rect=ray.rectTransform;
                rect.SetAsLastSibling();
                rect.localPosition=origin+delta*(count*.5f+.56f);
                rect.localEulerAngles=new Vector3(0,0,Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg);
                rect.sizeDelta=new Vector2(pitch*(count+1.32f),pitch*1.2f);
                ray.material.SetVector("_Flight",new Vector4(count,pitch,blocked?1:0,weapon.Record.Effect==EffectKey.SteelCrossbow?1:0));
                ray.material.SetVector("_GateSpec",new Vector4(showPassage||reverse?distance:0,(int)path.Effect,open,shared?2:reverse?1:0));
                ray.enabled=true;
                if(showPassage && forecast && distance>0)
                    PlacePassage(origin+delta*distance,pitch,path.Effect);
                return;
            }
        }

        void PlacePassage(Vector2 center,float pitch,ItemLinks.Passage effect)
        {
            if(!passageLabel)
            {
                passageLabel=Object.Instantiate(forecast.Caption,grid.content,false);
                passageLabel.name="Passage effect";
                passageLabel.raycastTarget=false;
                passageLabel.enableAutoSizing=false;
                passageLabel.alignment=TextAlignmentOptions.Midline;
                passageLabel.fontStyle=FontStyles.Bold;
                passageLabel.margin=Vector4.zero;
                passageLabel.gameObject.SetActive(true);
            }
            float size=Mathf.Clamp(14.6f*pitch/68,11.8f,15);
            var rect=passageLabel.rectTransform;
            rect.SetAsLastSibling();
            rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f);
            rect.sizeDelta=new Vector2(Mathf.Max(pitch*.96f,size*3.66f),size*1.39f);
            rect.localScale=Vector3.one;
            rect.localPosition=center+Vector2.down*(pitch*.45f-size*.61f);
            passageLabel.fontSizeMax=passageLabel.fontSize=size;
            (string label,Color32 color)=effect switch
            {
                ItemLinks.Passage.Burn=>("화상",new Color32(255,188,115,255)),
                ItemLinks.Passage.Stagger=>("그로기",new Color32(159,230,255,255)),
                _=>("약화",new Color32(155,252,199,255))
            };
            passageLabel.text=label;
            passageLabel.color=color;
            passageLabel.enabled=true;
        }
    }
}
