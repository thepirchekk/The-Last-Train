using LastTrain.Config;
using LastTrain.Train;
using NUnit.Framework;
using UnityEngine;

namespace LastTrain.Tests
{
    public sealed class TrainDynamicsTests
    {
        const float Dt = 1f / 60f;

        TrainConfig _config;
        TrainDynamics _dynamics;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<TrainConfig>();
            _dynamics = new TrainDynamics(_config);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_config);
        }

        void Run(float seconds, int notch, bool traction = true, bool deadman = false, bool protection = false)
        {
            var command = new TrainCommand { notch = notch, tractionAllowed = traction, deadmanBrake = deadman, protectionBrake = protection };
            for (var t = 0f; t < seconds; t += Dt)
                _dynamics.Step(Dt, command);
        }

        [Test]
        public void EachTractionNotch_ReachesItsTargetSpeed_WithoutOvershoot()
        {
            for (var notch = 1; notch <= 3; notch++)
            {
                _dynamics.Reset();
                var maxSpeed = 0f;
                var command = new TrainCommand { notch = notch, tractionAllowed = true };
                for (var t = 0f; t < 90f; t += Dt)
                {
                    _dynamics.Step(Dt, command);
                    maxSpeed = Mathf.Max(maxSpeed, _dynamics.Speed);
                }
                var target = _config.tractionTargetSpeeds[notch - 1];
                Assert.AreEqual(target, _dynamics.Speed, 0.6f, $"Ступень {notch}");
                Assert.LessOrEqual(maxSpeed, target + 0.3f, $"Перелёт на ступени {notch}");
            }
        }

        [Test]
        public void HigherNotch_AcceleratesFaster()
        {
            Run(5f, 1);
            var speed1 = _dynamics.Speed;
            _dynamics.Reset();
            Run(5f, 3);
            Assert.Greater(_dynamics.Speed, speed1);
        }

        [Test]
        public void Neutral_CoastsAndSlowsGradually()
        {
            _dynamics.Reset(15f);
            Run(10f, ThrottleNotch.Neutral);
            Assert.Less(_dynamics.Speed, 15f);
            Assert.Greater(_dynamics.Speed, 13.5f, "Выбег должен быть медленным");
        }

        [Test]
        public void BrakeNotches_AreProgressivelyStronger_AndEmergencyIsStrongest()
        {
            var speeds = new float[5];
            var notches = new[] { -1, -2, -3, ThrottleNotch.Emergency };
            for (var i = 0; i < notches.Length; i++)
            {
                _dynamics.Reset(20f);
                Run(3f, notches[i]);
                speeds[i] = _dynamics.Speed;
            }
            Assert.Greater(speeds[0], speeds[1]);
            Assert.Greater(speeds[1], speeds[2]);
            Assert.Greater(speeds[2], speeds[3]);
        }

        [Test]
        public void Braking_StopsTrain_WithoutRollingBack()
        {
            _dynamics.Reset(10f);
            Run(30f, -3);
            Assert.AreEqual(0f, _dynamics.Speed);
            Assert.AreEqual(0f, _dynamics.Acceleration);
        }

        [Test]
        public void JerkIsLimited_ForComfort()
        {
            _dynamics.Reset(10f);
            var command = new TrainCommand { notch = 3, tractionAllowed = true };
            var previous = _dynamics.Acceleration;
            for (var i = 0; i < 120; i++)
            {
                command.notch = i < 60 ? 3 : -3;
                _dynamics.Step(Dt, command);
                Assert.LessOrEqual(Mathf.Abs(_dynamics.Acceleration - previous), _config.maxJerk * Dt + 1e-4f);
                previous = _dynamics.Acceleration;
            }
        }

        [Test]
        public void TractionLocked_DoesNotAccelerate()
        {
            Run(5f, 3, traction: false);
            Assert.AreEqual(0f, _dynamics.Speed);
        }

        [Test]
        public void Deadman_OverridesTraction_WithServiceBrake()
        {
            _dynamics.Reset(15f);
            Run(4f, 3, deadman: true);
            Assert.Less(_dynamics.Speed, 15f - _config.serviceBrakeDeceleration * 2f);
        }

        [Test]
        public void StandingStart_RespondsQuicklyAfterBraking()
        {
            Run(5f, -3);
            Run(1f, 1);
            Assert.Greater(_dynamics.Speed, 0f, "Торможение на стоянке не должно задерживать отправление");
        }
    }
}
