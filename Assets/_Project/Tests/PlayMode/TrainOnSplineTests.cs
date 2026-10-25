using System.Collections;
using LastTrain.Config;
using LastTrain.Train;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;
using UnityEngine.TestTools;

namespace LastTrain.Tests
{
    public sealed class TrainOnSplineTests
    {
        sealed class FixedThrottle : IThrottleInput
        {
            public int Notch { get; set; }
            public bool DeadmanActive { get; set; }
        }

        GameObject _trackGo;
        GameObject _trainGo;
        TrainConfig _config;

        [SetUp]
        public void SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            _config = ScriptableObject.CreateInstance<TrainConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            Object.Destroy(_trackGo);
            Object.Destroy(_trainGo);
            Object.Destroy(_config);
        }

        SplineTrack CreateTrack(params float3[] knots)
        {
            _trackGo = new GameObject("Track");
            var container = _trackGo.AddComponent<SplineContainer>();
            var spline = new Spline();
            foreach (var knot in knots)
                spline.Add(knot, TangentMode.AutoSmooth);
            container.Spline = spline;
            return _trackGo.AddComponent<SplineTrack>();
        }

        TrainController CreateTrain(SplineTrack track, IThrottleInput throttle, float startDistance = 0f)
        {
            _trainGo = new GameObject("Train");
            _trainGo.SetActive(false);
            var train = _trainGo.AddComponent<TrainController>();
            TestUtil.SetField(train, "config", _config);
            TestUtil.SetField(train, "track", track);
            TestUtil.SetField(train, "startDistance", startDistance);
            _trainGo.SetActive(true);
            train.SetThrottle(throttle);
            return train;
        }

        [Test]
        public void StraightTrack_LengthAndPoseMatchArcLength()
        {
            var track = CreateTrack(new float3(0, 0, 0), new float3(0, 0, 50), new float3(0, 0, 100));
            track.Build();
            Assert.AreEqual(100f, track.Length, 0.5f);
            var pose = track.EvaluatePose(25f);
            Assert.AreEqual(25f, pose.position.z, 0.3f);
            Assert.Greater(Vector3.Dot(pose.rotation * Vector3.forward, Vector3.forward), 0.99f);
        }

        [Test]
        public void CurvedTrack_EqualDistanceStepsAreEvenlySpaced()
        {
            var track = CreateTrack(new float3(0, 0, 0), new float3(0, 0, 40), new float3(20, 0, 80), new float3(20, 0, 140));
            track.Build();
            var previous = track.EvaluatePose(0f).position;
            for (var d = 5f; d < track.Length; d += 5f)
            {
                var point = track.EvaluatePose(d).position;
                Assert.AreEqual(5f, Vector3.Distance(previous, point), 0.15f, $"Шаг около {d} м");
                previous = point;
            }
        }

        [UnityTest]
        public IEnumerator Train_MovesAlongTrack_AndFollowsCurve()
        {
            var track = CreateTrack(new float3(0, 1, 0), new float3(0, 1, 40), new float3(15, 1, 100), new float3(15, 1, 400));
            var throttle = new FixedThrottle { Notch = 3 };
            var train = CreateTrain(track, throttle);
            yield return null;

            yield return new WaitForSeconds(20f);
            Assert.Greater(train.Distance, 60f);
            var expected = track.EvaluatePose(train.Distance);
            Assert.Less(Vector3.Distance(train.transform.position, expected.position), 0.01f);
            Assert.Greater(train.transform.position.x, 10f, "Поезд прошёл поворот вбок вместе с путём");

            // На середине поворота поезд развёрнут по касательной.
            train.Teleport(70f);
            Assert.Greater(Quaternion.Angle(Quaternion.identity, train.transform.rotation), 5f);
        }

        [UnityTest]
        public IEnumerator Neutral_CoastsWithoutStoppingAbruptly()
        {
            var track = CreateTrack(new float3(0, 0, 0), new float3(0, 0, 1000));
            var throttle = new FixedThrottle { Notch = 3 };
            var train = CreateTrain(track, throttle);
            yield return new WaitForSeconds(15f);
            throttle.Notch = ThrottleNotch.Neutral;
            // Ограничение рывка плавно переводит разгон в выбег, замеряем уже после перехода.
            yield return new WaitForSeconds(1.5f);
            var cruise = train.Speed;
            yield return new WaitForSeconds(5f);
            Assert.Less(train.Speed, cruise);
            Assert.Greater(train.Speed, cruise - 1f);
        }

        [UnityTest]
        public IEnumerator EndOfTrack_ProtectionStopsTrainBeforeEnd()
        {
            var track = CreateTrack(new float3(0, 0, 0), new float3(0, 0, 220));
            var throttle = new FixedThrottle { Notch = 3 };
            var train = CreateTrain(track, throttle);
            yield return new WaitForSeconds(40f);
            Assert.IsTrue(train.IsStopped);
            Assert.Greater(train.RemainingDistance, 0.5f, "Поезд остановился до конца пути");
        }
    }
}
