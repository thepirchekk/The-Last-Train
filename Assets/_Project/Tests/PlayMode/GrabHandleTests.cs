using System.Collections;
using LastTrain.XR;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LastTrain.Tests
{
    public sealed class GrabHandleTests
    {
        GameObject _serviceGo;
        GameObject _handGo;
        GameObject _handleGo;
        XRInputService _input;
        HandController _hand;
        GrabHandle _handle;
        Transform _visual;
        Transform _attach;
        int _grabbed;
        int _released;

        [SetUp]
        public void SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            _grabbed = 0;
            _released = 0;
            _serviceGo = new GameObject("XR Input");
            _input = _serviceGo.AddComponent<XRInputService>();

            _handGo = new GameObject("Left Controller");
            _handGo.SetActive(false);
            _visual = new GameObject("Hand Visual").transform;
            _visual.SetParent(_handGo.transform, false);
            var grabPoint = new GameObject("Grab Point").transform;
            grabPoint.SetParent(_handGo.transform, false);
            grabPoint.localPosition = new Vector3(0f, -0.015f, -0.01f);
            _hand = _handGo.AddComponent<HandController>();
            TestUtil.SetField(_hand, "side", HandSide.Left);
            TestUtil.SetField(_hand, "visual", _visual);
            TestUtil.SetField(_hand, "grabPoint", grabPoint);
            _handGo.SetActive(true);

            _handleGo = new GameObject("Lever");
            _handleGo.SetActive(false);
            _handleGo.transform.position = new Vector3(0f, 1f, 0.5f);
            _attach = new GameObject("Attach").transform;
            _attach.SetParent(_handleGo.transform, false);
            _handle = _handleGo.AddComponent<GrabHandle>();
            TestUtil.SetField(_handle, "attachPoint", _attach);
            TestUtil.SetField(_handle, "allowRightHand", false);
            _handleGo.SetActive(true);
            _handle.Grabbed += (_, _) => _grabbed++;
            _handle.Released += (_, _) => _released++;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            Object.Destroy(_handGo);
            Object.Destroy(_handleGo);
            Object.Destroy(_serviceGo);
        }

        void PlaceHandGrabPointAt(Vector3 world)
        {
            _handGo.transform.position += world - _hand.TrackedGrabPosition;
        }

        Vector3 VisualGrabPoint => _visual.TransformPoint(new Vector3(0f, -0.015f, -0.01f));

        [UnityTest]
        public IEnumerator Grip_InRange_GrabsAndMagnetsSmoothly()
        {
            PlaceHandGrabPointAt(_attach.position + new Vector3(0.06f, -0.03f, 0f));
            yield return null;

            _input.SetGripOverride(HandSide.Left, 1f);
            yield return null;
            Assert.AreSame(_hand, _handle.Holder);
            Assert.AreEqual(1, _grabbed);

            // Не телепорт: сразу после захвата кисть ещё не на рукоятке.
            yield return null;
            Assert.Less(_hand.MagnetWeight, 1f);
            Assert.Greater(Vector3.Distance(VisualGrabPoint, _attach.position), 0.005f);

            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(1f, _hand.MagnetWeight);
            Assert.Less(Vector3.Distance(VisualGrabPoint, _attach.position), 0.002f, "Ладонь притянута к точке крепления");

            _input.SetGripOverride(HandSide.Left, 0f);
            yield return null;
            Assert.IsFalse(_handle.IsHeld);
            Assert.AreEqual(1, _released);

            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(0f, _hand.MagnetWeight);
            Assert.Less(Vector3.Distance(_visual.position, _handGo.transform.position), 1e-4f, "Кисть вернулась на контроллер");
        }

        [UnityTest]
        public IEnumerator Grip_OutOfRange_DoesNotGrab()
        {
            PlaceHandGrabPointAt(_attach.position + new Vector3(0.3f, 0f, 0f));
            _input.SetGripOverride(HandSide.Left, 1f);
            yield return TestUtil.Frames(2);
            Assert.IsFalse(_handle.IsHeld);
        }

        [UnityTest]
        public IEnumerator GripHeldBeforeEnteringRange_DoesNotGrab()
        {
            // Рука с уже сжатым кулаком, заехавшая в зону, не должна прилипать.
            PlaceHandGrabPointAt(_attach.position + new Vector3(0.3f, 0f, 0f));
            _input.SetGripOverride(HandSide.Left, 1f);
            yield return null;
            PlaceHandGrabPointAt(_attach.position);
            yield return TestUtil.Frames(2);
            Assert.IsFalse(_handle.IsHeld);
        }

        [UnityTest]
        public IEnumerator MovingControllerTooFar_ReleasesGrab()
        {
            PlaceHandGrabPointAt(_attach.position);
            _input.SetGripOverride(HandSide.Left, 1f);
            yield return null;
            Assert.IsTrue(_handle.IsHeld);

            PlaceHandGrabPointAt(_attach.position + new Vector3(0f, 0f, 0.6f));
            yield return null;
            Assert.IsFalse(_handle.IsHeld);
        }

        [UnityTest]
        public IEnumerator GlovePose_SwitchesToGripAndBackWithoutLosingHandTracking()
        {
            var point = new GameObject("Point glove");
            point.transform.SetParent(_visual, false);
            var fist = new GameObject("Grip glove");
            fist.transform.SetParent(_visual, false);
            fist.SetActive(false);
            _visual.gameObject.SetActive(false);
            var pose = _visual.gameObject.AddComponent<HandPose>();
            TestUtil.SetField(pose, "hand", _hand);
            TestUtil.SetField(pose, "point", point);
            TestUtil.SetField(pose, "fist", fist);
            _visual.gameObject.SetActive(true);
            _input.SetGripOverride(HandSide.Left, 0f);
            yield return TestUtil.Frames(2);
            Assert.IsTrue(point.activeSelf);
            Assert.IsFalse(pose.IsFist);
            _input.SetGripOverride(HandSide.Left, 1f);
            yield return TestUtil.Frames(2);
            Assert.IsFalse(point.activeSelf);
            Assert.IsTrue(pose.IsFist);
            Assert.IsTrue(_visual.gameObject.activeSelf);
            _input.SetGripOverride(HandSide.Left, 0f);
            yield return TestUtil.Frames(2);
            Assert.IsTrue(point.activeSelf);
            Assert.IsFalse(fist.activeSelf);
        }

        [UnityTest]
        public IEnumerator WrongHand_CannotGrab()
        {
            TestUtil.SetField(_hand, "side", HandSide.Right);
            PlaceHandGrabPointAt(_attach.position);
            _input.SetGripOverride(HandSide.Right, 1f);
            yield return TestUtil.Frames(2);
            Assert.IsFalse(_handle.IsHeld);
        }
    }
}
