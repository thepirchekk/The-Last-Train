using System;
using LastTrain.Save;

namespace LastTrain.Score
{
    /// <summary>Статистика одной поездки (GDD, раздел 15). Живёт только в сцене поездки, на диск попадает лишь рекорд.</summary>
    [Serializable]
    public sealed class RunStats
    {
        public bool victory;
        /// <summary>Сколько станций пройдено: 0 — не выехал из депо.</summary>
        public int stationsReached;
        public string lastStation = "ДЕПО";
        public int segment;
        public int passengersSaved;
        public int passengersTotal;
        public int crawlersKilled;
        public int brutesStunned;
        public int shocksUsed;
        public int shocksHit;
        public int hornsUsed;
        public int hornsEffective;
        public float timeSeconds;
        public float hullFraction;
        public bool newRecord;

        public BestRunRecord ToRecord() => new()
        {
            hasRecord = true,
            victory = victory,
            passengersSaved = passengersSaved,
            passengersTotal = passengersTotal,
            hullRemaining = hullFraction,
            runTimeSeconds = timeSeconds,
            stationReached = stationsReached
        };

        public static string FormatTime(float seconds)
        {
            var total = Math.Max(0, (int)seconds);
            return $"{total / 60}:{total % 60:00}";
        }
    }
}
