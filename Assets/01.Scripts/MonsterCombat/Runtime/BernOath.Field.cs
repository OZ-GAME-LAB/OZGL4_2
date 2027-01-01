using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Object;

namespace OZGL4.Monsters
{
    internal sealed partial class BernOath
    {
        static readonly int Clock = Shader.PropertyToID("_Clock");
        static readonly int Pledge = Shader.PropertyToID("_Pledge");
        readonly List<Vector3> vertices = new(8192);
        readonly List<Vector4> shape = new(8192);
        readonly List<Color> colours = new(8192);
        readonly List<int> indices = new(32768);
        readonly Renderer[] shadows = new Renderer[5];
        readonly Vector3[] stations = new Vector3[5];
        readonly Vector3[] stone = new Vector3[18];
        Renderer field, rubble;
        Mesh veil, masonry;
        readonly Mesh[] guards = new Mesh[4];
        readonly Renderer[] witnesses = new Renderer[4];
        BernRibbon swing;
        Vector3 bladeHilt, bladeTip;
        float bladeLevel, bladeHeat, frameStep;
        static float Seed(int i)
        {
            uint n = unchecked((uint)i * 747796405u + 2891336453u);
            n = unchecked(((n >> ((int)(n >> 28) + 4)) ^ n) * 277803737u);
            return ((n >> 22) ^ n) * (1f / uint.MaxValue);
        }

        void PrepareField()
        {
            var mat = Dye(Resources.Load<Shader>("GameLab/Boss/BernBreach"), "Breach • ash");
            var rock = Dye(mat.shader, "Breach • stone");
            var fault = Resources.Load<Material>("GameLab/Boss/BernImpactSheets");
            if (fault && fault.shader == mat.shader && fault.GetTexture("_Fissure") &&
                fault.GetTexture("_Basin") && fault.GetTexture("_Dust") &&
                fault.GetTexture("_Pyre") && fault.GetTexture("_Cinder"))
            {
                mat.CopyPropertiesFromMaterial(fault);
                mat.SetFloat("_Sheets", 1);
            }
            rock.SetInt("_Depth", 1);
            rock.renderQueue = 2455;
            veil = new Mesh { name = "Oath • cold fire" };
            masonry = new Mesh { name = "Oath • paving" };
            veil.MarkDynamic();
            masonry.MarkDynamic();
            field = Model("Ash", veil, mat);
            rubble = Model("Debris", masonry, rock);
            var slash = Part("After-image");
            swing = slash.AddComponent<BernRibbon>();

            // Only the silhouettes are projected. Each carries its owner's stance.
            var memories = Dye(mat.shader, "Oath • absent guards");
            memories.SetInt("_Depth",1);
            memories.SetFloat("_Flat",2);
            memories.renderQueue = 2495;
            var parts = new List<CombineInstance>();
            var skins = knight.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var local = Matrix4x4.TRS(foot, Quaternion.LookRotation(axis), Vector3.one).inverse;
            try
            {
                for (int i=0;i<guards.Length;i++)
                {
                    knight.RecallGuard(i);
                    parts.Clear();
                    foreach (var r in skins)
                    {
                        if (r.transform.IsChildOf(root) || !r.sharedMesh ||
                            !r.enabled && !r.sharedMesh.name.EndsWith("_Helm")) continue;
                        var m = new Mesh();
                        r.BakeMesh(m);
                        parts.Add(new CombineInstance { mesh = m,transform = local*r.localToWorldMatrix });
                    }
                    var mesh = guards[i] = new Mesh { name = "Pledge • " + (BernArm)i };
                    if (parts.Count > 0) mesh.CombineMeshes(parts.ToArray(),true,true);
                    foreach (var part in parts) Destroy(part.mesh);
                    mesh.bounds = new Bounds(Vector3.zero,Vector3.one*11);
                    mesh.UploadMeshData(true);
                    witnesses[i] = Model("Memory • " + (BernArm)i,mesh,memories);
                }
            }
            finally { knight.RecallGuard(-1); }
            var inkstone = Dye(mat.shader, "Breach • shadows");
            inkstone.SetInt("_Depth", 1);
            inkstone.SetInt("_Test", (int)UnityEngine.Rendering.CompareFunction.Less);
            inkstone.SetFloat("_Flat",1);
            inkstone.renderQueue = 2490;
            for (int i = 0; i < shadows.Length; i++)
                shadows[i] = Model("Shadow " + i, guards[Max(0,i-1)], inkstone);
            stations[0] = foot;
        }

        void ClearField()
        {
            foreach (var mesh in guards) Destroy(mesh);
            Destroy(veil);
            Destroy(masonry);
        }

        internal void Place(int index, Vector3 point) => stations[index + 1] = point;

        void BladeLight(Vector3 hilt, Vector3 end, float level, float heat)
        {
            bladeHilt = hilt;
            bladeTip = end;
            bladeLevel = level;
            bladeHeat = heat;
        }

        void Vertex(Vector3 p, Vector3 coord, int kind, Color colour)
        {
            vertices.Add(p);
            shape.Add(new Vector4(coord.x,coord.y,coord.z,kind));
            colours.Add(colour);
        }

        void Face(int a, int b, int c)
        {
            indices.Add(a);
            indices.Add(b);
            indices.Add(c);
        }

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int kind, Color color)
        {
            int n = vertices.Count;
            Vertex(a,new Vector3(-1,-1,0),kind,color);
            Vertex(b,new Vector3(1,-1,0),kind,color);
            Vertex(c,new Vector3(1,1,0),kind,color);
            Vertex(d,new Vector3(-1,1,0),kind,color);
            Face(n,n+1,n+2);
            Face(n,n+2,n+3);
        }

        void Flush(Mesh mesh, Renderer part)
        {
            part.enabled = indices.Count > 0;
            if (!part.enabled) return;
            part.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            mesh.Clear(false);
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,shape);
            mesh.SetColors(colours);
            mesh.SetTriangles(indices,0);
            ink.Clear();
            ink.SetFloat(Clock,time);
            ink.SetFloat("_Ruin",Settling ? groundAge : aftershock);
            part.SetPropertyBlock(ink);
            vertices.Clear();
            shape.Clear();
            colours.Clear();
            indices.Clear();
        }

        static readonly int[] box =
        {
            0,1,2,2,1,3,4,6,5,5,6,7,0,2,4,4,2,6,
            1,5,3,3,5,7,0,4,1,1,4,5,2,3,6,6,3,7
        };

        // Intersect ellipsoids in the fragment stage. These bounds have no visible faces.
        void Cloud(Vector3 p, float r, float height, float seed, float density)
        {
            if (density < .004f || r < .02f) return;
            int start = vertices.Count;
            for (int n = 0; n < 8; n++)
            {
                var v = new Vector3((n & 1) == 0 ? -1 : 1, (n & 2) == 0 ? -1 : 1, (n & 4) == 0 ? -1 : 1);
                Vertex(p + Vector3.Scale(v, new Vector3(r,r*height,r)),v,1,new Color(r,height,seed,density));
            }
            foreach (int k in box) indices.Add(start + k);
        }

        void Streak(Vector3 a, Vector3 b, float radius, Color color)
        {
            if (color.a < .003f || radius < .0001f) return;
            var normal = Vector3.Cross(b - a, spectator.forward).normalized * radius;
            Quad(a-normal,a+normal,b+normal,b-normal,2,color);
        }

        void Thread(Vector3 a, Vector3 b, float radius, Color color)
        {
            if (color.a < .003f || radius < .0001f) return;
            var n = Vector3.Cross(b-a,spectator.forward).normalized*radius;
            var overlap = (b-a)*.06f;
            Quad(a-n-overlap,a+n-overlap,b+n+overlap,b-n+overlap,7,color);
        }

        void Shadows(float call, Vector4 allies)
        {
            for (int i=0;i<shadows.Length;i++)
            {
                float delay = Max(0,i-1)*.0267f;
                float appear = Gate(.317f+delay,.53f+delay,.756f,.973f,call);
                var cast = shadows[i];
                bool show = appear > .005f && (i == 0 || allies[i-1] > 0) && stations[i] != Vector3.zero;
                cast.enabled = show;
                if (i > 0) witnesses[i-1].enabled = show;
                if (!show) continue;
                var path = Vector3.ProjectOnPlane(-spectator.forward,Vector3.up).normalized;
                var dir = Quaternion.AngleAxis(i switch { 1 => 32,2 => 12,3 => -16,4 => -29,_ => -1 },Vector3.up) * path;
                var at = stations[i] + Vector3.up*(.082f + .002f*i);
                cast.transform.SetPositionAndRotation(at,Quaternion.LookRotation(dir));
                ink.Clear();
                ink.SetVector(Pledge,new Vector4(appear,.887f+.128f*Sin(PI*call),i,time));
                cast.SetPropertyBlock(ink);
                if (i == 0) continue;
                var witness = witnesses[i-1];
                float arc = call-delay;
                float w = Gate(.36f,.524f,.658f,.866f,arc);
                float blaze = Gate(.366f,.416f,.467f,.784f,arc);
                var toward = Vector3.ProjectOnPlane(foot+axis*7.65f-at,Vector3.up).normalized;
                var here = at-toward*.56f+Vector3.up*(-.266f-.53f*(1-w));
                witness.transform.SetPositionAndRotation(here,Quaternion.LookRotation(toward));
                witness.transform.localScale = Vector3.one*.946f;
                witness.enabled = w>.018f;
                ink.SetVector(Pledge,new Vector4(w,blaze,i,time));
                witness.SetPropertyBlock(ink);
                Cloud(at+Vector3.up*.287f,1.026f,.622f,i*3.316f,appear*.615f);
                if (blaze>.005f)
                {
                    var tint = i==2 ? Gold : i==4 ? new Color(.31f,2.54f,1.61f) : Blue;
                    Geyser(at,.645f,4.365f,tint,blaze,i*3);
                    Ripple(at,(arc-.35f)*3.66f,tint,blaze*.39f,.19f);
                }
            }
        }

        static readonly Color Gold = new(3.55f, 1.57f, .236f);
        static readonly Color Blue = new(.121f, 1.173f, 3.985f);

        void Gathering(float call, float reveal, float charge, float crack)
        {
            float ritual = Gate(0,.32f,.74f,1,call);
            float heat = Max(ritual,reveal);
            if (heat < .005f) return;
            for (int i = 0; i < 178; i++)
            {
                float q = Seed(i+82), r = Seed(i+19);
                float p = Repeat(time * (.242f+q*.369f)+Seed(i), 1);
                float strength = heat * Sin(PI*p);
                float angle = i*2.39996f + (p+.38f*charge)*2.53f;
                var outward = side*Cos(angle)+axis*Sin(angle);
                var c = Vector3.Lerp(foot,origin,.58f*reveal);
                c += outward*((1.314f + 5.34f*r)*(1-.5f*p)) + Vector3.up*(p*p*9.3f);
                if (crack >= 0) c += outward*(7.64f*crack*q);
                Vector3 velocity = Vector3.up*(.046f + q*q*.345f) + Vector3.Cross(outward,Vector3.up)*(.113f*r);
                if (crack >= 0) velocity = outward * (.37f*q);
                var tint = i%4 == 0 ? Dusk : Blue;
                tint.a = strength*(.53f + .48f*q);
                Streak(c-velocity,c,.012f+.019f*r,tint);
            }
            if (reveal < .025f) return;
            for (int i = 0; i < 9; i++)
            {
                float a = i * 2.4f + time * .184f;
                var p = origin + (side * Cos(a) + axis * Sin(a)) * (2.32f + Seed(i));
                Cloud(p + Vector3.up*(.661f + .41f*Sin(a)), 1.577f, .82f + .603f*Seed(i+9), a, .572f * reveal);
            }
        }

        void SwordTrail(float level, float t, bool final)
        {
            var direction = bladeTip - bladeHilt;
            var basis = Vector3.Cross(direction,spectator.forward).normalized;
            var other = Vector3.Cross(direction.normalized,basis);
            float power = final ? Gate(-.591f,-.302f,.009f,.095f,t) : 0;
            swing.Stroke(frameStep,bladeHilt,bladeTip,.261f,power*1.109f,.023f);
            if (level < .005f) return;
            var start = Vector3.Lerp(bladeHilt,bladeTip,.133f);
            for (int i = 0; i < 3; i++)
            {
                var tint = i == 0 ? Blue : Dusk;
                tint.a = (.182f + .29f*bladeHeat)*level;
                Vector3 a = start;
                for (int k = 1; k <= 19; k++)
                {
                    float u = k / 19f;
                    float angle = i*2.0944f + u*8.43f - time*5.68f;
                    Vector3 b = Vector3.Lerp(start,bladeTip,u) +
                        (basis*Cos(angle)+other*Sin(angle))*((.389f+.242f*bladeHeat)*Sin(u*PI));
                    Thread(a,b,.047f+.015f*i,tint);
                    a = b;
                }
            }
        }

        void Field(Vector3 hero, float call, Vector4 allies, BernBlow move, BossCompanion arm,
            float t, bool final, bool blocked, float reveal, float crack, float charge)
        {
            float eruption = groundAge;
            if (eruption >= 0)
            {
                // The blow is instant. Slow only settling and the loose stones,
                // independently of the light, hit stop and the next combat action.
                Banks(hero, eruption-.18f*Max(0,eruption-.652f));
                Scatter(hero, eruption);
                Stones(hero, eruption-.15f*Max(0,eruption-.126f));
            }
            bool chargeLane = arm && move == BernBlow.Thrust && !blocked;
            if (chargeLane) Pierce(hero,arm.Rest,t,false);
            if (crack >= 0) Shards(splinter,crack);
            Flush(masonry,rubble);
            if (crack >= 0) Released(crack);
            Haunt(hero,call,allies,final,t,blocked);
            Shadows(call,allies);
            Gathering(call,reveal,charge,crack);
            SwordTrail(reveal > .002f ? bladeLevel : 0,t,final);
            if (eruption >= 0)
            {
                Impact(hero,eruption);
                Drift(hero,eruption);
            }
            if (final) Wreath(t);
            if (chargeLane) Pierce(hero,arm.Rest,t,true);
            if (crack >= 0)
            {
                Spray(splinter,crack, .71f);
                if (crack>.184f)
                {
                    var where = foot - axis*2.097f+Vector3.up*2.39f;
                    Spray(where,crack-.184f,.773f);
                    for(int j=0;j<7;j++)
                    {
                        var offset=Vector3.up*(j*.476f-1.3f)+side*(Sin(j*7.3f)*.87f);
                        Cloud(where+offset,.841f,.97f,j, Gate(0,.246f,.529f,1.15f,crack)*.593f);
                    }
                }
            }
            if (arm && !final) Retinue(hero, move, arm, t, blocked);
            if (final && t > -2.393f && t < -1.85f) Spray(edge.position,t+2.393f,.411f);
            if (final && t > -1.46f && t < .433f) Swarf(t);
            Flush(veil,field);
        }

        void Retinue(Vector3 hero, BernBlow move, BossCompanion arm, float t, bool blocked)
        {
            Vector3 target = hero + Vector3.up * .835f;
            if (move == BernBlow.Restore)
            {
                float give = Gate(-.65f,-.34f,.045f,.44f,t);
                for (int i = 0; i < 37 && give > 0; i++)
                {
                    float p = Clamp01((t + .648f - Seed(i)*.267f)*1.71f);
                    float a = i * 2.39996f - p * 6.14f;
                    Vector3 wave = (axis * Sin(a) + side * Cos(a)) * (.327f + .521f * Seed(72+i));
                    var sink = knight.chest.position;
                    var pos = Vector3.Lerp(arm.Origin,sink,p) + Sin(p*PI)*(wave+Vector3.up*.71f);
                    var colour = new Color(.116f,2.23f,1.58f,give*Sin(p*PI));
                    Streak(pos,pos + (sink - pos).normalized*.161f,.022f,colour);
                }
                return;
            }
            if (move is not (BernBlow.Cut or BernBlow.ReturnCut or BernBlow.Thrust)) return;
            bool stab = move == BernBlow.Thrust;
            float power = Gate(-.233f,-.058f,.019f,.32f,t) * (blocked ? .42f : 1);
            if (t >= 0 && t < .75f && !blocked) Spray(target,t,stab?.46f:.329f);
            if (power < .01f) return;
            var front = (target - arm.Rest).normalized;
            var right = Vector3.Cross(Vector3.up,front).normalized;
            if (stab)
            {
                // Wind a gold wake around the actual spear shaft, then send it into the ground.
                Vector3 end = arm.Origin;
                for (int j = 0; j < 3; j++)
                {
                    Vector3 a = end;
                    for (int k = 1; k <= 16; k++)
                    {
                        float u = k/16f, phase = u*8.64f + t*16.14f + j*2.0944f;
                        var b = end - front*(u*3.67f) + (right*Cos(phase)+Vector3.up*Sin(phase)) * (.488f*Sin(u*PI));
                        var tint = j == 0 ? Blue : Gold;
                        tint.a = power*.81f*(1-u);
                        Thread(a,b,.079f,tint);
                        a = b;
                    }
                }
                return;
            }
            float sign = move == BernBlow.Cut ? 1 : -1;
            var diagonal = (right + Vector3.up * (sign*.873f)).normalized;
            float travel = Rise(-.179f,.156f,t);
            float lead = (travel-.5f)*4.03f;
            Vector3 Along(float k) => target + diagonal*(sign*k) - front*(k*k*.216f - .127f);
            for (int i = 0; i < 28; i++)
            {
                float u = i/28f;
                float q = lead - 2.76f*u;
                Color tint = sign > 0 ? new Color(.743f,1.617f,3.97f) : new Color(1.35f,.985f,3.14f);
                tint.a = power*(1-u)*1.38f * (1-Rise(1.1f,2.18f,Abs(q)));
                Thread(Along(q),Along(q-.102f),.091f+.126f*Sin(u*PI),tint);
                Vector3 skew = Vector3.up * (.14f*Sin(u*PI));
                tint.a *= .71f;
                Thread(Along(q)+skew,Along(q-.102f)+skew,.024f,tint);
            }
        }

    }
}
