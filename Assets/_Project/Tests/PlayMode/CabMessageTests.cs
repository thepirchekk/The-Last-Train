using System.Collections;
using LastTrain.Cockpit;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LastTrain.Tests
{
    public sealed class CabMessageTests
    {
        GameObject _root;
        CabMessageDisplay _display;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Message Test");
            _root.SetActive(false);
            var text = new GameObject("Text").AddComponent<TextMesh>();
            text.transform.SetParent(_root.transform);
            _display = _root.AddComponent<CabMessageDisplay>();
            TestUtil.SetField(_display, "label", text);
            _root.SetActive(true);
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(_root);
        }

        [UnityTest]
        public IEnumerator Message_ShowsBriefly_ThenHides()
        {
            Assert.That(_display.IsVisible, Is.False, "постоянного HUD нет");

            CabMessages.Show("ПЕРЕГОН 3", 1f);
            yield return null;
            Assert.That(_display.IsVisible, Is.True);
            Assert.That(_display.Text, Is.EqualTo("ПЕРЕГОН 3"));

            var end = Time.unscaledTime + 1.3f;
            while (Time.unscaledTime < end)
                yield return null;
            Assert.That(_display.IsVisible, Is.False);
        }
    }
}
