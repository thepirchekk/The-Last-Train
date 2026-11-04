using System.Collections;
using LastTrain.Combat;
using LastTrain.Config;
using LastTrain.Monsters;
using LastTrain.Tools;
using LastTrain.Train;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;
using UnityEngine.TestTools;

namespace LastTrain.Tests
{
    public sealed class BruteTests
    {
        sealed class FixedThrottle : IThrottleInput
        {
            public int Notch { get; set; }
            public bool DeadmanActive { get; set; }
        }

        GameObject _root;
        GameObject _bruteGo;
        TrainConfig _trainConfig;
        ToolsConfig _toolsConfig;
        MonsterConfig _bruteConfig;
        TrainController _train;
        FixedThrottle _throttle;
        HornSystem _horn;
        HealthComponent _hull;
        MonsterController _brute;
        MonsterContext _context;
        int _impacts;
        int _stuns;

        [SetUp]
        public void SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            _impacts = 0;
            _stuns = 0;
            _trainConfig = ScriptableObject.CreateInstance<TrainConfig>();
            _toolsConfig = ScriptableObject.CreateInstance<ToolsConfig>();
            _toolsConfig.crawlerAttractChance = 0f;
            _bruteConfig = ScriptableObject.CreateInstance<MonsterConfig>();
            _bruteConfig.kind = MonsterKind.Brute;
            _bruteConfig.moveSpeed = 3f;
            _bruteConfig.reactionTime = 1f;
            _bruteConfig.chargeDistance = 40f;
            _bruteConfig.ramDamage = 35f;
            _bruteConfig.ramSpeedLoss = 0.7f;
            _bruteConfig.thinkRate = 20f;

            _root = new GameObject("Brute Test");
            _root.SetActive(false);
            var trackGo = new GameObject("Track");
            trackGo.transform.SetParent(_root.transform);
            var container = trackGo.AddComponent<SplineContainer>();
            var spline = new Spline();
            spline.Add(new float3(0, 1, 0), TangentMode.AutoSmooth);
            spline.Add(new float3(0, 1, 3000), TangentMode.AutoSmooth);
            container.Spline = spline;
            var track = trackGo.AddComponent<SplineTrack>();

            var trainGo = new GameObject("Train");
            trainGo.transform.SetParent(_root.transform);
            _train = trainGo.AddComponent<TrainController>();
            TestUtil.SetField(_train, "config", _trainConfig);
            TestUtil.SetField(_train, "track", track);
            TestUtil.SetField(_train, "startDistance", 100f);
            var emitter = new GameObject("Horn Emitter").transform;
            emitter.SetParent(trainGo.transform, false);
            emitter.localPosition = new Vector3(0f, 0f, 1.1f);
            _horn = trainGo.AddComponent<HornSystem>();
            TestUtil.SetField(_horn, "config", _toolsConfig);
            TestUtil.SetField(_horn, "emitter", emitter);
            _hull = trainGo.AddComponent<HealthComponent>();
            var hull = trainGo.AddComponent<TrainHull>();
            TestUtil.SetField(hull, "health", _hull);
            TestUtil.SetField(hull, "config", _trainConfig);

            _bruteGo = new GameObject("Brute");
            _bruteGo.SetActive(false);
            _bruteGo.AddComponent<HealthComponent>();
            _brute = _bruteGo.AddComponent<MonsterController>();

            _root.SetActive(true);
            _bruteGo.SetActive(true);
            _throttle = new FixedThrottle();
            _train.SetThrottle(_throttle);
            _context = new MonsterContext { Train = _train, Track = track, CarBody = trainGo.transform, Horn = _horn, Hull = hull };
            TrainImpulses.Emitted += OnImpulse;
            MonsterController.AnyStunned += OnStunned;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            TrainImpulses.Emitted -= OnImpulse;
            MonsterController.AnyStunned -= OnStunned;
            Object.Destroy(_bruteGo);
            Object.Destroy(_root);
            Object.Destroy(_trainConfig);
            Object.Destroy(_toolsConfig);
            Object.Destroy(_bruteConfig);
        }

        void OnImpulse(ImpulseKind kind, float strength)
        {
            if (kind == ImpulseKind.BruteImpact)
                _impacts++;
        }

        void OnStunned(MonsterController monster) => _stuns++;

        IEnumerator SpawnAheadAndApproach(float ahead, float speed)
        {
            yield return null;
            _train.Teleport(100f, speed);
            _throttle.Notch = speed > 0f ? 2 : 0;
            _brute.Activate(_bruteConfig, _context, 100f + ahead, 2.4f, -0.92f);
            Assert.AreEqual(MonsterState.Spawn, _brute.State);
        }

        [UnityTest]
        public IEnumerator Brute_WithoutHorn_RamsTrain_BigDamageAndSpeedLoss()
        {
            yield return SpawnAheadAndApproach(120f, 12f);
            var before = 0f;
            var elapsed = 0f;
            while (_brute.State != MonsterState.Ram && elapsed < 20f)
            {
                before = _train.Speed;
                elapsed += Time.deltaTime;
                yield return null;
            }
            Assert.AreEqual(MonsterState.Ram, _brute.State, "Без гудка — таран");
            Assert.AreEqual(100f - _bruteConfig.ramDamage, _hull.Current, 0.01f, "Большой урон");
            Assert.Less(_train.Speed, before * 0.4f, "Поезд резко теряет скорость");
            Assert.AreEqual(1, _impacts);
        }

        [UnityTest]
        public IEnumerator Horn_StunsBrute_ItRetreats_AndTrainPassesSafely()
        {
            yield return SpawnAheadAndApproach(80f, 9f);
            yield return new WaitForSeconds(1.5f);
            _horn.SetDebugHeld(true);
            var elapsed = 0f;
            while (_brute.State is MonsterState.Spawn or MonsterState.Idle or MonsterState.Charge && elapsed < 5f)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
            _horn.SetDebugHeld(false);
            Assert.AreEqual(MonsterState.Stunned, _brute.State, "Гудок оглушает Громилу");
            Assert.AreEqual(1, _stuns, "Оглушение видно ScoreManager");

            // Секунда шатания, разворот к стене и шаг до ниши в 2 м от оси пути.
            yield return new WaitForSeconds(4f);
            Assert.AreEqual(MonsterState.Retreat, _brute.State);
            Assert.Greater(Mathf.Abs(_brute.Lateral), 1.9f, "Ушёл в нишу тоннеля");

            yield return new WaitForSeconds(10f);
            Assert.AreEqual(100f, _hull.Current, "Поезд проехал без удара");
            Assert.AreEqual(0, _impacts);
        }

        [UnityTest]
        public IEnumerator EmergencyStop_BeforeBrute_NoRam_ItLeavesTrack()
        {
            // Поезд встал (экстренное торможение) в 30 м перед Громилой.
            yield return SpawnAheadAndApproach(30f, 0f);
            // Выход из ниши шагом с разворотом к поезду — около 2.5 с, потом ожидание перед стоящим поездом.
            yield return new WaitForSeconds(_bruteConfig.reactionTime * 2f + 4f);
            Assert.AreEqual(MonsterState.Retreat, _brute.State, "Перед стоящим поездом Громила уходит с путей");
            Assert.AreEqual(100f, _hull.Current);

            _throttle.Notch = 2;
            yield return new WaitForSeconds(12f);
            Assert.AreEqual(100f, _hull.Current, "Проезд мимо ушедшего Громилы без урона");
            Assert.AreEqual(0, _impacts);
        }
    }
}
