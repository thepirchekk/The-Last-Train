using System.Collections;
using LastTrain.Cockpit;
using LastTrain.XR;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LastTrain.Tests
{
    public sealed class CockpitButtonTests
    {
        const float PressDepth = 0.01f;

        GameObject _buttonGo;
        GameObject _tipGo;
        CockpitButton _button;
        Transform _cap;
        int _pressedEvents;
        int _releasedEvents;

        [SetUp]
        public void SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            _buttonGo = new GameObject("Test Button");
            _buttonGo.SetActive(false);
            _cap = new GameObject("Cap").transform;
            _cap.SetParent(_buttonGo.transform, false);
            _button = _buttonGo.AddComponent<CockpitButton>();
            TestUtil.SetField(_button, "cap", _cap);
            _buttonGo.SetActive(true);
            _button.Pressed += (_, _) => _pressedEvents++;
            _button.Released += (_, _) => _releasedEvents++;

            _tipGo = new GameObject("Tip");
            _tipGo.AddComponent<PokeTip>();
            PlaceTip(0.2f);

            _pressedEvents = 0;
            _releasedEvents = 0;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            Object.Destroy(_buttonGo);
            Object.Destroy(_tipGo);
        }

        void PlaceTip(float heightAboveSurface, float sideOffset = 0f)
        {
            // Нижняя точка кончика (радиус 9 мм) на заданной высоте над колпачком.
            _tipGo.transform.position = _buttonGo.transform.TransformPoint(new Vector3(sideOffset, heightAboveSurface + 0.009f, 0f));
        }

        IEnumerator PokeIn()
        {
            PlaceTip(0.02f);
            yield return TestUtil.Frames(2);
            PlaceTip(-0.004f);
            yield return TestUtil.Frames(2);
            PlaceTip(-PressDepth - 0.005f);
            yield return TestUtil.Frames(3);
        }

        IEnumerator PullOut()
        {
            PlaceTip(0.03f);
            yield return new WaitForSeconds(0.25f);
        }

        [UnityTest]
        public IEnumerator PressFromFront_FiresExactlyOncePerPress()
        {
            yield return PokeIn();
            Assert.IsTrue(_button.IsPressed);
            Assert.AreEqual(1, _pressedEvents);
            Assert.Less(_cap.localPosition.y, -PressDepth * 0.9f, "Колпачок должен уйти вниз");

            // Удержание пальца внутри не порождает повторных событий.
            yield return TestUtil.Frames(10);
            Assert.AreEqual(1, _pressedEvents);

            yield return PullOut();
            Assert.IsFalse(_button.IsPressed);
            Assert.AreEqual(1, _releasedEvents);
            Assert.AreEqual(0f, _cap.localPosition.y, 1e-4f, "Колпачок вернулся");

            yield return PokeIn();
            yield return PullOut();
            Assert.AreEqual(2, _pressedEvents);
            Assert.AreEqual(2, _button.PressCount);
        }

        [UnityTest]
        public IEnumerator Hover_DoesNotPress()
        {
            PlaceTip(0.02f);
            yield return TestUtil.Frames(3);
            Assert.IsTrue(_button.IsHovered);
            Assert.IsFalse(_button.IsPressed);
            Assert.AreEqual(0, _pressedEvents);
        }

        [UnityTest]
        public IEnumerator ShallowTouch_BelowThreshold_DoesNotPress()
        {
            PlaceTip(0.02f);
            yield return TestUtil.Frames(2);
            PlaceTip(-PressDepth * 0.5f);
            yield return TestUtil.Frames(3);
            Assert.IsFalse(_button.IsPressed);
            Assert.AreEqual(0, _pressedEvents);
        }

        [UnityTest]
        public IEnumerator ApproachFromBehind_DoesNotPress()
        {
            PlaceTip(-0.05f);
            yield return TestUtil.Frames(2);
            PlaceTip(-PressDepth - 0.002f);
            yield return TestUtil.Frames(3);
            Assert.IsFalse(_button.IsHovered);
            Assert.AreEqual(0, _pressedEvents);
        }

        [UnityTest]
        public IEnumerator ApproachOutsideRadius_DoesNotPress()
        {
            PlaceTip(0.02f, 0.06f);
            yield return TestUtil.Frames(2);
            PlaceTip(-PressDepth, 0.06f);
            yield return TestUtil.Frames(3);
            Assert.AreEqual(0, _pressedEvents);
        }

        [UnityTest]
        public IEnumerator HoldMode_TracksHeldTime()
        {
            TestUtil.SetField(_button, "mode", ButtonMode.Hold);
            yield return PokeIn();
            Assert.IsTrue(_button.IsHeld);
            yield return new WaitForSeconds(0.3f);
            Assert.Greater(_button.HeldTime, 0.25f);
            Assert.AreEqual(1, _pressedEvents);

            yield return PullOut();
            Assert.IsFalse(_button.IsHeld);
            Assert.AreEqual(0f, _button.HeldTime);
        }

        [UnityTest]
        public IEnumerator Locked_IgnoresPresses()
        {
            _button.Locked = true;
            yield return PokeIn();
            Assert.IsFalse(_button.IsPressed);
            Assert.AreEqual(0, _pressedEvents);

            yield return PullOut();
            _button.Locked = false;
            yield return PokeIn();
            Assert.AreEqual(1, _pressedEvents);
        }

        [UnityTest]
        public IEnumerator FlushCabRows_PressAndReleaseInTheirLocalFrame()
        {
            // Original side groups, mounted flush, with the informant in the right-hand tools row.
            var positions = new[] { new Vector3(0f, .805f, .49f), new Vector3(.56f, .756f, .26f),
                new Vector3(-.56f, .756f, .26f), new Vector3(.64668f, .756f, .19228f) };
            var yaws = new[] { 0f, 38f, -38f, 38f };
            var pitches = new[] { -20f, 0f, 0f, 0f };
            for (var i = 0; i < positions.Length; i++)
            {
                _buttonGo.transform.SetPositionAndRotation(positions[i], Quaternion.Euler(pitches[i], yaws[i], 0f));
                yield return PokeIn();
                Assert.IsTrue(_button.IsPressed, "Flush row " + i);
                Assert.AreEqual(i + 1, _pressedEvents);
                yield return PullOut();
                Assert.IsFalse(_button.IsPressed);
                Assert.AreEqual(i + 1, _releasedEvents);
                Assert.AreEqual(0f, _cap.localPosition.y, 1e-4f);
            }
        }

        [UnityTest]
        public IEnumerator SimulatedPress_FiresOnce()
        {
            _button.SetSimulatedHeld(true);
            yield return TestUtil.Frames(3);
            _button.SetSimulatedHeld(false);
            yield return new WaitForSeconds(0.25f);
            Assert.AreEqual(1, _pressedEvents);
            Assert.AreEqual(1, _releasedEvents);
        }
    }
}
