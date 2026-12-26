using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using OZGL4.Monsters;

namespace OZGL4.MonsterEditor
{
    // 모델 원본이나 Read/Write 설정을 변경하지 않고 기존 메시 위에 변형량만 결합한다.
    [ScriptedImporter(1, "bossphase")]
    public sealed class BossPhaseImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext ctx)
        {
            using var stream = new GZipStream(File.OpenRead(ctx.assetPath), CompressionMode.Decompress);
            using var r = new BinaryReader(stream);
            int Int() => r.ReadInt32();
            float F() => r.ReadSingle();
            Vector3 V() => new(F(), F(), F());
            Vector4 ColorData() => new(F(), F(), F(), F());
            Pose ReadPose() => new(V(), new Quaternion(F(), F(), F(), F()));
            T[] Read<T>(int n, System.Func<T> next)
            {
                var result = new T[n];
                for (int i = 0; i < n; i++) result[i] = next();
                return result;
            }

            var asset = ScriptableObject.CreateInstance<BossPhaseAsset>();
            asset.name = Path.GetFileNameWithoutExtension(ctx.assetPath);
            ctx.AddObjectToAsset("phase", asset);
            ctx.SetMainObject(asset);
            int channels = 0;
            asset.skins = new BossPhaseAsset.Skin[Int()];
            for (int i = 0; i < asset.skins.Length; i++)
            {
                string part = r.ReadString(), guid = r.ReadString();
                long id = r.ReadInt64();
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path)) throw new InvalidDataException($"{part} missing model {guid}");
                ctx.DependsOnArtifact(path);
                Mesh original = null;
                foreach (var source in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (source is Mesh candidate && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(
                            source, out _, out long local) && local == id)
                        original = candidate;
                int count = Int();
                if (!original || original.vertexCount != count)
                    throw new InvalidDataException($"Incompatible boss mesh {part} in {path}");
                var mesh = Instantiate(original);
                mesh.name = part;
                mesh.colors = Read<Color>(count, () => ColorData());
                mesh.SetUVs(3, Read(count, V));
                int shapes = Int();
                for (int index = 0; index < shapes; index++)
                    mesh.AddBlendShapeFrame($"Phase {index}", 100, Read(count, V), Read(count, V), null);
                ctx.AddObjectToAsset("skin_" + part, mesh);
                asset.skins[i] = new BossPhaseAsset.Skin { name = part, mesh = mesh, shapes = shapes };
                channels += shapes;
            }

            asset.horns = new BossPhaseAsset.Horn[Int()];
            for (int i = 0; i < asset.horns.Length; i++)
            {
                int joint = Int();
                var pivot = V();
                int count = Int();
                var mesh = new Mesh
                {
                    name = $"Horn {i}", vertices = Read(count, V),
                    colors = Read<Color>(count, () => ColorData()),
                    uv = Read(count, () => new Vector2(F(), F())), triangles = Read(Int(), Int)
                };
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                ctx.AddObjectToAsset($"horn_{i}", mesh);
                asset.horns[i] = new BossPhaseAsset.Horn { parent = joint, pivot = pivot, mesh = mesh };
            }

            asset.joints = Read(Int(), r.ReadString);
            asset.first = Int();
            asset.scaleRoot = Int();
            asset.head = Int();
            asset.chest = Int();
            asset.peak = Int();
            asset.lead = Int();
            asset.rate = Int();
            asset.eventFrame = Int();
            asset.landing = Int();
            asset.departure = Int();
            asset.returning = Int();
            int frames = Int();
            asset.groundedLift = F();
            asset.transition = Read(frames * (asset.joints.Length - asset.first), ReadPose);
            asset.scale = Read(frames, F);
            asset.clearance = Read(frames, F);
            asset.weights = Read(frames * (channels + asset.horns.Length), F);
            BossPhaseAsset.LightSample Light() => new()
            {
                core = ColorData(), glow = ColorData(), phase = ColorData(), gain = ColorData(), ridge = ColorData()
            };
            asset.lights = Read(frames, Light);
            asset.strikeLights = Read(Int(), Light);
            int length = Int();
            if (length > 0)
            {
                int width = Int();
                asset.path = Read(length, V);
                asset.progress = Read(length, F);
                asset.fracture = Read(length, F);
                asset.leap = Read(length * width, ReadPose);
            }
            if (stream.ReadByte() != -1) throw new InvalidDataException("Unexpected boss motion data");
        }
    }
}
