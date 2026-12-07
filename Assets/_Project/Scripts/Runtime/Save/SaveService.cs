using System;
using System.IO;
using UnityEngine;

namespace LastTrain.Save
{
    /// <summary>
    /// Локальное сохранение настроек и рекорда в JSON (Application.persistentDataPath).
    /// Запись идёт через временный файл, чтобы аварийное закрытие не портило сохранение.
    /// </summary>
    public sealed class SaveService
    {
        const string FileName = "save.json";
        const string TempSuffix = ".tmp";
        const string BackupSuffix = ".bak";

        readonly string _path;

        public SaveData Data { get; private set; } = new SaveData();
        public string FilePath => _path;

        public event Action<SaveData> Saved;

        public SaveService() : this(Path.Combine(Application.persistentDataPath, FileName)) { }

        public SaveService(string path)
        {
            _path = path;
        }

        public void Load()
        {
            Data = TryRead(_path);
            if (Data == null)
                Data = TryRead(_path + BackupSuffix);
            if (Data == null)
                Data = new SaveData();

            if (Data.settings == null)
                Data.settings = new SettingsData();
            if (Data.bestRun == null)
                Data.bestRun = new BestRunRecord();
            Data.settings.Clamp();
            Data.version = SaveData.CurrentVersion;
        }

        public void Save()
        {
            try
            {
                var directory = Path.GetDirectoryName(_path);
                if (!string.IsNullOrEmpty(directory))
                    Directory.CreateDirectory(directory);

                var tempPath = _path + TempSuffix;
                File.WriteAllText(tempPath, JsonUtility.ToJson(Data, true));

                if (File.Exists(_path))
                {
                    File.Copy(_path, _path + BackupSuffix, true);
                    File.Delete(_path);
                }
                File.Move(tempPath, _path);

                Saved?.Invoke(Data);
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveService] Не удалось сохранить {_path}: {e}");
            }
        }

        /// <summary>Записывает рекорд, если он лучше сохранённого. Возвращает true для нового рекорда.</summary>
        public bool SubmitRun(BestRunRecord run)
        {
            if (run == null)
                return false;

            run.hasRecord = true;
            if (!run.IsBetterThan(Data.bestRun))
                return false;

            Data.bestRun = run;
            Save();
            return true;
        }

        static SaveData TryRead(string path)
        {
            try
            {
                if (!File.Exists(path))
                    return null;
                var json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json))
                    return null;
                return JsonUtility.FromJson<SaveData>(json);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SaveService] Повреждённый файл сохранения {path}: {e.Message}");
                return null;
            }
        }
    }
}
