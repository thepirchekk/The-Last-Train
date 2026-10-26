using LastTrain.Score;
using NUnit.Framework;

namespace LastTrain.Tests
{
    public sealed class RunStatsTests
    {
        [Test]
        public void Record_CarriesTheRunResult()
        {
            var stats = new RunStats { victory = true, passengersSaved = 30, passengersTotal = 40, hullFraction = 0.5f, timeSeconds = 600f, stationsReached = 13 };
            var record = stats.ToRecord();

            Assert.That(record.hasRecord, Is.True);
            Assert.That(record.victory, Is.True);
            Assert.That(record.passengersSaved, Is.EqualTo(30));
            Assert.That(record.hullRemaining, Is.EqualTo(0.5f));
            Assert.That(record.stationReached, Is.EqualTo(13));
        }

        [Test]
        public void BodyText_ListsAllGddStats()
        {
            var stats = new RunStats
            {
                lastStation = "Сокольники", segment = 4, passengersSaved = 0, passengersTotal = 25,
                crawlersKilled = 3, brutesStunned = 1, shocksUsed = 5, shocksHit = 3, hornsUsed = 4, hornsEffective = 2,
                timeSeconds = 125f, hullFraction = 0f, newRecord = true
            };
            var text = ResultsScreen.BodyText(stats);

            StringAssert.Contains("Сокольники", text);
            StringAssert.Contains("ПЕРЕГОН 4", text);
            StringAssert.Contains("спасено 0 из 25", text);
            StringAssert.Contains("ПОЛЗУНОВ уничтожено: 3", text);
            StringAssert.Contains("ГРОМИЛ оглушено: 1", text);
            StringAssert.Contains("РАЗРЯДЫ: 5, с попаданием 3", text);
            StringAssert.Contains("ГУДКИ: 4, успешных 2", text);
            StringAssert.Contains("ВРЕМЯ: 2:05", text);
            StringAssert.Contains("ПРОЧНОСТЬ: 0%", text);
            StringAssert.Contains("НОВЫЙ РЕКОРД", text);
        }
    }
}
