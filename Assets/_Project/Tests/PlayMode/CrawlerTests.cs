using System.Collections;
using LastTrain.Combat;
using LastTrain.Config;
using LastTrain.Monsters;
using LastTrain.Tools;
using LastTrain.Train;
using LastTrain.XR;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;
using UnityEngine.TestTools;

namespace LastTrain.Tests
{
    public sealed class CrawlerTests
    {
        sealed class FixedThrottle : IThrottleInput
        {
            public int Notch { get; set; }
            public bool DeadmanActive { get; set; }
        }

        GameObject _root;
        GameObject _crawlerGo;
        TrainConfig _trainConfig;
        ToolsConfig _toolsConfig;
        MonsterConfig _crawlerConfig;
        TrainController _train;
        FixedThrottle _throttle;
        ShockSystem _shock;
        HealthComponent _hull;
        CabBreachVisual _breach;
        GameObject _breachObject;
        MonsterController _crawler;
        MonsterContext _context;
        int _landings;
        int _monsterDeaths;
        bool _despawnedDied;
        int _despawns;

        [SetUp]
        public void SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            _landings = 0;
            _monsterDeaths = 0;
            _despawns = 0;
            _trainConfig = ScriptableObject.CreateInstance<TrainConfig>();
            _toolsConfig = ScriptableObject.CreateInstance<ToolsConfig>();
            _toolsConfig.shockCooldown = 0.2f;
            _crawlerConfig = ScriptableObject.CreateInstance<MonsterConfig>();
            _crawlerConfig.kind = MonsterKind.Crawler;
            _crawlerConfig.maxHealth = 1f;
            _crawlerConfig.warningLeadTime = 0.5f;
            _crawlerConfig.breachDelay = 2f;
            _crawlerConfig.roofDamagePerSecond = 2f;
            _crawlerConfig.breachDamage = 20f;
            _crawlerConfig.landingDamage = 1f;
            _crawlerConfig.leapDuration = 0.3f;
            _crawlerConfig.roofCrawlSpeed = 3f;
            _crawlerConfig.thinkRate = 20f;

            _root = new GameObject("Crawler Test");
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
            TestUtil.SetField(_train, "config", _trainConfig);
            TestUtil.SetField(_train, "track", track);
            TestUtil.SetField(_train, "startDistance", 100f);
            var carBody = new GameObject("Car Body").transform;
            carBody.SetParent(trainGo.transform, false);
            carBody.localPosition = new Vector3(0f, 0f, -0.8f);

            _shock = trainGo.AddComponent<ShockSystem>();
            TestUtil.SetField(_shock, "config", _toolsConfig);
            _hull = trainGo.AddComponent<HealthComponent>();
            _breachObject = new GameObject("Breach");
            _breachObject.transform.SetParent(trainGo.transform);
            _breach = trainGo.AddComponent<CabBreachVisual>();
            TestUtil.SetField(_breach, "breach", _breachObject);
            var hull = trainGo.AddComponent<TrainHull>();
            TestUtil.SetField(hull, "health", _hull);
            TestUtil.SetField(hull, "config", _trainConfig);

            _crawlerGo = new GameObject("Crawler");
            _crawlerGo.SetActive(false);
            _crawlerGo.AddComponent<HealthComponent>();
            _crawler = _crawlerGo.AddComponent<MonsterController>();

            _root.SetActive(true);
            _crawlerGo.SetActive(true);
            _throttle = new FixedThrottle();
            _train.SetThrottle(_throttle);
            _context = new MonsterContext { Train = _train, Track = track, CarBody = carBody, Shock = _shock, Hull = hull, Breach = _breach };

            TrainImpulses.Emitted += OnImpulse;
            HealthComponent.AnyDestroyed += OnAnyDestroyed;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            TrainImpulses.Emitted -= OnImpulse;
            HealthComponent.AnyDestroyed -= OnAnyDestroyed;
            Object.Destroy(_crawlerGo);
            Object.Destroy(_root);
            Object.Destroy(_trainConfig);
            Object.Destroy(_toolsConfig);
            Object.Destroy(_crawlerConfig);
        }

        void OnImpulse(ImpulseKind kind, float strength)
        {
            if (kind == ImpulseKind.CrawlerLanding)
                _landings++;
        }

        void OnAnyDestroyed(HealthComponent health, DamageInfo info)
        {
            if (health.Kind == HealthKind.Monster)
                _monsterDeaths++;
        }

        IEnumerator SpawnAndWaitForLanding()
        {
            yield return null;
            _crawler.Activate(_crawlerConfig, _context, 112f, 2.25f, 0.9f);
            _crawler.Despawned += (_, died) =>
            {
                _despawns++;
                _despawnedDied = died;
            };
            var waited = 0f;
            while (_crawler.State != MonsterState.RoofCrawl && waited < 12f)
            {
                waited += Time.deltaTime;
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator Crawler_WarnsFirst_ThenLeapsOnRoofWithJolt()
        {
            yield return null;
            _crawler.Activate(_crawlerConfig, _context, 112f, 2.25f, 0.9f);
            Assert.AreEqual(MonsterState.Spawn, _crawler.State);

            var sawStalk = false;
            var hullBeforeLanding = _hull.Current;
            var elapsed = 0f;
            while (_crawler.State != MonsterState.RoofCrawl && elapsed < 12f)
            {
                sawStalk |= _crawler.State == MonsterState.Stalk;
                if (_crawler.State is MonsterState.Spawn or MonsterState.Stalk or MonsterState.Leap)
                    Assert.AreEqual(hullBeforeLanding, _hull.Current, "До приземления урона нет");
                elapsed += Time.deltaTime;
                yield return null;
            }

            Assert.AreEqual(MonsterState.RoofCrawl, _crawler.State);
            Assert.IsTrue(sawStalk, "Перед прыжком — бег вдоль вагона с шорохом");
            Assert.Greater(elapsed, _crawlerConfig.warningLeadTime + 0.8f, "Не атакует мгновенно");
            Assert.AreEqual(1, _landings, "Толчок вагона при приземлении");
            Assert.AreEqual(1, _shock.RoofOccupantCount);
            Assert.AreSame(_context.CarBody, _crawler.transform.parent, "На крыше едет вместе с поездом");
            Assert.Less(_hull.Current, hullBeforeLanding);
        }

        [UnityTest]
        public IEnumerator OnRoof_DamagesEverySecond_ThenBreaches()
        {
            yield return SpawnAndWaitForLanding();
            var afterLanding = _hull.Current;
            yield return new WaitForSeconds(1.1f);
            Assert.Less(_hull.Current, afterLanding, "Малый урон каждую секунду");
            Assert.Greater(_crawler.RoofProgress, 0f, "Ползёт к кабине");

            yield return new WaitForSeconds(_crawlerConfig.breachDelay);
            Assert.AreEqual(MonsterState.Breach, _crawler.State);
            Assert.IsTrue(_breach.IsVisible, "Пробоина видна");
            Assert.LessOrEqual(_hull.Current, afterLanding - _crawlerConfig.breachDamage);
        }

        [UnityTest]
        public IEnumerator Shock_KnocksCrawlerOff_AndReturnsItToPool()
        {
            yield return SpawnAndWaitForLanding();
            yield return new WaitForSeconds(_crawlerConfig.breachDelay + 0.2f);
            Assert.AreEqual(MonsterState.Breach, _crawler.State);

            Assert.IsTrue(_shock.TryShock(HandSide.Right));
            Assert.AreEqual(MonsterState.Shocked, _crawler.State);
            Assert.AreEqual(0, _shock.RoofOccupantCount);
            Assert.IsFalse(_breach.IsVisible, "Пробоина закрывается, когда Ползуна сбили");
            Assert.AreEqual(1, _monsterDeaths, "Гибель видна ScoreManager через AnyDestroyed");

            var hull = _hull.Current;
            yield return new WaitForSeconds(1.2f);
            Assert.IsFalse(_crawlerGo.activeSelf, "Ушёл в пул");
            Assert.AreEqual(1, _despawns);
            Assert.IsTrue(_despawnedDied);
            Assert.AreEqual(0, MonsterController.Active.Count);
            Assert.AreEqual(hull, _hull.Current, "Сбитый Ползун больше не наносит урон");
        }

        [UnityTest]
        public IEnumerator Crawler_LeftBehind_DespawnsWithoutDying()
        {
            yield return null;
            _train.Teleport(400f, 20f);
            _throttle.Notch = 3;
            _crawler.Activate(_crawlerConfig, _context, 200f, -2.25f, 0.9f);
            _crawler.Despawned += (_, died) =>
            {
                _despawns++;
                _despawnedDied = died;
            };
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(1, _despawns);
            Assert.IsFalse(_despawnedDied);
            Assert.AreEqual(0, _monsterDeaths);
        }
    }
}
