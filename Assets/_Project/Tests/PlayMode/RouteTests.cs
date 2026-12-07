using System.Collections;
using LastTrain.Config;
using LastTrain.Train;
using LastTrain.World;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;
using UnityEngine.TestTools;

namespace LastTrain.Tests
{
    public sealed class RouteTests
    {
        sealed class FixedThrottle : IThrottleInput
        {
            public int Notch { get; set; }
            public bool DeadmanActive { get; set; }
        }

        const float FirstStop = 300f;
        const float SecondStop = 700f;

        GameObject _root;
        TrainConfig _trainConfig;
        StationConfig _first;
        StationConfig _final;
        TrainController _train;
        TrainDoors _doors;
        TractionInterlock _interlock;
        RouteManager _route;
        FixedThrottle _throttle;
        int _arrived;
        int _departed;

        [SetUp]
        public void SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            _arrived = 0;
            _departed = 0;
            _trainConfig = ScriptableObject.CreateInstance<TrainConfig>();
            _first = ScriptableObject.CreateInstance<StationConfig>();
            _first.platformSide = DoorSide.Right;
            _final = ScriptableObject.CreateInstance<StationConfig>();
            _final.platformSide = DoorSide.Left;
            _final.isFinal = true;

            _root = new GameObject("Route Test");
            _root.SetActive(false);

            var trackGo = new GameObject("Track");
            trackGo.transform.SetParent(_root.transform);
            var container = trackGo.AddComponent<SplineContainer>();
            var spline = new Spline();
            spline.Add(new float3(0, 1, 0), TangentMode.AutoSmooth);
            spline.Add(new float3(0, 1, 1000), TangentMode.AutoSmooth);
            container.Spline = spline;
            var track = trackGo.AddComponent<SplineTrack>();

            var trainGo = new GameObject("Train");
            trainGo.transform.SetParent(_root.transform);
            _interlock = trainGo.AddComponent<TractionInterlock>();
            _doors = trainGo.AddComponent<TrainDoors>();
            TestUtil.SetField(_doors, "tractionInterlock", _interlock);
            _train = trainGo.AddComponent<TrainController>();
            TestUtil.SetField(_train, "config", _trainConfig);
            TestUtil.SetField(_train, "track", track);
            TestUtil.SetField(_train, "tractionInterlock", _interlock);

            var first = CreateStation("First", _first, FirstStop);
            var final = CreateStation("Final", _final, SecondStop);

            var routeGo = new GameObject("Route");
            routeGo.transform.SetParent(_root.transform);
            _route = routeGo.AddComponent<RouteManager>();
            TestUtil.SetField(_route, "train", _train);
            TestUtil.SetField(_route, "doors", _doors);
            TestUtil.SetField(_route, "stations", new[] { final, first });

            _root.SetActive(true);
            _throttle = new FixedThrottle();
            _train.SetThrottle(_throttle);
            _route.StationArrived += (_, _) => _arrived++;
            _route.StationDeparted += _ => _departed++;
        }

        StationController CreateStation(string name, StationConfig config, float distance)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform);
            var station = go.AddComponent<StationController>();
            station.Configure(config, distance);
            return station;
        }

        [UnityTest]
        public IEnumerator ClosingDoors_CanBeReopened_WithoutSecondArrival()
        {
            yield return null;
            _train.Teleport(FirstStop);
            Assert.That(_doors.RequestOpen(DoorSide.Right), Is.True);
            yield return new WaitForSeconds(0.2f);
            _doors.RequestClose(DoorSide.Right);
            Assert.That(_doors.RequestOpen(DoorSide.Right), Is.True);
            Assert.That(_route.CurrentIndex, Is.Zero);
            Assert.That(_arrived, Is.EqualTo(1));
            Assert.That(_departed, Is.Zero);
            Assert.That(_interlock.IsTractionAllowed, Is.False);
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            Object.Destroy(_root);
            Object.Destroy(_trainConfig);
            Object.Destroy(_first);
            Object.Destroy(_final);
        }

        IEnumerator StopAt(float distance)
        {
            yield return null;
            _train.Teleport(distance);
            yield return TestUtil.Frames(2);
        }

        IEnumerator OpenAndCloseRight()
        {
            Assert.IsTrue(_doors.RequestOpen(DoorSide.Right));
            yield return new WaitForSeconds(2f);
            _doors.RequestClose(DoorSide.Right);
            yield return new WaitForSeconds(2.6f);
        }

        [UnityTest]
        public IEnumerator Stations_AreSortedAlongTrack()
        {
            yield return null;
            Assert.AreEqual(FirstStop, _route.Current.StopDistance);
        }

        [UnityTest]
        public IEnumerator PreciseStop_OpensOnlyPlatformSide()
        {
            yield return StopAt(FirstStop + 1f);
            Assert.AreEqual(StopQuality.Precise, _route.CurrentQuality);
            Assert.IsFalse(_doors.RequestOpen(DoorSide.Left), "Со стороны без платформы двери не открываются");
            Assert.IsTrue(_doors.RequestOpen(DoorSide.Right));
            yield return new WaitForSeconds(2f);
            Assert.AreEqual(DoorState.Open, _doors.GetState(DoorSide.Right));
            Assert.AreEqual(StationPhase.Boarding, _route.Phase);
            Assert.AreEqual(1, _arrived);
            Assert.IsFalse(_route.LateBoarding);
        }

        [UnityTest]
        public IEnumerator Doors_DoNotOpenWhileMoving()
        {
            yield return null;
            _train.Teleport(FirstStop, 3f);
            yield return null;
            Assert.IsFalse(_doors.RequestOpen(DoorSide.Right));
        }

        [UnityTest]
        public IEnumerator ShortStop_BlocksDoors_ThenCreepAtLimitedSpeed()
        {
            yield return StopAt(FirstStop - 25f);
            Assert.AreEqual(StopQuality.Short, _route.CurrentQuality);
            Assert.AreEqual(StationPhase.Creeping, _route.Phase);
            Assert.IsFalse(_doors.RequestOpen(DoorSide.Right));

            _throttle.Notch = 3;
            yield return new WaitForSeconds(6f);
            Assert.LessOrEqual(_train.Speed, _trainConfig.creepSpeed + 0.35f, "Подъезд только малым ходом");
            Assert.Greater(_train.Speed, 0.5f);

            // Доехал малым ходом и встал в допуске: двери открываются, посадка медленнее.
            _throttle.Notch = 0;
            yield return StopAt(FirstStop);
            Assert.IsTrue(_doors.RequestOpen(DoorSide.Right));
            yield return null;
            Assert.IsTrue(_route.LateBoarding);
        }

        [UnityTest]
        public IEnumerator SmallOverrun_AllowsDoorsWithSlowBoarding()
        {
            yield return StopAt(FirstStop + 9f);
            Assert.AreEqual(StopQuality.Overrun, _route.CurrentQuality);
            Assert.IsTrue(_doors.RequestOpen(DoorSide.Right));
            yield return null;
            Assert.IsTrue(_route.LateBoarding);
        }

        [UnityTest]
        public IEnumerator PassingStation_AdvancesRouteWithoutBlockingTraction()
        {
            yield return null;
            _train.Teleport(FirstStop - 10f, 12f);
            _throttle.Notch = 3;
            yield return new WaitForSeconds(3f);
            Assert.AreEqual(1, _route.CurrentIndex);
            Assert.Greater(_train.Speed, 10f);
            Assert.IsFalse(_train.ProtectionBraking);
            Assert.IsTrue(float.IsPositiveInfinity(_train.StopLimitDistance));
            Assert.AreEqual(0, _arrived);
            Assert.AreEqual(1, _departed);
        }

        [UnityTest]
        public IEnumerator MissedPlatform_CanContinueFromRest()
        {
            yield return StopAt(FirstStop + _first.overrunAllowance + 1f);
            Assert.AreEqual(1, _route.CurrentIndex);
            Assert.IsFalse(_doors.RequestOpen(DoorSide.Right));
            _throttle.Notch = 3;
            yield return new WaitForSeconds(2f);
            Assert.Greater(_train.Speed, .5f);
            Assert.IsFalse(_train.ProtectionBraking);
        }

        [UnityTest]
        public IEnumerator PassingSeveralStations_EmitsEachSkipOnce_WithoutFakeArrival()
        {
            int skipped = 0;
            int finalArrivals = 0;
            _route.StationSkipped += _ => skipped++;
            _route.FinalStationReached += _ => finalArrivals++;
            yield return StopAt(SecondStop + _final.overrunAllowance + 1f);
            Assert.AreEqual(2, skipped);
            Assert.AreEqual(2, _departed);
            Assert.AreEqual(0, _arrived);
            Assert.AreEqual(0, finalArrivals);
            Assert.AreEqual(StationPhase.Completed, _route.Phase);
            yield return TestUtil.Frames(3);
            Assert.AreEqual(2, skipped);
        }

        [UnityTest]
        public IEnumerator PassingFinalStation_EndsAsDefeat_InsteadOfSoftLockOrVictory()
        {
            var go = new GameObject("Score for missed terminal");
            go.transform.SetParent(_root.transform);
            go.SetActive(false);
            var score = go.AddComponent<LastTrain.Score.ScoreManager>();
            TestUtil.SetField(score, "route", _route);
            score.SubmitRecord = false;
            go.SetActive(true);
            yield return StopAt(SecondStop + _final.overrunAllowance + 1f);
            Assert.IsTrue(score.Finished);
            Assert.IsFalse(score.Stats.victory);
            Assert.AreEqual(StationPhase.Completed, _route.Phase);
        }

        [UnityTest]
        public IEnumerator OpenDoors_LockTraction_UntilFullyClosed()
        {
            yield return StopAt(FirstStop);
            _doors.RequestOpen(DoorSide.Right);
            yield return null;
            Assert.IsFalse(_train.TractionAllowed);
            _throttle.Notch = 3;
            yield return new WaitForSeconds(2f);
            Assert.AreEqual(0f, _train.Speed);

            _doors.RequestClose(DoorSide.Right);
            yield return new WaitForSeconds(1f);
            Assert.IsFalse(_train.TractionAllowed, "Закрывающиеся двери тоже держат тягу");
            yield return new WaitForSeconds(1.6f);
            Assert.IsTrue(_train.TractionAllowed);
        }

        [UnityTest]
        public IEnumerator ClosingDoors_DepartsToNextStation()
        {
            yield return StopAt(FirstStop);
            yield return OpenAndCloseRight();
            Assert.AreEqual(1, _departed);
            Assert.AreEqual(1, _route.CurrentIndex);
            Assert.AreEqual(StationPhase.Approaching, _route.Phase);
            yield return null;
            Assert.IsTrue(float.IsPositiveInfinity(_train.StopLimitDistance), "Станция не является принудительным стопором");

            // Отправление: поезд снова едет.
            _throttle.Notch = 1;
            yield return new WaitForSeconds(2f);
            Assert.Greater(_train.Speed, 0.3f);
        }

        [UnityTest]
        public IEnumerator FinalStation_CompletesRoute()
        {
            yield return StopAt(FirstStop);
            yield return OpenAndCloseRight();
            yield return StopAt(SecondStop);
            Assert.IsTrue(_route.Current.IsFinal);
            Assert.IsTrue(_doors.RequestOpen(DoorSide.Left));
            yield return new WaitForSeconds(2f);
            _doors.RequestClose(DoorSide.Left);
            yield return new WaitForSeconds(2.6f);
            Assert.AreEqual(StationPhase.Completed, _route.Phase);
            yield return null;
            Assert.IsTrue(float.IsPositiveInfinity(_train.StopLimitDistance));
        }
    }
}
