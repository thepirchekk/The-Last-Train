using System.Collections;
using LastTrain.Cockpit;
using LastTrain.DebugTools;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace LastTrain.Tests
{
    public sealed class PauseInputTests
    {
        [UnityTest]
        public IEnumerator MenuArrows_DoNotChangeThrottleWhilePaused()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var root = new GameObject("Pause input regression");
            var lever = root.AddComponent<ThrottleLeverController>();
            var input = root.AddComponent<DebugThrottleKeyboard>();
            TestUtil.SetField(input, "lever", lever);
            try
            {
                yield return null;
                var before = lever.Notch;
                Time.timeScale = 0f;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.UpArrow));
                InputSystem.Update();
                input.SendMessage("Update");
                lever.SendMessage("Update");
                Assert.That(lever.Notch, Is.EqualTo(before), "Стрелка меню не должна менять тягу");
                yield return null;
                yield return null;
                Assert.That(lever.Notch, Is.EqualTo(before), "Стрелка меню не должна менять тягу");
            }
            finally
            {
                Time.timeScale = 1f;
                Object.Destroy(root);
                InputSystem.RemoveDevice(keyboard);
            }
        }

        [Test]
        public void Results_ReenableTextAfterCabPowerDown()
        {
            var root = new GameObject("Results visibility regression");
            var text = new GameObject("Central screen").AddComponent<TextMesh>();
            text.transform.SetParent(root.transform);
            var menu = root.AddComponent<CabScreenMenu>();
            TestUtil.SetField(menu, "label", text);
            text.GetComponent<MeshRenderer>().enabled = false;
            try
            {
                menu.ShowResults(new LastTrain.Score.RunStats());
                Assert.That(text.gameObject.activeInHierarchy, Is.True);
                Assert.That(text.GetComponent<MeshRenderer>().enabled, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
