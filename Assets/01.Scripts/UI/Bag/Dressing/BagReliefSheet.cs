using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    public sealed partial class TalkingBag
    {
        // The leather, brass mounts and this relief sample the same deformation.
        internal BagDeformation FittingPose=>leather;
    }

    internal sealed class BagReliefSheet : MaskableGraphic
    {
        TalkingBag bag;
        Texture sheet;
        BagRelief.Panel panel;
        public override Texture mainTexture=>sheet ? sheet : Texture2D.whiteTexture;
        internal static BagReliefSheet Spawn(TalkingBag bag,Material finish,Texture tex,BagRelief.Panel panel,string design)
        {
            var go=new GameObject("Moving inlay",typeof(RectTransform),typeof(CanvasRenderer));
            var rt=(RectTransform)go.transform;
            rt.SetParent(bag.rig,false);
            rt.SetAsFirstSibling();
            rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(0,1);
            rt.sizeDelta=new Vector2(480,691.2f);
            rt.anchoredPosition=Vector2.zero;
            var art=go.AddComponent<BagReliefSheet>();
            art.raycastTarget=false;
            art.bag=bag;art.panel=panel;art.design=design;
            art.sheet=tex;art.material=finish;
            return art;
        }

        // Each cap follows the physical edge of a feather, bell, volute, gem, or ribbon.
        // Profiles are in inventory coordinates (distance from centre, drop past the welt).
        string design;
        internal float spread;
        static readonly Vector2[] Closed={
            new(0f,2f),new(180f,1f),new(190f,9f),new(202f,5f),new(213f,24f),new(229f,38f),
            new(248f,65f),new(260f,87f),new(298f,85f),new(384f,87f)};
        static readonly Vector2[] Curtain={
            new(0,1),new(198,1),new(203,2),new(206,9),new(216,15),new(226,30),
            new(244,34),new(260,43),new(272,64),new(286,97),new(356,97)};
        static readonly Vector2[] Veil={
            new(0f,1.7f),new(153f,1.5f),new(160f,2.6f),new(173f,3.2f),new(177f,9f),
            new(184f,17f),new(192f,21f),new(201f,25f),new(213f,36f),new(231f,43f),
            new(242f,40f),new(249f,37f),new(258f,34f),new(286f,30f),new(384f,32f)};
        static readonly Vector2[] Wing={
            new(0f,2f),new(174f,1f),new(187f,11f),new(196f,28f),new(205f,34f),new(217f,43f),
            new(224f,53f),new(233f,63f),new(244f,70f),new(263f,75f),new(287f,82f),new(311f,92f),
            new(330f,80f),new(384f,71f)};
        static readonly Vector2[] Raven={
            new(0f,2f),new(179f,4f),new(189f,8f),new(198f,22f),new(207f,46f),new(215f,58f),
            new(222f,53f),new(230f,49f),new(238f,48f),new(250f,51f),new(264f,57f),new(276f,67f),
            new(297f,79f),new(384f,76f)};
        static readonly Vector2[] Scroll={
            new(0f,2f),new(179f,1f),new(187f,8f),new(193f,13f),new(201f,18f),new(207f,29f),
            new(224f,32f),new(242f,30f),new(254f,32f),new(259f,35f),new(267f,72f),new(279f,77f),
            new(292f,71f),new(306f,63f),new(384f,64f)};
        static readonly Vector2[] Orbit={
            new(0f,2f),new(179f,1f),new(188f,9f),new(193f,30f),new(198f,56f),new(208f,70f),
            new(218f,78f),new(228f,74f),new(237f,69f),new(248f,58f),new(251f,53f),new(260f,55f),
            new(266f,61f),new(276f,79f),new(384f,78f)};
        static readonly Vector2[] Curl={
            new(0f,2f),new(179f,1f),new(184f,8f),new(190f,12f),new(200f,15f),new(210f,31f),
            new(223f,42f),new(231f,47f),new(234f,34f),new(241f,42f),new(247f,48f),new(257f,52f),
            new(270f,57f),new(277f,61f),new(288f,67f),new(297f,74f),new(304f,83f),new(307f,91f),
            new(310f,96f),new(312f,99f),new(325f,103f),new(384f,108f)};
        static readonly Vector2[] Bow={
            new(0f,2f),new(180f,1f),new(185f,10f),new(195f,18f),new(207f,38f),new(216f,47f),
            new(223f,50f),new(230f,36f),new(236f,28f),new(241f,21f),new(248f,52f),new(253f,71f),
            new(264f,75f),new(283f,114f),new(294f,150f),new(299f,159f),new(306f,132f),new(310f,119f),
            new(319f,107f),new(329f,109f),new(345f,121f),new(384f,119f)};

        struct Line
        {
            public float x,u,cover,drop,rim;
        }
        Line[] ribs;
        static float Trace(Vector2[] path,float d)
        {
            for(int i=1;i<path.Length;i++){
                Vector2 b=path[i];
                if(b.x<d)continue;
                Vector2 a=path[i-1];
                return a.y+(b.y-a.y)*(d-a.x)/(b.x-a.x);
            }
            return path[path.Length-1].y;
        }
        void Bind(float x0, float width)
        {
            // The centre never crosses the seam. Only the shaped edges need fine sampling.
            var levels=new System.Collections.Generic.List<float>();
            float edge=width*.5f;
            for(float d=0;d<edge;d+=d<166?12:d<340?(design=="witch"?2:3):16)levels.Add(d);
            levels.Add(edge);
            int mid=levels.Count-1;
            ribs=new Line[2*mid+1];
            for(int i=0;i<ribs.Length;i++){
                float d=levels[Mathf.Abs(i-mid)];
                float x=240+(i<mid?-d:d);
                var path=design switch{
                    "theatre"=>Curtain,"hour"=>Veil,"light"=>Wing,"dark"=>Raven,"myth"=>Scroll,"cosmos"=>Orbit,
                    _=>i<mid?Curl:Bow
                };
                float drop=Trace(path,d);
                ribs[i]=new Line{x=x,u=(x-x0)/width,cover=design=="light"?Trace(Closed,d):drop,
                    drop=drop,rim=Mathf.SmoothStep(0,1,(d-152)/37)};
            }
        }

        protected override void OnPopulateMesh(VertexHelper m)
        {
            m.Clear();
            if(!bag||!sheet||bag.FittingPose==null)return;
            var pose=bag.FittingPose;
            float fold=pose.Fold;
            var v=panel.window;
            float d=panel.density;
            float x0=v.x/d+panel.left,y0=v.y/d+panel.top;
            float width=v.width/d,full=v.height/d;
            float seam=pose.BodyTop,hem=seam+TalkingBag.FoldTravel;
            Color32 dye=color;
            // Bern rolls the lining and retracts each pane at its own hinge in the relief pass.
            if(fold<.002f||design=="bern"){
                const int columns=56;
                int rows=Mathf.CeilToInt(full/9);
                for(int y=0;y<=rows;y++){
                    float t=y/(float)rows;
                    float py=y0+full*t;
                    for(int x=0;x<=columns;x++){
                        float u=x/(float)columns;
                        Vector2 pt=pose.Warp(new Vector2(x0+u*width,py));
                        m.AddVert(new Vector3(pt.x,-pt.y),dye,new Vector2(u,1-t));
                        if(x!=0&&y!=0)Join(m,columns);
                    }
                }
                return;
            }
            if(ribs==null)Bind(x0,width);
            float contact=Mathf.SmoothStep(0,1,fold/34);
            float tucked=Mathf.SmoothStep(0,1,(fold-179)/159);
            float fan=Mathf.SmoothStep(0,1,spread);
            float floor=hem-fold;
            int wall=Mathf.Max(2,Mathf.CeilToInt((floor-seam)/6));
            int foot=Mathf.CeilToInt((y0+full-hem)/7);
            int head=Mathf.CeilToInt((seam-y0)/9);
            int overlap=design=="witch"?29:16;
            // Compose the lower pouch and the overlapping flap in that order. Keep one
            // texel of overlap as the drawer slides under the upper contact shadow.
            for(int part=0;part<2;part++){
                bool cap=part==1;
                int count=cap?head+overlap:wall+foot;
                for(int x=0;x<ribs.Length;x++){
                    var rib=ribs[x];
                    float reach=seam+Mathf.LerpUnclamped(rib.cover,rib.drop,fan);
                    float start=Mathf.Max(seam,reach-fold)-.6f;
                    float flare=rib.rim*tucked*(design=="witch"?.113f:.032f);
                    float side=rib.x<240?-1:1;
                    for(int y=0;y<=count;y++){
                        float py,cut,light=1;
                        Vector2 pt;
                        if(cap){
                            py=y<=head?Mathf.LerpUnclamped(y0,seam,y/(float)head):
                                Mathf.LerpUnclamped(seam,reach,(y-head)/(float)overlap);
                            cut=py;
                            float tail=Mathf.Max(0,py-seam+1);
                            pt=pose.Warp(new Vector2(rib.x,py-tail));
                            pt.y+=tail*(1-.5f*flare*flare);
                            pt.x+=side*tail*flare;
                            float bevel=Mathf.Clamp01((reach-py)/6);
                            light-=rib.rim*contact*(1-bevel)*.29f;
                        }else{
                            if(y<=wall){
                                py=Mathf.LerpUnclamped(start,floor,y/(float)wall);
                                float t=Mathf.Clamp01((py-seam)/Mathf.Max(.01f,floor-seam));
                                float slide=Mathf.SmoothStep(pose.Slide,1,t/.95f);
                                cut=py+fold*Mathf.LerpUnclamped(slide,1,rib.rim);
                            }else{
                                py=Mathf.LerpUnclamped(floor,y0+full-fold,(y-wall)/(float)foot);
                                cut=py+fold;
                            }
                            pt=pose.Warp(new Vector2(rib.x,py));
                            float depth=1-Mathf.Clamp01((py-reach)/19);
                            light-=rib.rim*contact*(.065f+.38f*depth*depth)*Mathf.Clamp01((py-start+1)/6);
                        }
                        byte c=(byte)(light*255);
                        byte alpha=dye.a;
                        if(!cap && design=="dark"){
                            // A feather pulled from the next row has no visible root
                            // until it passes the silver cuff. Keep it behind the cloak.
                            float sideDistance=Mathf.Abs(rib.x-240);
                            float free=Mathf.SmoothStep(0,1,(py-seam-12)/77);
                            float amount=Mathf.SmoothStep(0,1,(fold-1)/26);
                            float limit=Mathf.Lerp(209,302,free);
                            float behind=Mathf.SmoothStep(0,1,(sideDistance-limit)/5);
                            alpha=(byte)(dye.a*(1-amount*behind));
                        }
                        m.AddVert(new Vector3(pt.x,-pt.y),new Color32(c,c,c,alpha),
                            new Vector2(rib.u,1-(cut-y0)/full));
                        if(x!=0&&y!=0)Join(m,count);
                    }
                }
            }
        }

        static void Join(VertexHelper m,int steps)
        {
            int ix=m.currentVertCount-1,prev=ix-steps-2;
            m.AddTriangle(prev,prev+1,ix);
            m.AddTriangle(ix,ix-1,prev);
        }
    }
}
