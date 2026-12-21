using UnityEngine;
using System;

namespace OZGL4.Monsters
{
    internal sealed class KnightMantle
    {
        readonly Vector3[] drape, points;
        readonly int[] address;
        readonly int stride, samples;
        readonly Mesh mantel;
        readonly Vector3[] normals, originalNormals, sumNormal, originalFaces;
        readonly Quaternion[] turns;
        int previous = -1;
        Vector3 last;
        void FaceNormals()
        {
            Array.Clear(sumNormal, 0, sumNormal.Length);
            for (int i = 0; i < address.Length; i += 3)
            {
                if (address[i] < 0 || address[i + 1] < 0 || address[i + 2] < 0)
                    continue;
                var normal = Vector3.Cross(points[i + 1] - points[i], points[i + 2] - points[i]);
                for (int k = i; k < i + 3; k++)
                    sumNormal[address[k]] += normal;
            }
        }

        public KnightMantle(Mesh m, KnightRegalia data)
        {
            mantel = m;
            stride = data.stride;
            drape = data.drape;
            samples = drape.Length / stride - 1;
            points = m.vertices;
            address = data.clothIndices;
            sumNormal = new Vector3[stride];
            turns = new Quaternion[stride];
            originalNormals = m.normals;
            normals = m.normals;
            FaceNormals();
            originalFaces = (Vector3[])sumNormal.Clone();
        }

        public void Move(int n, Vector3 force)
        {
            n = Mathf.Clamp(n, 0, samples - 1);
            if (previous == n && last == force)
                return;
            previous = n;
            last = force;
            var offset = stride * (1 + n);
            for (int i = 0; i < points.Length; i++)
                if (address[i] >= 0)
                {
                    var pos = drape[offset + address[i]];
                    float fall = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.17f, -1.39f, pos.y));
                    points[i] = pos + force * fall;
                }

            FaceNormals();
            for (int j = 0; j < stride; j++)
                turns[j] = (originalFaces[j].sqrMagnitude < 1e-16f || sumNormal[j].sqrMagnitude < 1e-16f) ? Quaternion.identity : Quaternion.FromToRotation(originalFaces[j].normalized, sumNormal[j].normalized);
            for (int i = 0; i < points.Length; i++)
                if (address[i] >= 0)
                    normals[i] = turns[address[i]] * originalNormals[i];
            mantel.vertices = points;
            mantel.normals = normals;
            mantel.RecalculateBounds();
        }
    }
}
