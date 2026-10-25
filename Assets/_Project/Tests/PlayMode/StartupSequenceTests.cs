using System.Collections;
using LastTrain.Cockpit;
using LastTrain.Train;
using LastTrain.XR;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LastTrain.Tests
{
    public sealed class StartupSequenceTests
    {
        GameObject _root;
        CockpitButton _mainPower;
        CockpitButton _circuits;
        CockpitButton _ready;
        IndicatorLamp[] _lamps;
        IndicatorLamp _readyLamp;
        TractionInterlock _interlock;
        GrabHandle _lever;
        StartupSequenceController _startup;
        int _readyEvents;
        int _wrongEvents;

        [SetUp]
        public void SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            _readyEvents = 0;
            _wrongEvents = 0;
            _root = new GameObject("Cab");
            _root.SetActive(false);

            _mainPower = CreateButton("main_power");
            _circuits = CreateButton("control_circuits");
            _ready = CreateButton("brake_release_ready");
            _lamps = new[] { CreateLamp("l1"), CreateLamp("l2"), CreateLamp("l3") };
            _readyLamp = CreateLamp("ready");

            _interlock = _root.AddComponent<TractionInterlock>();
            var leverGo = new GameObject("Lever");
            leverGo.transform.SetParent(_root.transform);
            _lever = leverGo.AddComponent<GrabHandle>();

            _startup = _root.AddComponent<StartupSequenceController>();
            TestUtil.SetField(_startup, "steps", new[]
            {
                new StartupSequenceController.Step { title = "MAIN POWER", button = _mainPower, lamp = _lamps[0] },
                new StartupSequenceController.Step { title = "CONTROL CIRCUITS", button = _circuits, lamp = _lamps[1] },
                new StartupSequenceController.Step { title = "READY", button = _ready, lamp = _lamps[2] },
            });
            TestUtil.SetField(_startup, "readyLamp", _readyLamp);
            TestUtil.SetField(_startup, "tractionInterlock", _interlock);
            TestUtil.SetField(_startup, "throttleHandle", _lever);
            _root.SetActive(true);

            _startup.TrainReadyForDeparture += () => _readyEvents++;
            _startup.WrongButtonPressed += (_, _) => _wrongEvents++;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            Object.Destroy(_root);
        }

        CockpitButton CreateButton(string id)
        {
            var go = new GameObject(id);
            go.transform.SetParent(_root.transform);
            var button = go.AddComponent<CockpitButton>();
            TestUtil.SetField(button, "buttonId", id);
            return button;
        }

        IndicatorLamp CreateLamp(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform);
            return go.AddComponent<IndicatorLamp>();
        }

        static IEnumerator Press(CockpitButton button)
        {
            button.SetSimulatedHeld(true);
            yield return TestUtil.Frames(2);
            button.SetSimulatedHeld(false);
            yield return new WaitForSeconds(0.2f);
        }

        [UnityTest]
        public IEnumerator BeforeStartup_TractionLocked_LeverUnavailable_FirstLampHints()
        {
            yield return null;
            Assert.IsFalse(_interlock.IsTractionAllowed);
            Assert.IsTrue(_interlock.IsLockedBy(TractionInterlock.StartupReason));
            Assert.IsFalse(_lever.Interactable);
            Assert.IsFalse(_lever.Accepts(HandSide.Left));
            Assert.AreEqual(LampMode.Blink, _lamps[0].Mode);
            Assert.AreEqual(LampMode.Off, _lamps[1].Mode);
            Assert.AreEqual(LampMode.Off, _readyLamp.Mode);
        }

        [UnityTest]
        public IEnumerator CorrectSequence_UnlocksTractionAndRaisesReadyOnce()
        {
            yield return Press(_mainPower);
            Assert.AreEqual(1, _startup.CurrentStepIndex);
            Assert.AreEqual(LampMode.On, _lamps[0].Mode);
            Assert.AreEqual(LampMode.Blink, _lamps[1].Mode);
            Assert.IsFalse(_interlock.IsTractionAllowed);

            yield return Press(_circuits);
            yield return Press(_ready);

            Assert.IsTrue(_startup.IsComplete);
            Assert.AreEqual(1, _readyEvents);
            Assert.IsTrue(_interlock.IsTractionAllowed);
            Assert.IsTrue(_lever.Interactable);
            Assert.AreEqual(LampMode.On, _readyLamp.Mode);

            // После готовности кнопки запуска больше ничего не делают.
            yield return Press(_mainPower);
            yield return Press(_ready);
            Assert.AreEqual(1, _readyEvents);
            Assert.AreEqual(0, _wrongEvents);
        }

        [UnityTest]
        public IEnumerator WrongPresses_AreIgnored_AndDoNotResetProgress()
        {
            yield return Press(_ready);
            yield return Press(_circuits);
            Assert.AreEqual(0, _startup.CurrentStepIndex);
            Assert.AreEqual(2, _wrongEvents);

            yield return Press(_mainPower);
            // Повторное нажатие уже включённой системы и прыжок через шаг не откатывают прогресс.
            yield return Press(_mainPower);
            yield return Press(_ready);
            Assert.AreEqual(1, _startup.CurrentStepIndex);
            Assert.AreEqual(LampMode.On, _lamps[0].Mode);
            Assert.AreEqual(LampMode.Blink, _lamps[1].Mode);
            Assert.IsFalse(_interlock.IsTractionAllowed);

            yield return Press(_circuits);
            yield return Press(_ready);
            Assert.IsTrue(_startup.IsComplete);
            Assert.AreEqual(1, _readyEvents);
            Assert.AreEqual(4, _wrongEvents);
        }

        [UnityTest]
        public IEnumerator OtherInterlockReasons_StillBlockTractionAfterStartup()
        {
            _interlock.SetLock("shock", true);
            yield return Press(_mainPower);
            yield return Press(_circuits);
            yield return Press(_ready);
            Assert.IsFalse(_interlock.IsTractionAllowed);
            _interlock.SetLock("shock", false);
            Assert.IsTrue(_interlock.IsTractionAllowed);
        }
    }
}
