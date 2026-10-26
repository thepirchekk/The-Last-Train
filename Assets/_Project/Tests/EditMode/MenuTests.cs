using LastTrain.Core;
using LastTrain.Menu;
using LastTrain.Save;
using NUnit.Framework;

namespace LastTrain.Tests
{
    public sealed class MenuTests
    {
        [Test]
        public void Volume_MapsToMixerDecibels()
        {
            Assert.That(AudioVolumeApplier.ToDecibels(1f), Is.EqualTo(0f).Within(1e-4f));
            Assert.That(AudioVolumeApplier.ToDecibels(0.5f), Is.EqualTo(-6.02f).Within(0.01f));
            Assert.That(AudioVolumeApplier.ToDecibels(0f), Is.EqualTo(-80f), "ноль — полная тишина");
        }

        [Test]
        public void RecordText_ShowsBestRunOrPlaceholder()
        {
            Assert.That(MainMenuController.RecordText(new BestRunRecord()), Is.EqualTo("РЕКОРДА ПОКА НЕТ"));

            var record = new BestRunRecord { hasRecord = true, victory = true, passengersSaved = 42, runTimeSeconds = 754f };
            Assert.That(MainMenuController.RecordText(record), Is.EqualTo("РЕКОРД: ДОЕХАЛИ, ПАССАЖИРОВ 42, 12:34"));

            record.victory = false;
            record.stationReached = 5;
            Assert.That(MainMenuController.RecordText(record), Does.StartWith("РЕКОРД: СТАНЦИЯ 5"));
        }
    }
}
