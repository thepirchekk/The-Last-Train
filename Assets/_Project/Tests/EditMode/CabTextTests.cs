using LastTrain.Cockpit;
using LastTrain.Train;
using NUnit.Framework;

namespace LastTrain.Tests
{
    public sealed class CabTextTests
    {
        [Test]
        public void NotchText_CoversAllPositions()
        {
            Assert.That(DriverInstruments.NotchText(ThrottleNotch.Neutral), Is.EqualTo("ВЫБЕГ"));
            Assert.That(DriverInstruments.NotchText(2), Is.EqualTo("ТЯГА 2"));
            Assert.That(DriverInstruments.NotchText(-3), Is.EqualTo("ТОРМОЗ 3"));
            Assert.That(DriverInstruments.NotchText(ThrottleNotch.Emergency), Is.EqualTo("ЭКСТРЕННОЕ"));
        }

        [Test]
        public void RunMessages_FormatSegmentsAndStations()
        {
            Assert.That(RunMessages.SegmentText(0), Is.EqualTo("ПЕРЕГОН 1"));
            Assert.That(RunMessages.StationText("Сокольники", false), Is.EqualTo("СТАНЦИЯ «Сокольники»"));
            Assert.That(RunMessages.StationText("Парк культуры", true), Is.EqualTo("ПАРК КУЛЬТУРЫ"));
        }
    }
}
