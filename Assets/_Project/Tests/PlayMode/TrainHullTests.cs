using System.Collections;
using LastTrain.Cockpit;
using LastTrain.Combat;
using LastTrain.Config;
using LastTrain.Train;
using LastTrain.XR;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;
using UnityEngine.TestTools;

namespace LastTrain.Tests
{
    public sealed class TrainHullTests
    {
        sealed class FixedThrottle : IThrottleInput
        {
            public int Notch { get; set; }
            public bool DeadmanActive { get; set; }
        }

        GameObject _root;
        TrainConfig _config;
        TrainController _train;
        TractionInterlock _interlock;
        TrainHull _hull;
        HealthComponent _health;
        Light _headlight;
        CockpitButton _button;
        IndicatorLamp _lamp;
        GrabHandle _lever;
        TextMesh _display;
        int _destroyedEvents;

        [SetUp]
        public void SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            _destroyedEvents = 0;
            _config = ScriptableObject.CreateInstance<TrainConfig>();
            _config.maxHull = 100f;
            _config.stationRepairFraction = 0.1f;

            _root = new GameObject("Hull Test");
            _root.SetActive(false);
            var trackGo = new GameObject("Track");
            trackGo.transform.SetParent(_root.transform);
            var container = trackGo.AddComponent<SplineContainer>();
            var spline = new Spline();
            spline.Add(new float3(0, 1, 0), TangentMode.AutoSmooth);
            spline.Add(new float3(0, 1, 2000), TangentMode.AutoSmooth);
            container.Spline = spline;
            var track = trackGo.AddComponent<SplineTrack>();

            var trainGo = new GameObject("Train");
            trainGo.transform.SetParent(_root.transform);
            _train = trainGo.AddComponent<TrainController>();
            TestUtil.SetField(_train, "config", _config);
            TestUtil.SetField(_train, "track", track);

            var cab = new GameObject("Cab");
            cab.transform.SetParent(trainGo.transform);
            _interlock = cab.AddComponent<TractionInterlock>();
            TestUtil.SetField(_train, "tractionInterlock", _interlock);
            _health = cab.AddComponent<HealthComponent>();
            _headlight = new GameObject("Headlight").AddComponent<Light>();
            _headlight.transform.SetParent(cab.transform);
            _button = new GameObject("Button").AddComponent<CockpitButton>();
            _button.transform.SetParent(cab.transform);
            _lamp = new GameObject("Lamp").AddComponent<IndicatorLamp>();
            _lamp.transform.SetParent(cab.transform);
            _lever = new GameObject("Lever").AddComponent<GrabHandle>();
            _lever.transform.SetParent(cab.transform);
            _display = new GameObject("Display").AddComponent<TextMesh>();
            _display.transform.SetParent(cab.transform);

            _hull = cab.AddComponent<TrainHull>();
            TestUtil.SetField(_hull, "health", _health);
            TestUtil.SetField(_hull, "config", _config);
            TestUtil.SetField(_hull, "tractionInterlock", _interlock);
            TestUtil.SetField(_hull, "throttleHandle", _lever);
            TestUtil.SetField(_hull, "lights", new[] { _headlight });
            TestUtil.SetField(_hull, "flickerDuration", 0.5f);

            _root.SetActive(true);
            _train.SetThrottle(new FixedThrottle { Notch = 3 });
            _hull.TrainDestroyed += () => _destroyedEvents++;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            Object.Destroy(_root);
            Object.Destroy(_config);
        }

        [UnityTest]
        public IEnumerator Hull_UsesConfiguredMaximum()
        {
            yield return null;
            Assert.AreEqual(HealthKind.Train, _health.Kind);
            Assert.AreEqual(100f, _health.Current);
        }

        [UnityTest]
        public IEnumerator Destruction_StopsTrain_KillsLights_AndDisablesControls()
        {
            yield return new WaitForSeconds(8f);
            Assert.Greater(_train.Speed, 5f);

            _health.TakeDamage(new DamageInfo(60f, DamageType.BruteRam));
            Assert.AreEqual(0, _destroyedEvents);
            _health.TakeDamage(new DamageInfo(60f, DamageType.BruteRam));
            Assert.AreEqual(1, _destroyedEvents);

            Assert.IsFalse(_interlock.IsTractionAllowed, "Поезд теряет ход");
            Assert.IsTrue(_train.ForceBrake);
            Assert.IsTrue(_button.Locked, "Пульт отключён");
            Assert.IsFalse(_lever.Interactable, "Рукоятка отключена");

            yield return new WaitForSeconds(8f);
            Assert.IsTrue(_train.IsStopped, "Поезд остановился");
            Assert.IsFalse(_headlight.enabled, "Свет погас");
            Assert.IsFalse(_lamp.enabled);
            Assert.IsFalse(_display.GetComponent<MeshRenderer>().enabled, "Табло погасли");

            // Респавна нет: повторный урон и лечение ничего не меняют.
            _health.Heal(50f);
            _health.TakeDamage(new DamageInfo(10f, DamageType.CrawlerRoof));
            Assert.IsTrue(_hull.IsDestroyed);
            Assert.AreEqual(1, _destroyedEvents);
        }

        [UnityTest]
        public IEnumerator Station_RepairsPartOfHull()
        {
            yield return null;
            _health.TakeDamage(new DamageInfo(40f, DamageType.CrawlerBreach));
            _hull.RepairAtStation();
            Assert.AreEqual(70f, _health.Current, 0.01f);
            _hull.RepairAtStation();
            _hull.RepairAtStation();
            _hull.RepairAtStation();
            Assert.AreEqual(100f, _health.Current, 0.01f, "Ремонт не превышает максимум");
        }
    }
}
