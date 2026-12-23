using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace OZGL4.Save
{
    /// <summary>
    /// 판 저장 파일 읽기와 쓰기.
    /// 임시 파일에 끝까지 쓴 다음 원래 파일과 바꾸므로, 쓰는 도중에 꺼져도 직전 저장이 남는다.
    /// 바꾸기 전의 파일은 .bak 으로 남겨 두고 원래 파일을 읽을 수 없을 때 대신 읽는다.
    /// </summary>
    public sealed class RunSaveFile
    {
        const string FileName = "run-save.json";

        readonly string path, temp, backup;

        public RunSaveFile() : this(Path.Combine(Application.persistentDataPath, FileName)) { }

        internal RunSaveFile(string path)
        {
            this.path = path;
            temp = path + ".tmp";
            backup = path + ".bak";
        }

        /// <summary>저장한다. 실패하면 이전 저장을 그대로 두고 false</summary>
        public bool Write(RunSaveData data)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(data));
                using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    // 운영체제 버퍼에 남기지 않고 디스크까지 내보낸다
                    stream.Flush(true);
                }
                if (File.Exists(path)) File.Replace(temp, path, backup);
                else File.Move(temp, path);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[RunSave] 판을 저장하지 못했습니다. " + e.Message);
                return false;
            }
        }

        /// <summary>원래 파일, 백업 순서로 읽어 accept 를 통과한 첫 저장을 돌려준다. 없으면 null</summary>
        public RunSaveData Read(Func<RunSaveData, bool> accept)
        {
            foreach (string file in new[] { path, backup })
            {
                RunSaveData data = Parse(file);
                if (data != null && accept(data)) return data;
            }
            return null;
        }

        /// <summary>판이 끝났을 때 지운다. 원래 파일을 마지막에 지워 백업만 남는 경우를 막는다</summary>
        public bool Delete()
        {
            try
            {
                File.Delete(backup);
                File.Delete(temp);
                File.Delete(path);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[RunSave] 끝난 판의 저장을 지우지 못했습니다. " + e.Message);
                return false;
            }
        }

        static RunSaveData Parse(string file)
        {
            try
            {
                if (!File.Exists(file)) return null;
                var data = JsonUtility.FromJson<RunSaveData>(File.ReadAllText(file, Encoding.UTF8));
                if (data != null && data.version == RunSaveData.CurrentVersion) return data;
                Debug.LogWarning("[RunSave] 형식이 다른 저장이라 이어하기에 쓰지 않습니다. " + file);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
            {
                Debug.LogWarning("[RunSave] 저장을 읽지 못했습니다. " + e.Message);
            }
            return null;
        }
    }
}