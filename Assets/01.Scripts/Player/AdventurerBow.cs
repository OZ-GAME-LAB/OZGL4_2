using System.IO;
using UnityEngine;

// BowLite의 몸체와 시위는 메시 하나를 쓴다. 원본을 그대로 두고 연사 중에만 이 인스턴스의 정점을 움직인다.
internal sealed class AdventurerBow
{
    readonly Vector3[] source, vertices, normals, binding;
    readonly Vector4[] tangents;
    readonly Vector2[] uv;
    readonly int[] indices;
    readonly Vector3[] ring = new Vector3[6], moved = new Vector3[6];
    readonly float[] along = new float[6];
    readonly Vector3 joint, direction, middle;
    readonly float half;
    MeshFilter owner;
    Mesh original, drawn;
    public bool Active => owner && drawn && owner.sharedMesh == drawn;
    public Vector3 Top => owner.transform.TransformPoint(moved[5]);
    public Vector3 Bottom => owner.transform.TransformPoint(moved[0]);
    public Vector3 Nock => owner.transform.TransformPoint(moved[2]);

    // 원본 메시의 읽기 설정을 바꾸지 않도록 모험가 활 데이터에만 정점과 시위 연결 정보를 함께 보관한다.
    internal AdventurerBow(BinaryReader reader)
    {
        if (reader.ReadInt32()!=120137) throw new InvalidDataException("시위 형식이 맞지 않습니다.");
        int count = reader.ReadInt32(), length = reader.ReadInt32();
        if (count!=2547 || length!=10458) throw new InvalidDataException("활의 정점 수를 확인하세요.");
        source = new Vector3[count];
        vertices = new Vector3[count];
        normals = new Vector3[count];
        tangents = new Vector4[count];
        uv = new Vector2[count];
        indices = new int[length];
        binding = new Vector3[count];
        Vector3 Read3() => new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
        for (int i=0; i<count; ++i)
        {
            source[i] = Read3();
            normals[i] = Read3();
            tangents[i] = new Vector4(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
            uv[i] = new Vector2(reader.ReadSingle(),reader.ReadSingle());
        }
        for (int i=0; i<length; ++i)
        {
            indices[i] = reader.ReadInt32();
            if ((uint)indices[i]>=(uint)count) throw new InvalidDataException("활의 정점 번호를 확인하세요.");
        }
        for (int i=0; i<count; ++i) binding[i] = Read3();
        for (int i=0; i<ring.Length; ++i)
        {
            ring[i] = Read3();
            along[i] = reader.ReadSingle();
        }
        joint = (ring[5]-ring[0]).normalized;
        middle = (ring[5]+ring[0])*.5f;
        half = Vector3.Distance(ring[0],ring[5])*.5f;
        direction = Vector3.ProjectOnPlane(new Vector3(.00113f,0,.00614f)-ring[2],joint).normalized;
    }

    public void Attach(Transform bow)
    {
        Restore();
        foreach (var filter in bow.GetComponentsInChildren<MeshFilter>(true))
        {
            var mesh = filter.sharedMesh;
            if (!mesh || mesh.vertexCount != source.Length || mesh.subMeshCount!=1 ||
                mesh.GetIndexCount(0)!=indices.Length) continue;
            if (!drawn)
            {
                drawn = new Mesh { name = "BowLite (draw)", hideFlags = HideFlags.HideAndDontSave };
                drawn.MarkDynamic();
                drawn.vertices = source;
                drawn.normals = normals;
                drawn.tangents = tangents;
                drawn.uv = uv;
                drawn.triangles = indices;
            }
            if (Vector3.Distance(mesh.bounds.size,drawn.bounds.size)>.00001f) continue;
            owner = filter;
            original = mesh;
            System.Array.Copy(ring,moved,ring.Length);
            filter.sharedMesh = drawn;
            return;
        }
    }

    public void Restore()
    {
        if (Active) owner.sharedMesh = original;
        owner = null;
        original = null;
        if (drawn)
        {
            drawn.vertices = source;
            drawn.RecalculateBounds();
        }
    }

    public void Dispose()
    {
        Restore();
        if (drawn) Object.Destroy(drawn);
        drawn = null;
    }

    public void Pull(Vector3 fingers, float amount, float age)
    {
        if (!Active) return;
        var grip = amount>0 ? owner.transform.InverseTransformPoint(fingers) : ring[2];
        Vector3 nock = Vector3.Lerp(ring[2],grip,amount);
        if (age>=3 && age<=8)
            nock += direction*(.000155f*Mathf.Sin((age-2)*1.68f)*Mathf.Exp(-(age-3)*.46f));

        // 양 끝이 함께 휘어야 시위를 끝까지 당겨도 늘어지거나 활대에서 분리되지 않는다.
        Vector3 offset = nock-middle;
        float axial = Vector3.Dot(offset,joint);
        Vector3 radial = offset-joint*axial;
        float depth = Mathf.Max(0,-Vector3.Dot(radial,direction));
        Vector3 back = -direction*((.205f+.132f*Mathf.Clamp01(depth/half))*depth);
        float area = Mathf.Max(1e-8f,half*half-axial*axial);
        var close = joint*(half*(1-Mathf.Sqrt(Mathf.Clamp01(1-(radial-back).sqrMagnitude/area))));
        moved[0] = ring[0]+back+close;
        moved[5] = ring[5]+back-close;
        moved[2] = nock;
        for (int i=1; i<=4; ++i)
            if (i!=2) moved[i] = Vector3.Lerp(nock,moved[i<2?0:5],Mathf.Abs(along[i]));
        for (int i=0; i<vertices.Length; ++i)
        {
            var map = binding[i];
            int id = (int)map.x;
            vertices[i] = source[i]+(id>=1 && id<=4 ? moved[id]-ring[id] : (back-close*map.z)*map.y);
        }
        drawn.vertices = vertices;
        drawn.RecalculateBounds();
    }
}