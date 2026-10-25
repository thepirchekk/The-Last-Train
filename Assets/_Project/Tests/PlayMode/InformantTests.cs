using System.Collections;
using LastTrain.Cockpit;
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
    public sealed class InformantTests
    {
        sealed class FixedThrottle : IThrottleInput
        {
            public int Notch { get; set; }
            public bool DeadmanActive { get; set; }
        }

        GameObject _root;
        TrainConfig _trainConfig;
        StationConfig _first;
        StationConfig _second;
        AudioClip _firstDeparture;
        AudioClip _secondArrival;
        TrainController _train;
        TrainDoors _doors;
        InformantSystem _informant;

        [SetUp]
        public void SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            _trainConfig = ScriptableObject.CreateInstance<TrainConfig>();
            _firstDeparture = AudioClip.Create("dep1", 4410, 1, 44100, false);
            _secondArrival = AudioClip.Create("arr2", 4410, 1, 44100, false);
            _first = ScriptableObject.CreateInstance<StationConfig>();
            _first.platformSide = DoorSide.Left;
            _first.departureAnnouncement = _firstDeparture;
            _second = ScriptableObject.CreateInstance<StationConfig>();
            _second.platformSide = DoorSide.Left;
            _second.arrivalAnnouncement = _secondArrival;

            _root = new GameObject("Informant Test");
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
            var interlock = trainGo.AddComponent<TractionInterlock>();
            _doors = trainGo.AddComponent<TrainDoors>();
            TestUtil.SetField(_doors, "tractionInterlock", interlock);
            _train = trainGo.AddComponent<TrainController>();
            TestUtil.SetField(_train, "config", _trainConfig);
            TestUtil.SetField(_train, "track", track);
            TestUtil.SetField(_train, "tractionInterlock", interlock);

            var routeGo = new GameObject("Route");
            routeGo.transform.SetParent(_root.transform);
            var route = routeGo.AddComponent<RouteManager>();
            TestUtil.SetField(route, "train", _train);
            TestUtil.SetField(route, "doors", _doors);
            TestUtil.SetField(route, "stations", new[] { Station(_first, 300f), Station(_second, 600f) });

            var informantGo = new GameObject("Informant");
            informantGo.transform.SetParent(_root.transform);
            var speaker = informantGo.AddComponent<AudioSource>();
            _informant = informantGo.AddComponent<InformantSystem>();
            TestUtil.SetField(_informant, "speaker", speaker);
            TestUtil.SetField(_informant, "route", route);

            _root.SetActive(true);
            _train.SetThrottle(new FixedThrottle());
        }

        StationController Station(StationConfig config, float distance)
        {
            var go = new GameObject("Station");
            go.transform.SetParent(_root.transform);
            var station = go.AddComponent<StationController>();
            station.Configure(config, distance);
            return station;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            Object.Destroy(_root);
            Object.Destroy(_trainConfig);
            Object.Destroy(_first);
            Object.Destroy(_second);
            Object.Destroy(_firstDeparture);
            Object.Destroy(_secondArrival);
        }

        [UnityTest]
        public IEnumerator Informant_PicksAnnouncementForTripPhase()
        {
            yield return null;
            Assert.IsNull(_informant.SelectClip(), "У первой станции нет объявления прибытия");
            Assert.IsFalse(_informant.PlayCurrent());

            _train.Teleport(300f);
            yield return TestUtil.Frames(2);
            Assert.IsTrue(_doors.RequestOpen(DoorSide.Left));
            yield return null;
            Assert.AreSame(_firstDeparture, _informant.SelectClip(), "На посадке — «двери закрываются, следующая станция»");
            Assert.IsTrue(_informant.PlayCurrent());
            Assert.AreSame(_firstDeparture, _informant.LastPlayed);

            yield return new WaitForSeconds(2f);
            _doors.RequestClose(DoorSide.Left);
            yield return new WaitForSeconds(2.6f);
            Assert.AreSame(_secondArrival, _informant.SelectClip(), "После отправления — «станция …» следующей");
        }
    }
}
