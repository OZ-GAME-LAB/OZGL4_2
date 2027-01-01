using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Object;

namespace OZGL4.Monsters
{
    internal sealed partial class BernOath
    {
        static readonly int Vault = Shader.PropertyToID("_Opening");
        Renderer doors, rays;
        Mesh tracery, shafts;

        // The lost part of the chapel is erected behind the real arches. The two leaves
        // have separate hinges, so the light from the nave can escape between them.
        void BuildGate()
        {
            var stonework = Dye(Resources.Load<Shader>("GameLab/Boss/BernGate"), "Last gate • reliquary");
            var gold = Dye(stonework.shader,"Last gate • shafts");
            gold.SetFloat("_Depth",0);
            gold.renderQueue = 3001;
            var carver = new Mason();
            tracery = carver.Vault();
            shafts = carver.Sun();
            doors = Model("Gate of the fallen",tracery,stonework);
            rays = Model("Light through the gate",shafts,gold);
            var away = Quaternion.AngleAxis(-47,Vector3.up) * -axis;
            var frame = Quaternion.LookRotation(away);
            Vector3 centre = origin + away*5.713f;
            doors.transform.SetPositionAndRotation(centre,frame);
            rays.transform.SetPositionAndRotation(centre,frame);
            doors.transform.localScale = rays.transform.localScale = Vector3.one*1.042f;
        }

        void GateLight(bool final, float t, float level)
        {
            float appear = final ? Gate(-2.49f,-1.327f,.38f,1.236f,t) : 0;
            doors.enabled = rays.enabled = appear > .001f;
            if (!doors.enabled) return;
            float push = Rise(-.867f,.058f,t);
            ink.Clear();
            ink.SetVector(Vault,new Vector4(appear,push,level,t));
            doors.SetPropertyBlock(ink);
            rays.SetPropertyBlock(ink);
        }

        // Contiguous metal ribs and individual panes share one mesh and one draw.
        sealed class Mason
        {
            readonly List<Vector3> nodes = new(24000);
            readonly List<Vector3> normals = new(24000);
            readonly List<Vector2> coord = new(24000);
            readonly List<Color> tone = new(24000);
            readonly List<int> triangles = new(78000);
            static readonly Vector3 Up = Vector3.up, X = Vector3.right, Z = Vector3.forward;
            static readonly Vector3 Eye = Vector3.up * 8.79f;
            int serial;
            float hinge;

            void Add(Vector3 p,Vector3 n,Color c,float u,float v)
            {
                nodes.Add(p);
                normals.Add(n);
                coord.Add(new Vector2(u,v));
                tone.Add(c);
            }
            void Link(int a,int b,int c,int d)
            {
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                triangles.Add(a); triangles.Add(c); triangles.Add(d);
            }
            Mesh Finish(string label)
            {
                var mesh = new Mesh { name = label };
                if (nodes.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(nodes);
                mesh.SetNormals(normals);
                mesh.SetColors(tone);
                mesh.SetUVs(0,coord);
                mesh.SetTriangles(triangles,0);
                mesh.bounds = new Bounds(Eye,new Vector3(63,43,49));
                mesh.UploadMeshData(true);
                nodes.Clear(); normals.Clear(); coord.Clear(); tone.Clear(); triangles.Clear();
                return mesh;
            }

            void Rod(Vector3 a, Vector3 b, float r, float tip, float kind, int count = 6)
            {
                int first = nodes.Count;
                var y = (b - a).normalized;
                var x = Vector3.Cross(y, Abs(y.z) < .94f ? Z : X).normalized;
                var z = Vector3.Cross(x,y);
                var colour = new Color(kind,Seed(++serial),hinge,1);
                for (int i=0; i<count; i++)
                {
                    float angle = 2*PI*i/count;
                    Vector3 n = x*Cos(angle)+z*Sin(angle);
                    Add(a+n*r,n,colour,(float)i/count,0);
                    Add(b+n*tip,n,colour,(float)i/count,1);
                    int j = first+2*i, k = first+2*((i+1)%count);
                    Link(j,k,k+1,j+1);
                }
            }
            void Panel(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float kind, float brightness = 1)
            {
                int n = nodes.Count;
                var col = new Color(kind,Seed(++serial),hinge,brightness);
                Add(a,-Z,col,0,0);
                Add(b,-Z,col,1,0);
                Add(c,-Z,col,1,1);
                Add(d,-Z,col,0,1);
                Link(n,n+1,n+2,n+3);
            }
            static Vector3 Polar(float a) => X*Sin(a)+Up*Cos(a);
            void Ring(Vector3 c, float radius, float width, float kind, int divisions=60)
            {
                for (int i=0;i<divisions;i++)
                {
                    var a = Polar((float)i/divisions*2*PI);
                    var b = Polar((float)(i+1)/divisions*2*PI);
                    Rod(c+radius*a,c+radius*b,width,width,kind);
                }
            }
            void Pinnacle(Vector3 foot, float height, float size)
            {
                var neck = foot + Up * height;
                Rod(foot,neck,size,size*.743f,0,10);
                for (int i=0;i<6;i++)
                {
                    var at = foot + (X*Cos(i*PI/3)+Z*Sin(i*PI/3))*(size*.877f);
                    Rod(at,at+Up*height,size*.224f,size*.187f,i%3==0 ? 1 : 0);
                }
                for (int i=0;i<4;i++)
                {
                    var collar = foot + Up * (height*(i switch { 0=>.203f, 1=>.708f, 2=>.947f, _=>1 }));
                    Rod(collar,collar+Up*size*.47f,1.22f*size,size,1,10);
                }
                Rod(neck,neck+Up*(size*5.3f),1.11f*size,.043f,0,10);
                Rod(neck+Up*(size*4.2f),neck+Up*(size*6.27f),.216f*size,.014f,1);
            }

            Mesh Rose()
            {
                Ring(Eye,4.397f,.324f,0,96);
                Ring(Eye-Z*.285f,4.396f,.076f,1,96);
                Ring(Eye-Z*.13f,4.062f,.094f,1,96);
                Ring(Eye,3.753f,.102f,0,96);
                Ring(Eye-Z*.116f,1.29f,.128f,1,64);
                Ring(Eye-Z*.334f,.854f,.084f,1,48);
                for (int i=0;i<16;i++)
                {
                    float angle = i*PI/8f;
                    var v = Polar(angle);
                    var w = Polar(angle+PI*.5f);
                    var inner = Eye+v*.96f;
                    var high = Eye+v*3.684f;
                    var jewel = Eye+v*3.238f;
                    var trim = (i%2==0) ? 1 : 0;
                    var c = new Vector3(0,0,.156f);
                    Panel(Eye+c,Eye+Polar(angle-PI/16)*4.29f+c,Eye+v*4.34f+c,Eye+Polar(angle+PI/16)*4.29f+c,2,.674f);
                    Panel(inner,Eye+v*2.31f-w*.362f,high,Eye+v*2.31f+w*.362f,2,i%2==0 ? 1.57f : 1.21f);
                    Ring(jewel-Z*.094f,.344f,.051f,1,16);
                    Rod(high,Eye+v*5.054f,.102f,.013f,1);
                    for (int s=-1;s<=1;s+=2)
                    {
                        Vector3 p=inner;
                        for (int j=1;j<=9;j++)
                        {
                            float f=j/9f;
                            var q=Vector3.Lerp(inner,high,f)+w*(s*Sin(f*PI)*.431f);
                            Rod(p-Z*.086f,q-Z*.086f,.066f,.063f,trim);
                            p=q;
                        }
                    }
                    Rod(inner,Eye+v*2.363f,.116f,.011f,1);
                    Rod(Eye,Eye+v*.87f,.052f,.096f,1);
                }
                return Finish("Gothic portals");
            }

            internal Mesh Vault()
            {
                // The upper window stays in its arch when the bronze doors open.
                for (int side=-1;side<=1;side+=2)
                {
                    var x = X*side;
                    for (int i=0;i<3;i++)
                        Pinnacle(x*(5.12f+.679f*i)+Z*(i*.48f-.416f),12.6f-i*1.277f,.514f-i*.072f);
                    var start = x*5.13f + Up*9.89f;
                    for(int l=0;l<3;l++)
                    {
                        Vector3 p=start;
                        for(int j=1;j<=26;j++)
                        {
                            float f=j/26f;
                            var q=start+Up*(5.934f*Sin(f*1.306f))-x*(5.13f*f*f);
                            var d=Z*(l-.5f)*.183f+Up*(l-.5f)*.31f;
                            float size=l==1 ? .233f : .072f;
                            Rod(p+d,q+d,size,size,l==1 ? 0 : 1);
                            p=q;
                        }
                    }
                    for (int i=0;i<3;i++)
                    {
                        var a=x*(7.51f+2.225f*i)+Z*(1.85f-1.195f*i);
                        var b=a+x*2.225f-Z*1.195f;
                        float h=7.33f-1.024f*i;
                        Pinnacle(a,h,.322f);
                        Panel(a,b,b+Up*(h-1),a+Up*h,2,.27f);
                        for (int dir=-1;dir<=1;dir+=2)
                        {
                            var basePoint = dir<0 ? a : b;
                            var delta = (a+b)*.5f - basePoint;
                            var corner = basePoint+Up*(h-.98f);
                            var prev = corner;
                            for(int j=1;j<=10;j++)
                            {
                                float f=j*.1f;
                                var next = corner+delta*f*f+Up*(1.99f*Sin(f*1.13f));
                                Rod(prev,next,.144f,.144f,0);
                                Rod(prev-Z*.11f,next-Z*.11f,.037f,.037f,1);
                                prev=next;
                            }
                        }
                        for(int j=1;j<=3;j++)
                        {
                            var slit=Vector3.Lerp(a,b,j*.25f);
                            Rod(slit,slit+Up*(h-.61f),.084f,.062f,1);
                        }
                    }
                    hinge=side;
                    for(int i=0;i<6;i++)
                    {
                        var a=x*(i*.807f)+Z*.66f;
                        var b=a+x*.807f;
                        Panel(a,b,b+Up*7.415f,a+Up*7.415f,2,.443f);
                        Rod(a,b,.158f,.158f,1);
                        Rod(a,a+Up*7.8f,.138f,.119f,0);
                        Rod(a-Z*.12f,a+Up*7.65f-Z*.12f,.037f,.028f,1);
                        Rod(a+Up*4,b+Up*4,.09f,.09f,1);
                    }
                    hinge=0;
                }
                return Rose();
            }

            internal Mesh Sun()
            {
                for(int i=0;i<43;i++)
                {
                    float p=i*2.39996f, k=Seed(i+47);
                    Vector3 dir=Polar(p);
                    Vector3 start=Eye+dir*(1.37f+k*2.477f)-Z*.44f;
                    Vector3 end=start+dir*(4+Seed(i+82)*3.61f)-Z*(5.03f+k*4.68f)-Up*3.85f;
                    Vector3 across=Polar(p+PI*.5f)*(.351f+.685f*Seed(i+72));
                    Panel(start-across*.27f,start+across*.27f,end+across,end-across,3);
                }
                for(int i=-4;i<=4;i++)
                {
                    var p=new Vector3(i*.41f,5.993f,0);
                    var q=new Vector3(i*.975f,-.7f,-11.38f);
                    Panel(p-X*.17f,p+X*.17f,q+X*1.773f,q-X*1.773f,3,.43f);
                }
                return Finish("Dust in the light");
            }
        }
    }
}
