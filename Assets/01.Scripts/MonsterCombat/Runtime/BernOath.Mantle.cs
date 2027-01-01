using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Object;

namespace OZGL4.Monsters
{
    internal sealed partial class BernOath
    {
        const int Rows = 24, Fold = 26, Across = Fold+1;
        const float Length = 7.73f;
        readonly Vector3[] seam = new Vector3[Rows+1];
        readonly Vector3[] prior = new Vector3[Rows+1];
        readonly Vector3[] fabric = new Vector3[(Rows+1)*Across];
        Renderer mantle;
        Mesh cloth;
        bool flying;
        static readonly int Weave = Shader.PropertyToID("_Weave");

        void Sew()
        {
            var weave = Resources.Load<Shader>("GameLab/Boss/BernMantle");
            var silk = Dye(weave,"Surcoat • blue velvet");
            var stroke = Dye(weave,"Surcoat • sword fire");
            stroke.SetFloat("_Trail",1);
            stroke.SetInt("_Depth",0);
            stroke.renderQueue = 3009;
            swing.GetComponent<MeshRenderer>().sharedMaterial = stroke;
            cloth = new Mesh { name = "Oath • mantle" };
            cloth.MarkDynamic();
            var coordinates = new Vector2[fabric.Length];
            var facets = new int[Rows*Fold*6];
            int next = 0;
            for (int i=0;i<=Rows;i++)
                for (int j=0;j<Across;j++)
                {
                    int k = i*Across+j;
                    coordinates[k] = new Vector2((float)j/Fold,(float)i/Rows);
                    if (i==Rows || j==Fold) continue;
                    facets[next++] = k;
                    facets[next++] = k+1;
                    facets[next++] = k+Across;
                    facets[next++] = k+Across;
                    facets[next++] = k+1;
                    facets[next++] = k+1+Across;
                }
            cloth.vertices = fabric;
            cloth.uv = coordinates;
            cloth.triangles = facets;
            mantle = Model("Bram • tattered mantle",cloth,silk);
        }

        // Keep the collar locked to the breastplate. Integrate the centre seam at
        // short steps so the hem can catch up after the sword has stopped moving.
        void Drape(Vector3 shoulder, float show, float t)
        {
            if (show<.03f)
            {
                flying = mantle.enabled = false;
                return;
            }
            mantle.enabled = true;
            shoulder += (-axis*.182f+Vector3.up*.051f)*giant;
            var back = -axis;
            var fall = Vector3.down;
            const float section = Length/Rows;
            if (!flying)
            {
                for (int i=0;i<=Rows;i++)
                    seam[i] = prior[i] = shoulder + (back*.86f+fall*.48f)*(i*section);
                flying = true;
            }
            float wind = Gate(-1.814f,-.288f,.097f,.99f,t);
            int steps = Clamp(CeilToInt(frameStep*105),1,8);
            float step = Min(.012f,frameStep/steps);
            float drag = Exp(-step*3.08f);
            Vector3 start = seam[0];
            for (int k=0;k<steps;k++)
            {
                var pin = Vector3.Lerp(start,shoulder,(k+1f)/steps);
                for (int j=1;j<=Rows;j++)
                {
                    float f = (float)j/Rows;
                    Vector3 p = seam[j];
                    var push = back*(18+32*wind) + fall*(19.9f-13.75f*wind);
                    push += side*(8.31f*Sin(4.58f*time-f*5.73f)-4.532f);
                    push += Vector3.up*(15.02f*Sin(f*6.55f-5.99f*time)*wind);
                    seam[j] += (p-prior[j])*drag + push*(step*step);
                    prior[j] = p;
                }
                seam[0] = pin;
                for (int pass=0;pass<4;pass++)
                    for (int j=1;j<=Rows;j++)
                    {
                        Vector3 delta = seam[j]-seam[j-1];
                        var fix = delta - delta.normalized*section;
                        if (j>1) seam[j-1] += fix*.432f;
                        seam[j] -= j>1 ? fix*.568f : fix;
                        float depth = Vector3.Dot(seam[j]-pin,back);
                        float keep = Min(j*section*.86f,1.31f);
                        if (depth < keep) seam[j] += back*(keep-depth);
                        seam[j].y = Max(foot.y+.29f,seam[j].y);
                    }
            }
            for (int i=0;i<=Rows;i++)
            {
                float f = (float)i/Rows;
                var normal = Vector3.Cross(side,seam[Min(Rows,i+1)]-seam[Max(0,i-1)]).normalized;
                float width = 1.171f+1.674f*Sin(f*1.583f);
                for (int j=0;j<Across;j++)
                {
                    float u = 2f*j/Fold-1;
                    float fold = .236f*Cos(u*5.41f*PI+1.61f*f*Sin(5.77f*time-4.61f*f+u));
                    float lift = .573f*Sin(f*9.04f-time*6.117f+u*2.48f)*f;
                    var p = seam[i]+side*(width*u)+normal*(fold*(.51f+.92f*f)+lift);
                    p += back*(f*u*u*1.33f)+fall*(u*u*(.577f+1.016f*f));
                    p.y = Max(foot.y+.071f,p.y);
                    fabric[i*Across+j] = p;
                }
            }
            mantle.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            cloth.SetVertices(fabric);
            cloth.RecalculateNormals();
            cloth.RecalculateBounds();
            ink.Clear();
            ink.SetVector(Weave,new Vector4(time,show,t,wind));
            mantle.SetPropertyBlock(ink);
        }
    }
}
