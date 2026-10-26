using System;
using UnityEngine;

namespace LastTrain.Cockpit
{
    /// <summary>
    /// Короткие сообщения в поле зрения (GDD, раздел 17): «ПЕРЕГОН N», «СТАНЦИЯ …», финал.
    /// Источники не знают про экран: CabMessageDisplay подписывается сам.
    /// </summary>
    public static class CabMessages
    {
        public const float DefaultDuration = 2.5f;

        public static event Action<string, float> Shown;

        public static string Last { get; private set; }

        public static void Show(string text, float duration = DefaultDuration)
        {
            Last = text;
            Shown?.Invoke(text, duration);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Shown = null;
            Last = null;
        }
    }
}
