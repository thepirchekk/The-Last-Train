using LastTrain.World;
using NUnit.Framework;

namespace LastTrain.Tests
{
    public sealed class TunnelDetailTests
    {
        [Test]
        public void DetailRoll_IsDeterministic_AndUniform()
        {
            Assert.That(TunnelStreamer.DetailRoll(123), Is.EqualTo(TunnelStreamer.DetailRoll(123)), "тоннель одинаков в каждой поездке");

            // На маршруте ~1450 сегментов: доля «редких» деталей должна быть близка к заданной.
            const int count = 1450;
            var rare = 0;
            for (var i = 0; i < count; i++)
            {
                var roll = TunnelStreamer.DetailRoll(i);
                Assert.That(roll, Is.InRange(0f, 1f));
                if (roll < 0.06f)
                    rare++;
            }
            Assert.That(rare / (float)count, Is.EqualTo(0.06f).Within(0.025f));
        }
    }
}
