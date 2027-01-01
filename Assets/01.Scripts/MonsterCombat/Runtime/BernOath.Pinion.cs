using UnityEngine;
using static UnityEngine.Mathf;

namespace OZGL4.Monsters
{
    internal sealed partial class BernOath
    {
        // The outer vanes and both rows of coverts pivot at different speeds.
        // Each quill is an open, two-sided shell so its glow is drawn once.
        const int Primaries = 17, Coverts = 15, Crest = 11;
        const int Blades = Primaries + Coverts + Crest;
        const int Rings = 18, Bevels = 7, Facets = Rings * Bevels;
        static readonly Vector2[] CutSteel =
        {
            new(-1,0), new(-.78f,-.143f), new(-.135f,-.259f), new(.031f,-.428f),
            new(.225f,-.248f), new(.765f,-.129f), new(1,0)
        };
        static readonly int Plume = Shader.PropertyToID("_Plume");
        Renderer pinions;
        Mesh vanes;
        Vector3[] points;
        readonly Vector3[] feathers = new Vector3[2 * Primaries];
        bool winged;

        void Forge()
        {
            var dye = Dye(Resources.Load<Shader>("GameLab/Boss/BernPinion"),"Oath • choir blades");
            vanes = new Mesh { name = "Oath • blades of the fallen" };
            vanes.MarkDynamic();
            points = new Vector3[2*Blades*Facets];
            var uv = new Vector4[points.Length];
            var faces = new int[2*Blades*(Rings-1)*(Bevels-1)*6];
            int index = 0;
            for (int i = 0; i < 2*Blades; i++)
            {
                int vane = i%Blades;
                int row = vane < Primaries ? 0 : vane < Primaries+Coverts ? 1 : 2;
                for (int j = 0; j < Rings; j++)
                    for (int k = 0; k < Bevels; k++)
                    {
                        int n = i*Facets+j*Bevels+k;
                        uv[n] = new Vector4(CutSteel[k].x,j/(Rings-1f),row,Seed(437+i));
                        if (j == Rings-1 || k == Bevels-1) continue;
                        int m = n+1;
                        faces[index++] = n;
                        faces[index++] = m;
                        faces[index++] = n+Bevels;
                        faces[index++] = n+Bevels;
                        faces[index++] = m;
                        faces[index++] = m+Bevels;
                    }
            }
            vanes.vertices = points;
            vanes.SetUVs(0,uv);
            vanes.triangles = faces;
            vanes.bounds = new Bounds(Vector3.zero,Vector3.one*39);
            pinions = Model("The last company",vanes,dye);
        }

        void Spread(Vector3 centre, float t)
        {
            // The crest follows the spine of the giant. Its local forward is the
            // direction of the chapel, independent of the current camera angle.
            winged = t > -1.634f && t < .279f;
            if (!winged)
            {
                pinions.enabled = false;
                return;
            }

            pinions.enabled = true;
            var basis = doors.transform.rotation;
            centre += basis * new Vector3(0,.238f,.97f);
            pinions.transform.SetPositionAndRotation(centre,basis);
            float lift = Rise(-1.56f,-.733f,t);
            float weight = Gate(-1.581f,-.911f,-.409f,-.02f,t);
            float heat = Gate(-1.064f,-.573f,-.282f,-.083f,t);
            ink.Clear();
            ink.SetVector(Plume,new Vector4(t,weight,heat,time));
            pinions.SetPropertyBlock(ink);
            for (int i = 0; i < Blades; i++)
            {
                int row = i < Primaries ? 0 : i < Primaries+Coverts ? 1 : 2;
                float f = row==0 ? i/(Primaries-1f) : row==1 ? (i-Primaries+.5f)/Coverts :
                    (i-Primaries-Coverts+.47f)/Crest;
                float q = Seed(i+771), v = Seed(i+246);
                float delay = .294f*(1-f) - .053f*row + .043f*q;
                float open = Rise(-1.643f+delay,-1.027f+delay,t);
                float tuck = Rise(-.428f-.071f*f,-.048f+.152f*f,t);
                float breathe = Sin(f*4.54f+t*7.53f)*.277f;
                float length = row == 0 ? 1 : row==1 ? .613f : .34f;
                float pen = (row == 0 ? .536f : row == 1 ? .431f : .37f)*(.821f+.242f*q);
                // Unequal lengths and trailing hooks break up the lower edge.
                var start = new Vector3(.378f+(1-f)*2.946f,
                    .063f + (1-f)*2.356f, .733f - .346f*row - .627f*f);
                var far = new Vector3(12.443f - 9.907f*Pow(f,1.63f) - 1.883f*v,
                    6.17f - 10.18f*Pow(f,.724f)-1.24f*f*f + breathe + 1.22f*(q-.33f),
                    -.66f + 1.758f*Sin(PI*f)-.613f*f+.446f*q);
                far.y -= .744f*Sin(PI*f) + (i%3==1 ? .771f : 0);
                if (i==0) far+=new Vector3(.84f,.33f,0);
                var tip = Vector3.Lerp(start,far,length);
                tip.y += row*.265f;
                tip.z -= row*.461f;
                var inner = new Vector3(start.x+1.22f+1.73f*length, start.y+2.647f-.453f*f,start.z-.53f);
                var outer = Vector3.Lerp(start,tip,.691f);
                outer += new Vector3(.547f+1.285f*f,(2.33f*f-.661f)*length,.35f+.279f*q);
                var a = start;
                var b = inner;
                var c = outer;
                var d = tip;
                float tilt = (-.68f*(1-open) + .147f*Sin(PI*lift) + .285f*tuck)*(1-.5f*f);
                float ct = Cos(tilt), st = Sin(tilt);
                for (int j=0;j<Rings;j++)
                {
                    float u = (float)j/(Rings-1), w = 1-u;
                    var p = a*(w*w*w)+b*(3*u*w*w)+c*(3*u*u*w)+d*(u*u*u);
                    var line = ((b-a)*(w*w)+(c-b)*(2*u*w)+(d-c)*(u*u)).normalized;
                    var normal = Vector3.Cross(Vector3.forward,line).normalized;
                    float twist = .39f*Sin(3.127f*u+v*2.18f+t*3.51f) - .27f;
                    var width = normal*Cos(twist)+Vector3.forward*Sin(twist);
                    var back = Vector3.Cross(line,width);
                    float taper = (.451f+.609f*Sin(PI*u))*(1-Rise(.565f,1,u))+.012f;
                    float drift = u*u*(.134f+.284f*q)*Sin(u*9.83f-t*6.11f+f*13.62f);
                    p.y += drift;
                    p.z -= drift*.782f;
                    if (j==Rings-1) taper=.008f;
                    float s = pen*taper*(.563f+.437f*open);
                    float extend = Lerp(.324f,1,open) + .067f*Sin(lift*PI);
                    p.x *= extend;
                    p.y += u*((1-open)*2.82f + tuck*.794f + .219f*Sin(u*5+f*8+t*10));
                    p.z += (1-open)*u*2.18f + tuck*u*(1.58f+q*.746f);
                    p = new Vector3(p.x*ct-p.y*st,p.y*ct+p.x*st,p.z);
                    if (j==Rings-1 && row==0)
                    {
                        feathers[i] = centre+basis*p;
                        feathers[i+Primaries] = centre+basis*new Vector3(-p.x,p.y,p.z);
                    }
                    int idx = i*Facets + j*Bevels;
                    for (int k=0;k<Bevels;k++)
                    {
                        Vector3 x = p + (width*CutSteel[k].x + back*CutSteel[k].y)*s;
                        points[idx+k] = x;
                        points[idx+Blades*Facets+k] = new Vector3(-x.x,x.y,x.z);
                    }
                }
            }
            vanes.SetVertices(points,0,points.Length,UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
        }
    }
}
