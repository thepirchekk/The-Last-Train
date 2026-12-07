using System.Collections;
using LastTrain.Config;
using LastTrain.Motion;
using LastTrain.Train;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;
using UnityEngine.TestTools;

namespace LastTrain.Tests
{
    public sealed class MotionPlatformTests
    {
        sealed class FakeSource : MonoBehaviour, IMotionSource
        {
            public float LongitudinalAcceleration { get; set; }
            public float LateralAcceleration { get; set; }
        }

        GameObject _root;
        MotionConfig _config;
        FakeSource _source;
        MockMotionPlatform _mock;
        MotionPlatformAdapter _adapter;

        [SetUp]
        public void SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            _config = ScriptableObject.CreateInstance<MotionConfig>();
            _root = new GameObject("Motion Test");
            _root.SetActive(false);
            _source = _root.AddComponent<FakeSource>();
            _mock = _root.AddComponent<MockMotionPlatform>();
            _adapter = _root.AddComponent<MotionPlatformAdapter>();
            TestUtil.SetField(_adapter, "config", _config);
            TestUtil.SetField(_adapter, "motionSource", _source);
            TestUtil.SetField(_adapter, "platformOverride", _mock);
            TestUtil.SetField(_adapter, "neutralOutsideRun", false);
            _root.SetActive(true);
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            Object.Destroy(_root);
            Object.Destroy(_config);
        }

        IEnumerator Seconds(float seconds)
        {
            var end = Time.unscaledTime + seconds;
            while (Time.unscaledTime < end)
                yield return null;
        }

        [UnityTest]
        public IEnumerator Braking_SendsForwardTilt_WithoutJerks()
        {
            _source.LongitudinalAcceleration = -1.5f;
            yield return Seconds(2f);

            Assert.That(_mock.LastPitch, Is.GreaterThan(1f));
            Assert.That(_mock.LastPitch, Is.LessThanOrEqualTo(_config.maxPitch));
            Assert.That(_mock.CommandCount, Is.GreaterThan(30));
            Assert.That(_mock.MaxObservedAngularSpeed, Is.LessThanOrEqualTo(_config.maxAngularSpeed * 1.05f));
        }

        [UnityTest]
        public IEnumerator BruteImpact_GivesJolt_ThenReturnsToNeutral()
        {
            yield return null;
            TrainImpulses.Emit(ImpulseKind.BruteImpact, 1f);
            var peak = 0f;
            // Adapter uses real time: 30 batch-mode frames may cover only a few milliseconds.
            var sampleUntil = Time.unscaledTime + 0.5f;
            while (Time.unscaledTime < sampleUntil)
            {
                yield return null;
                peak = Mathf.Max(peak, Mathf.Abs(_mock.LastPitch));
            }
            yield return Seconds(1.5f);

            Assert.That(peak, Is.GreaterThan(2f), "удар Громилы — сильный толчок");
            Assert.That(Mathf.Abs(_mock.LastPitch), Is.LessThan(0.05f));
        }

        [UnityTest]
        public IEnumerator ForcedNeutral_ReturnsSmoothly_AndIgnoresImpulses()
        {
            _source.LongitudinalAcceleration = -5f;
            _source.LateralAcceleration = 5f;
            yield return Seconds(2f);
            Assert.That(_mock.LastPitch, Is.GreaterThan(_config.maxPitch * 0.9f));

            _mock.ResetStats();
            _adapter.ForceNeutral = true;
            TrainImpulses.Emit(ImpulseKind.CrawlerLanding, 0.7f);
            yield return Seconds(_config.maxPitch / _config.returnToNeutralSpeed + 0.3f);

            Assert.That(_mock.LastPitch, Is.EqualTo(0f).Within(1e-3f));
            Assert.That(_mock.LastRoll, Is.EqualTo(0f).Within(1e-3f));
            Assert.That(_mock.MaxObservedAngularSpeed, Is.LessThanOrEqualTo(_config.returnToNeutralSpeed * 1.05f));
        }

        [UnityTest]
        public IEnumerator DisconnectAndDisable_AreSafe()
        {
            _source.LongitudinalAcceleration = -3f;
            yield return Seconds(1f);

            _mock.IsConnected = false;
            yield return null;
            var commands = _mock.CommandCount;
            yield return Seconds(0.3f);
            Assert.That(_mock.CommandCount, Is.EqualTo(commands), "отключённой платформе команды не идут");

            _mock.IsConnected = true;
            yield return null;
            Assert.That(Mathf.Abs(_mock.LastPitch), Is.LessThanOrEqualTo(_config.maxAngularSpeed * Time.unscaledDeltaTime + 1e-3f), "после переподключения — плавно с нуля");

            yield return Seconds(0.5f);
            _adapter.enabled = false;
            Assert.That(_mock.NeutralCount, Is.GreaterThan(0));
            Assert.That(_mock.LastPitch, Is.Zero);
        }

        [UnityTest]
        public IEnumerator TrainOnRightCurve_PushesDriverLeft()
        {
            var trackGo = new GameObject("Curve");
            trackGo.transform.SetParent(_root.transform);
            trackGo.SetActive(false);
            var container = trackGo.AddComponent<SplineContainer>();
            var spline = new Spline();
            spline.Add(new float3(0, 0, 0), TangentMode.AutoSmooth);
            spline.Add(new float3(0, 0, 60), TangentMode.AutoSmooth);
            spline.Add(new float3(40, 0, 100), TangentMode.AutoSmooth);
            spline.Add(new float3(100, 0, 110), TangentMode.AutoSmooth);
            container.Spline = spline;
            var track = trackGo.AddComponent<SplineTrack>();
            trackGo.SetActive(true);

            var trainConfig = ScriptableObject.CreateInstance<TrainConfig>();
            var trainGo = new GameObject("Train");
            trainGo.transform.SetParent(_root.transform);
            trainGo.SetActive(false);
            var train = trainGo.AddComponent<TrainController>();
            TestUtil.SetField(train, "config", trainConfig);
            TestUtil.SetField(train, "track", track);
            var source = trainGo.AddComponent<TrainMotionSource>();
            TestUtil.SetField(source, "train", train);
            trainGo.SetActive(true);
            yield return null;

            train.Teleport(80f, 15f);
            yield return TestUtil.Frames(3);

            Assert.That(source.Curvature, Is.GreaterThan(0.001f), "поворот вправо");
            Assert.That(source.LateralAcceleration, Is.LessThan(-0.2f), "в правом повороте тянет влево");
            // Сначала выключаем поезд: иначе в следующем кадре он обратится к уничтоженному конфигу.
            trainGo.SetActive(false);
            Object.Destroy(trainConfig);
        }
    }
}
