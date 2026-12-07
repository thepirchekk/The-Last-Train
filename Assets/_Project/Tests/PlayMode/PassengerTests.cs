using System.Collections;
using LastTrain.Config;
using LastTrain.Passengers;
using LastTrain.Train;
using LastTrain.World;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;
using UnityEngine.TestTools;

namespace LastTrain.Tests
{
    public sealed class PassengerTests
    {
        sealed class FixedThrottle : IThrottleInput
        {
            public int Notch { get; set; }
            public bool DeadmanActive { get; set; }
        }

        const float Stop1 = 300f;
        const float Stop2 = 600f;
        const float Stop3 = 900f;
        const int Count = 4;

        GameObject _root;
        GameObject _prefabGo;
        TrainConfig _trainConfig;
        StationConfig _s1;
        StationConfig _s2;
        StationConfig _final;
        SplineTrack _track;
        TrainController _train;
        TrainDoors _doors;
        RouteManager _route;
        PassengerSystem _passengers;
        int _boardedEvents;
        int _lostEvents;
        int _lostCount;

        [SetUp]
        public void SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            _boardedEvents = 0;
            _lostEvents = 0;
            _lostCount = 0;
            _trainConfig = ScriptableObject.CreateInstance<TrainConfig>();
            _s1 = Station(1, DoorSide.Right, false);
            _s2 = Station(2, DoorSide.Right, false);
            _final = Station(3, DoorSide.Left, true);

            _prefabGo = new GameObject("Passenger Prefab");
            _prefabGo.SetActive(false);
            var prefab = _prefabGo.AddComponent<Passenger>();

            _root = new GameObject("Passenger Test");
            _root.SetActive(false);

            var trackGo = new GameObject("Track");
            trackGo.transform.SetParent(_root.transform);
            var container = trackGo.AddComponent<SplineContainer>();
            var spline = new Spline();
            spline.Add(new float3(0, 1, 0), TangentMode.AutoSmooth);
            spline.Add(new float3(0, 1, 1200), TangentMode.AutoSmooth);
            container.Spline = spline;
            _track = trackGo.AddComponent<SplineTrack>();

            var trainGo = new GameObject("Train");
            trainGo.transform.SetParent(_root.transform);
            var interlock = trainGo.AddComponent<TractionInterlock>();
            var carBody = new GameObject("Car Body").transform;
            carBody.SetParent(trainGo.transform, false);
            carBody.localPosition = new Vector3(0f, 0f, -0.8f);
            _doors = trainGo.AddComponent<TrainDoors>();
            TestUtil.SetField(_doors, "tractionInterlock", interlock);
            TestUtil.SetField(_doors, "rightLeaves", Leaves(carBody, 1f));
            TestUtil.SetField(_doors, "leftLeaves", Leaves(carBody, -1f));
            _train = trainGo.AddComponent<TrainController>();
            TestUtil.SetField(_train, "config", _trainConfig);
            TestUtil.SetField(_train, "track", _track);
            TestUtil.SetField(_train, "tractionInterlock", interlock);

            _track.Build();
            var stations = new[] { StationAt(_s1, Stop1), StationAt(_s2, Stop2), StationAt(_final, Stop3) };

            var routeGo = new GameObject("Route");
            routeGo.transform.SetParent(_root.transform);
            _route = routeGo.AddComponent<RouteManager>();
            TestUtil.SetField(_route, "train", _train);
            TestUtil.SetField(_route, "doors", _doors);
            TestUtil.SetField(_route, "stations", stations);

            var systemGo = new GameObject("Passengers");
            systemGo.transform.SetParent(_root.transform);
            _passengers = systemGo.AddComponent<PassengerSystem>();
            TestUtil.SetField(_passengers, "route", _route);
            TestUtil.SetField(_passengers, "train", _train);
            TestUtil.SetField(_passengers, "doors", _doors);
            TestUtil.SetField(_passengers, "carBody", carBody);
            TestUtil.SetField(_passengers, "prefab", prefab);
            TestUtil.SetField(_passengers, "prewarm", 0);
            TestUtil.SetField(_passengers, "seatSlots", new[] { new Vector3(-1f, 0f, -5f), new Vector3(1f, 0f, -5f), new Vector3(-1f, 0f, -10f), new Vector3(1f, 0f, -10f) });

            _root.SetActive(true);
            _train.SetThrottle(new FixedThrottle());
            _passengers.PassengerBoarded += (_, _) => _boardedEvents++;
            _passengers.PassengersLost += (_, count, _) =>
            {
                _lostEvents++;
                _lostCount += count;
            };
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            Object.Destroy(_root);
            Object.Destroy(_prefabGo);
            Object.Destroy(_trainConfig);
            Object.Destroy(_s1);
            Object.Destroy(_s2);
            Object.Destroy(_final);
        }

        static StationConfig Station(int order, DoorSide side, bool isFinal)
        {
            var config = ScriptableObject.CreateInstance<StationConfig>();
            config.order = order;
            config.platformSide = side;
            config.isFinal = isFinal;
            config.passengerCount = isFinal ? 0 : Count;
            config.boardingTime = 10f;
            config.lateBoardingMultiplier = 1.5f;
            return config;
        }

        StationController StationAt(StationConfig config, float distance)
        {
            var pose = _track.EvaluatePose(distance);
            var go = new GameObject("Station " + config.order);
            go.transform.SetParent(_root.transform);
            go.transform.SetPositionAndRotation(pose.position, pose.rotation);
            var station = go.AddComponent<StationController>();
            station.Configure(config, distance);
            return station;
        }

        static TrainDoors.Leaf[] Leaves(Transform carBody, float side)
        {
            var leaves = new TrainDoors.Leaf[4];
            var centers = new[] { -3.5f, -8f };
            for (var i = 0; i < centers.Length; i++)
            {
                for (var k = 0; k < 2; k++)
                {
                    var leaf = new GameObject("Leaf").transform;
                    leaf.SetParent(carBody, false);
                    leaf.localPosition = new Vector3(side * 1.34f, 1f, centers[i] + (k == 0 ? 0.33f : -0.33f));
                    leaves[i * 2 + k] = new TrainDoors.Leaf { transform = leaf, openOffset = new Vector3(0f, 0f, k == 0 ? 0.6f : -0.6f) };
                }
            }
            return leaves;
        }

        IEnumerator StopAt(float distance)
        {
            yield return null;
            _train.Teleport(distance);
            yield return TestUtil.Frames(3);
        }

        IEnumerator BoardAndDepart(float stop, DoorSide side)
        {
            yield return StopAt(stop);
            Assert.IsTrue(_doors.RequestOpen(side));
            yield return new WaitForSeconds(11f);
            _doors.RequestClose(side);
            yield return new WaitForSeconds(2.6f);
        }

        [UnityTest]
        public IEnumerator WaitingPassengers_SpawnOnPlatformOfNextStation()
        {
            yield return TestUtil.Frames(3);
            Assert.AreEqual(Count, _passengers.WaitingCount);
            Assert.AreEqual(0, _passengers.OnBoard);
        }

        [UnityTest]
        public IEnumerator SkippedPlatforms_CountWaitingPeopleOnce_AndPrepareNextStation()
        {
            yield return TestUtil.Frames(3);
            _train.Teleport(Stop2 + _s2.overrunAllowance + 1f);
            yield return TestUtil.Frames(3);
            Assert.AreEqual(2, _route.CurrentIndex);
            Assert.AreEqual(Count * 2, _passengers.TotalLost);
            Assert.AreEqual(0, _passengers.OnBoard);
            Assert.AreEqual(0, _passengers.WaitingCount);
            yield return TestUtil.Frames(3);
            Assert.AreEqual(Count * 2, _passengers.TotalLost);
        }

        [UnityTest]
        public IEnumerator AllPassengersBoard_WithinBoardingTime_AndCounterMatches()
        {
            yield return StopAt(Stop1);
            Assert.IsTrue(_doors.RequestOpen(DoorSide.Right));
            yield return new WaitForSeconds(_s1.boardingTime + 0.3f);
            Assert.AreEqual(Count, _passengers.OnBoard, "Все сели за время посадки");
            Assert.AreEqual(Count, _boardedEvents, "Событие PassengerBoarded на каждого");
            Assert.AreEqual(0, _passengers.WaitingCount);
        }

        [UnityTest]
        public IEnumerator LateBoarding_IsSlower()
        {
            yield return StopAt(Stop1 + 9f);
            Assert.IsTrue(_doors.RequestOpen(DoorSide.Right));
            yield return new WaitForSeconds(_s1.boardingTime * 0.8f);
            Assert.Less(_passengers.OnBoard, Count, "При перелёте посадка дольше обычной");
            yield return new WaitForSeconds(_s1.boardingTime * (_s1.lateBoardingMultiplier - 0.8f) + 0.5f);
            Assert.AreEqual(Count, _passengers.OnBoard);
        }

        [UnityTest]
        public IEnumerator ClosingDoorsEarly_LeavesPassengersBehind_ThenReturnsThemToPool()
        {
            yield return StopAt(Stop1);
            _doors.RequestOpen(DoorSide.Right);
            yield return new WaitForSeconds(0.5f);
            _doors.RequestClose(DoorSide.Right);
            yield return new WaitForSeconds(2.6f);

            Assert.AreEqual(1, _lostEvents);
            Assert.Greater(_lostCount, 0);
            Assert.AreEqual(Count, _passengers.OnBoard + _lostCount, "Каждый пассажир либо сел, либо остался");

            // Поезд уехал далеко — оставшиеся исчезают, а следующая станция получила своих ожидающих.
            _train.Teleport(Stop1 + 150f);
            yield return TestUtil.Frames(2);
            Assert.AreEqual(_passengers.OnBoard + Count, _passengers.ActiveCount);
        }

        [UnityTest]
        public IEnumerator RepeatedStations_ReusePooledPassengers()
        {
            yield return BoardAndDepart(Stop1, DoorSide.Right);
            yield return BoardAndDepart(Stop2, DoorSide.Right);
            Assert.AreEqual(Count * 2, _passengers.OnBoard);
            Assert.AreEqual(Count * 2, _passengers.CreatedCount, "Лишних объектов не создано");
            Assert.AreEqual(_passengers.OnBoard, _passengers.ActiveCount);
        }

        [UnityTest]
        public IEnumerator Panic_BlocksBoarding_UntilResolved()
        {
            yield return StopAt(Stop1);
            _passengers.SetBoardingBlocked(true);
            _doors.RequestOpen(DoorSide.Right);
            yield return new WaitForSeconds(_s1.boardingTime + 1f);
            Assert.AreEqual(0, _passengers.OnBoard);

            _passengers.SetBoardingBlocked(false);
            yield return new WaitForSeconds(8f);
            Assert.AreEqual(Count, _passengers.OnBoard);
        }

        [UnityTest]
        public IEnumerator LoseWaiting_RemovesPassengers_AndRaisesEvent()
        {
            yield return StopAt(Stop1);
            _passengers.SetBoardingBlocked(true);
            _doors.RequestOpen(DoorSide.Right);
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(2, _passengers.LoseWaiting(2, PassengerLossReason.Monster));
            Assert.AreEqual(2, _lostCount);
            Assert.AreEqual(Count - 2, _passengers.WaitingCount);
            yield return new WaitForSeconds(4f);
            Assert.AreEqual(Count - 2, _passengers.ActiveCount, "Сбежавшие вернулись в пул");
        }

        [UnityTest]
        public IEnumerator FinalStation_PassengersExit()
        {
            yield return BoardAndDepart(Stop1, DoorSide.Right);
            yield return BoardAndDepart(Stop2, DoorSide.Right);
            yield return StopAt(Stop3);
            Assert.IsTrue(_doors.RequestOpen(DoorSide.Left));
            yield return new WaitForSeconds(10f);
            Assert.AreEqual(0, _passengers.OnBoard);
            Assert.AreEqual(Count * 2, _passengers.TotalDelivered);
        }
    }
}
