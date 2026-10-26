using LastTrain.Config;
using LastTrain.Motion;
using NUnit.Framework;
using UnityEngine;

namespace LastTrain.Tests
{
    public sealed class MotionFilterTests
    {
        const float Dt = 1f / 72f;

        MotionConfig _config;
        MotionFilter _filter;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<MotionConfig>();
            _filter = new MotionFilter(_config);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_config);
        }

        /// <summary>Гоняет фильтр и возвращает наибольшее изменение угла за шаг, град/с.</summary>
        float Run(float seconds, float longitudinal, float lateral, bool neutral = false)
        {
            var maxRate = 0f;
            for (var t = 0f; t < seconds; t += Dt)
            {
                var pitch = _filter.Pitch;
                var roll = _filter.Roll;
                _filter.Step(Dt, longitudinal, lateral, neutral);
                maxRate = Mathf.Max(maxRate, Mathf.Abs(_filter.Pitch - pitch) / Dt, Mathf.Abs(_filter.Roll - roll) / Dt);
            }
            return maxRate;
        }

        [Test]
        public void Braking_TiltsForward_Acceleration_TiltsBack()
        {
            Run(3f, -1.2f, 0f);
            Assert.That(_filter.Pitch, Is.GreaterThan(1f), "торможение — наклон вперёд");

            Run(4f, 1.0f, 0f);
            Assert.That(_filter.Pitch, Is.LessThan(-1f), "разгон — наклон назад");
        }

        [Test]
        public void HugeInputs_AreClampedToLimits_AndRateLimited()
        {
            var rate = Run(3f, -50f, 50f);
            Assert.That(_filter.Pitch, Is.EqualTo(_config.maxPitch).Within(1e-3f));
            Assert.That(_filter.Roll, Is.EqualTo(_config.maxRoll).Within(1e-3f));
            Assert.That(rate, Is.LessThanOrEqualTo(_config.maxAngularSpeed + 0.01f), "без рывков: скорость угла ограничена");
        }

        [Test]
        public void Neutral_ReturnsToZero_AtReturnSpeed()
        {
            Run(3f, -50f, -50f);
            var rate = Run(_config.maxPitch / _config.returnToNeutralSpeed + 0.1f, -50f, -50f, neutral: true);

            Assert.That(_filter.IsNeutral, Is.True, $"pitch {_filter.Pitch} roll {_filter.Roll}");
            Assert.That(rate, Is.LessThanOrEqualTo(_config.returnToNeutralSpeed + 0.01f));
        }

        [Test]
        public void Impulse_JoltsAndFadesToZero_WithinLimits()
        {
            _filter.AddImpulse(1f, 0.5f);
            var peak = 0f;
            var maxRate = 0f;
            for (var t = 0f; t < 2f; t += Dt)
            {
                var pitch = _filter.Pitch;
                _filter.Step(Dt, 0f, 0f, false);
                peak = Mathf.Max(peak, Mathf.Abs(_filter.Pitch));
                maxRate = Mathf.Max(maxRate, Mathf.Abs(_filter.Pitch - pitch) / Dt);
            }

            Assert.That(peak, Is.GreaterThan(1f), "толчок заметен");
            Assert.That(peak, Is.LessThanOrEqualTo(_config.maxPitch));
            Assert.That(maxRate, Is.LessThanOrEqualTo(_config.impulseAngularSpeed + 0.01f));
            Assert.That(_filter.ActiveImpulses, Is.Zero);
            Assert.That(Mathf.Abs(_filter.Pitch), Is.LessThan(0.05f), "после толчка — снова нейтраль");
        }

        [Test]
        public void Neutral_DropsPendingImpulses()
        {
            _filter.AddImpulse(1f, 0f);
            Run(0.05f, 0f, 0f);
            Run(2f, 0f, 0f, neutral: true);

            Assert.That(_filter.ActiveImpulses, Is.Zero);
            Assert.That(_filter.IsNeutral, Is.True);
        }

        [Test]
        public void LateralAcceleration_GivesRoll_InSameDirection()
        {
            Run(3f, 0f, 1f);
            Assert.That(_filter.Roll, Is.GreaterThan(1f));
            Run(4f, 0f, -1f);
            Assert.That(_filter.Roll, Is.LessThan(-1f));
        }
    }
}
