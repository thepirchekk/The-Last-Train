using System.Collections;
using LastTrain.Cockpit;
using LastTrain.Config;
using LastTrain.Train;
using LastTrain.XR;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LastTrain.Tests
{
    public sealed class ThrottleLeverTests
    {
        const float Spacing = 0.035f;

        GameObject _serviceGo;
        GameObject _handGo;
        GameObject _pedestalGo;
        XRInputService _input;
        HandController _hand;
        GrabHandle _handle;
        ThrottleLeverController _lever;
        TrainConfig _config;
        Transform _pivot;
        int _changes;

        [SetUp]
        public void SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            _changes = 0;
            _config = ScriptableObject.CreateInstance<TrainConfig>();

            _serviceGo = new GameObject("XR Input");
            _input = _serviceGo.AddComponent<XRInputService>();

            _handGo = new GameObject("Left Controller");
            _handGo.SetActive(false);
            var visual = new GameObject("Visual").transform;
            visual.SetParent(_handGo.transform, false);
            var grabPoint = new GameObject("Grab Point").transform;
            grabPoint.SetParent(_handGo.transform, false);
            _hand = _handGo.AddComponent<HandController>();
            TestUtil.SetField(_hand, "side", HandSide.Left);
            TestUtil.SetField(_hand, "visual", visual);
            TestUtil.SetField(_hand, "grabPoint", grabPoint);
            _handGo.SetActive(true);

            _pedestalGo = new GameObject("Pedestal");
            _pedestalGo.SetActive(false);
            _pedestalGo.transform.position = new Vector3(0f, 1f, 0.4f);
            var leverGo = new GameObject("Lever");
            leverGo.transform.SetParent(_pedestalGo.transform, false);
            _pivot = new GameObject("Pivot").transform;
            _pivot.SetParent(leverGo.transform, false);
            var attach = new GameObject("Attach").transform;
            attach.SetParent(_pivot, false);
            attach.localPosition = new Vector3(0f, 0.12f, 0f);
            _handle = leverGo.AddComponent<GrabHandle>();
            TestUtil.SetField(_handle, "attachPoint", attach);
            _lever = _pedestalGo.AddComponent<ThrottleLeverController>();
            TestUtil.SetField(_lever, "handle", _handle);
            TestUtil.SetField(_lever, "pivot", _pivot);
            TestUtil.SetField(_lever, "axisReference", _pedestalGo.transform);
            TestUtil.SetField(_lever, "config", _config);
            _pedestalGo.SetActive(true);
            _lever.NotchChanged += (_, _) => _changes++;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            Object.Destroy(_handGo);
            Object.Destroy(_pedestalGo);
            Object.Destroy(_serviceGo);
            Object.Destroy(_config);
        }

        void PlaceHand(float forwardOffset)
        {
            var target = _handle.AttachPoint.parent.parent.position + new Vector3(0f, 0.14f, forwardOffset);
            _handGo.transform.position += target - _hand.TrackedGrabPosition;
        }

        IEnumerator Grab()
        {
            PlaceHand(0f);
            yield return null;
            _input.SetGripOverride(HandSide.Left, 1f);
            yield return TestUtil.Frames(2);
            Assert.IsTrue(_handle.IsHeld);
        }

        [UnityTest]
        public IEnumerator PushingForward_SelectsTractionNotches()
        {
            yield return Grab();
            Assert.AreEqual(ThrottleNotch.Neutral, _lever.Notch);

            PlaceHand(Spacing * 1.1f);
            yield return TestUtil.Frames(2);
            Assert.AreEqual(1, _lever.Notch);

            PlaceHand(Spacing * 3.2f);
            yield return TestUtil.Frames(2);
            Assert.AreEqual(3, _lever.Notch);

            // Дальше упора — всё равно 3.
            PlaceHand(Spacing * 6f);
            yield return TestUtil.Frames(2);
            Assert.AreEqual(ThrottleNotch.MaxTraction, _lever.Notch);
        }

        [UnityTest]
        public IEnumerator PullingBack_SelectsBrakeThenEmergency()
        {
            yield return Grab();
            PlaceHand(-Spacing * 2f);
            yield return TestUtil.Frames(2);
            Assert.AreEqual(-2, _lever.Notch);

            PlaceHand(-Spacing * 4.2f);
            yield return TestUtil.Frames(2);
            Assert.AreEqual(ThrottleNotch.Emergency, _lever.Notch);
        }

        [UnityTest]
        public IEnumerator Hysteresis_PreventsFlickerAtNotchBoundary()
        {
            yield return Grab();
            PlaceHand(Spacing);
            yield return TestUtil.Frames(2);
            Assert.AreEqual(1, _lever.Notch);
            var changesBefore = _changes;

            // Дрожание руки около границы 1/2 не переключает ступень.
            for (var i = 0; i < 20; i++)
            {
                PlaceHand(Spacing * (i % 2 == 0 ? 1.55f : 1.45f));
                yield return null;
            }
            Assert.AreEqual(1, _lever.Notch);
            Assert.AreEqual(changesBefore, _changes);
        }

        [UnityTest]
        public IEnumerator Release_ReturnsToNeutral_ThenDeadmanBrakesAfterTimeout()
        {
            yield return Grab();
            PlaceHand(Spacing * 2f);
            yield return TestUtil.Frames(2);
            Assert.AreEqual(2, _lever.Notch);

            _input.SetGripOverride(HandSide.Left, 0f);
            yield return null;
            Assert.AreEqual(ThrottleNotch.Neutral, _lever.Notch);
            Assert.IsFalse(_lever.DeadmanActive);

            yield return new WaitForSeconds(_config.deadmanTimeout - 0.5f);
            Assert.IsFalse(_lever.DeadmanActive);
            yield return new WaitForSeconds(0.7f);
            Assert.IsTrue(_lever.DeadmanActive);

            // Повторный захват снимает бдительность.
            yield return Grab();
            Assert.IsFalse(_lever.DeadmanActive);
        }

        [UnityTest]
        public IEnumerator Regrab_DoesNotJumpNotch()
        {
            yield return Grab();
            PlaceHand(Spacing * 2f);
            yield return TestUtil.Frames(2);
            _input.SetGripOverride(HandSide.Left, 0f);
            yield return null;

            // Захват рукой, стоящей «впереди», не должен сразу включить тягу.
            PlaceHand(Spacing * 2f);
            yield return null;
            _input.SetGripOverride(HandSide.Left, 1f);
            yield return TestUtil.Frames(3);
            Assert.AreEqual(ThrottleNotch.Neutral, _lever.Notch);
        }

        [UnityTest]
        public IEnumerator LeverVisual_TiltsTowardSelectedNotch()
        {
            yield return Grab();
            PlaceHand(Spacing * 3f);
            yield return new WaitForSeconds(0.5f);
            var angle = Mathf.DeltaAngle(0f, _pivot.localEulerAngles.x);
            Assert.Greater(angle, 25f);
        }
    }
}
