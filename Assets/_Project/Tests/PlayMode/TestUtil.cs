using System.Collections;
using System.Reflection;
using UnityEngine;

namespace LastTrain.Tests
{
    static class TestUtil
    {
        public static void SetField(object target, string field, object value)
        {
            var info = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert(info != null, $"Нет поля {field} у {target.GetType().Name}");
            info.SetValue(target, value);
        }

        public static IEnumerator Frames(int count)
        {
            for (var i = 0; i < count; i++)
                yield return null;
        }

        static void Assert(bool condition, string message)
        {
            if (!condition)
                throw new System.InvalidOperationException(message);
        }
    }
}
