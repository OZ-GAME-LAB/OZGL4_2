using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace OZGL4.Save
{
#if UNITY_EDITOR
    // 격리 검증에서만 폴더별 Editor 세션 값을 쓴다. 일반 Play는 기존 계정 키를 유지한다.
    internal static class EditorGamePrefs
    {
        static string Key(string name) => "GameLab.Test/" + RunSaveFile.SaveDirectory + "/" + name;

        internal static int GetInt(string name, int fallback) => RunSaveFile.Isolated
            ? UnityEditor.SessionState.GetInt(Key(name), fallback) : PlayerPrefs.GetInt(name, fallback);
        internal static string GetString(string name, string fallback) => RunSaveFile.Isolated
            ? UnityEditor.SessionState.GetString(Key(name), fallback) : PlayerPrefs.GetString(name, fallback);

        internal static void SetInt(string name, int value)
        {
            if (RunSaveFile.Isolated) UnityEditor.SessionState.SetInt(Key(name), value);
            else PlayerPrefs.SetInt(name, value);
        }

        internal static void SetString(string name, string value)
        {
            if (RunSaveFile.Isolated) UnityEditor.SessionState.SetString(Key(name), value);
            else PlayerPrefs.SetString(name, value);
        }

        internal static void DeleteKey(string name)
        {
            if (RunSaveFile.Isolated) UnityEditor.SessionState.EraseInt(Key(name));
            else PlayerPrefs.DeleteKey(name);
        }

        internal static void Save()
        {
            if (!RunSaveFile.Isolated) PlayerPrefs.Save();
        }
    }
#endif

    /// <summary>
    /// 판 저장 파일 읽기와 쓰기.
    /// 임시 파일에 끝까지 쓴 다음 원래 파일과 바꾸므로, 쓰는 도중에 꺼져도 직전 저장이 남는다.
    /// 바꾸기 전의 파일은 .bak 으로 남겨 두고 원래 파일을 읽을 수 없을 때 대신 읽는다.
    /// </summary>
    public sealed class RunSaveFile
    {
        const string FileName = "run-save.json";

        readonly string path, temp, backup;

        public RunSaveFile() : this(Path.Combine(SaveDirectory, FileName)) { }

        internal static bool Isolated
        {
            get
            {
#if UNITY_EDITOR
                return !string.IsNullOrEmpty(UnityEditor.SessionState.GetString("GameLab.RunSave.TestDirectory", ""));
#else
                return false;
#endif
            }
        }

        internal static string SaveDirectory
        {
            get
            {
#if UNITY_EDITOR
                // 전찬우 · 에디터의 재시작 검사에서만 별도 폴더를 지정해 플레이어의 저장을 보호한다.
                return UnityEditor.SessionState.GetString("GameLab.RunSave.TestDirectory", Application.persistentDataPath);
#else
                return Application.persistentDataPath;
#endif
            }
        }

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
        public RunSaveData Read(Func<RunSaveData, bool> accept) => Read(accept, null);

        internal RunSaveData Read(Func<RunSaveData, bool> accept, Func<RunSaveData, bool> closed)
        {
            foreach (string file in new[] { path, backup })
            {
                RunSaveData data = Parse(file);
                if (data != null && (data.finished || closed?.Invoke(data) == true)) return null;
                if (data != null && accept(data)) return data;
            }
            return null;
        }

        // 전찬우 · 끝난 판은 종료 표시를 남겨 이전 지도 백업으로 다시 시작하지 않게 한다.
        public bool MarkFinished() => MarkFinished(Array.Empty<ThreadSave>());

        internal bool MarkFinished(ThreadSave[] unpaid) =>
            Write(new RunSaveData { finished = true, deferredThreads = unpaid });

        // 종료 표식이 있는 판도 정산 대기분만 이어받는다. 이전 지도를 다시 열지 않는다.
        internal ThreadSave[] ReadDeferred(out string activeRun)
        {
            var data = Parse(path) ?? Parse(backup);
            activeRun = data?.threads?.run;
            return data?.deferredThreads;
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