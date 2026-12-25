using System;
using System.IO;
using System.Text;
using OZGL4.Collection;
using UnityEngine;

namespace OZGL4.Save
{
    // 한 세대가 끊겨도 직전 정상본을 덮어쓰지 않는다. 모험 저장 경로와 같은 격리 설정을 따른다.
    internal sealed class BagCollectionStore
    {
        readonly string directory, a, b, marker;
        internal bool Recovered { get; private set; }

        internal BagCollectionStore(string directory)
        {
            this.directory = directory;
            a = Path.Combine(directory, "bag-collection.a.json");
            b = Path.Combine(directory, "bag-collection.b.json");
            marker = Path.Combine(directory, "bag-collection.initialized");
        }

        static BagProfile Read(string path, out bool exists)
        {
            exists = true;
            string text;
            try { text = File.ReadAllText(path, Encoding.UTF8); }
            catch (FileNotFoundException) { exists = false; return null; }
            try
            {
                var data = JsonUtility.FromJson<BagProfile>(text);
                if (data != null && data.schema > 2) throw new IOException("새 버전의 가방 수집 기록입니다.");
                // JsonUtility가 누락 필드를 빈 값으로 채운 경우도 정상 저장으로 인정하지 않는다.
                if (data == null) return null;
                if (data.schema == 1)
                {
                    data.treants = new();
                    data.seenEndings = new();
                    data.bestLoop = data.bestFloor = 0;
                }
                if (!data.Valid()) return null;
                string canonical = JsonUtility.ToJson(data);
                if (data.schema == 1)
                {
                    int suffix = canonical.LastIndexOf(",\"treants\":", StringComparison.Ordinal);
                    if (suffix < 0) return null;
                    canonical = canonical.Substring(0, suffix) + "}";
                }
                if (canonical == text) return data;
            }
            catch (ArgumentException) { }
            return null;
        }

        BagProfile Latest(out string target)
        {
            var left = Read(a, out bool hasA);
            var right = Read(b, out bool hasB);
            if (left == null && right == null && (hasA || hasB || File.Exists(marker)))
                throw new IOException("읽을 수 있는 가방 수집 기록이 없습니다.");
            if (left != null && right != null && left.revision == right.revision &&
                JsonUtility.ToJson(left) != JsonUtility.ToJson(right))
                throw new IOException("같은 버전의 가방 수집 기록이 서로 다릅니다.");
            Recovered = hasA && left == null || hasB && right == null;
            bool useLeft = left != null && (right == null || left.revision >= right.revision);
            target = useLeft ? b : a;
            return useLeft ? left : right;
        }

        internal BagCollection Open(Func<BagProfile> migrate)
        {
            try
            {
                Directory.CreateDirectory(directory);
                var profile = Latest(out _);
                if (profile == null || profile.schema == 1)
                {
                    profile = profile == null ? migrate() : BagRules.Upgrade(profile, migrate());
                    if (!Write(profile)) return null;
                }
                if (!File.Exists(marker)) File.WriteAllText(marker, "1");
                return new BagCollection(profile, Write);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[BagCollection] " + e.Message);
                return null;
            }
        }

        internal bool Write(BagProfile next)
        {
            if (!next.Valid()) return false;
            string text = JsonUtility.ToJson(next);
            try
            {
                var old = Latest(out string target);
                // 직전 시도에서 쓰기는 끝났지만 확인만 실패했을 수 있다.
                if (old?.revision == next.revision) return JsonUtility.ToJson(old) == text;
                if ((old?.revision ?? 0) + 1 != next.revision) return false;
                byte[] bytes = Encoding.UTF8.GetBytes(text);
                // 최초 저장 중 중단돼도 반쪽 파일을 이전 완료로 오인하지 않는다.
                string path = old == null ? target + ".initial" : target;
                using (var file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    file.Write(bytes, 0, bytes.Length);
                    file.Flush(true);
                }
                if (old == null) File.Move(path, target);
                return File.ReadAllText(target, Encoding.UTF8) == text;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[BagCollection] " + e.Message);
                return false;
            }
        }
    }
}
