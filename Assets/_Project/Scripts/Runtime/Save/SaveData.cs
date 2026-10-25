using System;
using UnityEngine;

namespace LastTrain.Save
{
    /// <summary>
    /// Корневой объект сохранения. Только простые сериализуемые значения, без ссылок на UnityEngine.Object.
    /// </summary>
    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        public int launchCount;
        public SettingsData settings = new();
        public BestRunRecord bestRun = new();
    }

    /// <summary>
    /// Настройки игрока (GDD, раздел 5). Комфортные настройки и сила FutuRift добавятся позже.
    /// </summary>
    [Serializable]
    public sealed class SettingsData
    {
        [Range(0f, 1f)] public float masterVolume = 1f;
        [Range(0f, 1f)] public float sfxVolume = 1f;
        [Range(0f, 1f)] public float musicVolume = 0.8f;

        public void Clamp()
        {
            masterVolume = Mathf.Clamp01(masterVolume);
            sfxVolume = Mathf.Clamp01(sfxVolume);
            musicVolume = Mathf.Clamp01(musicVolume);
        }
    }

    /// <summary>
    /// Лучший результат (GDD, раздел 15).
    /// </summary>
    [Serializable]
    public sealed class BestRunRecord
    {
        public bool hasRecord;
        public bool victory;
        public int passengersSaved;
        public int passengersTotal;
        public float hullRemaining;
        public float runTimeSeconds;
        public int stationReached;

        /// <summary>
        /// Главная метрика — спасённые пассажиры при победе; при равенстве — больше прочности, затем меньше времени.
        /// Победа всегда лучше поражения.
        /// </summary>
        public bool IsBetterThan(BestRunRecord other)
        {
            if (other == null || !other.hasRecord)
                return hasRecord;
            if (victory != other.victory)
                return victory;
            if (!victory)
            {
                if (stationReached != other.stationReached)
                    return stationReached > other.stationReached;
            }
            if (passengersSaved != other.passengersSaved)
                return passengersSaved > other.passengersSaved;
            if (!Mathf.Approximately(hullRemaining, other.hullRemaining))
                return hullRemaining > other.hullRemaining;
            return runTimeSeconds < other.runTimeSeconds;
        }
    }
}
