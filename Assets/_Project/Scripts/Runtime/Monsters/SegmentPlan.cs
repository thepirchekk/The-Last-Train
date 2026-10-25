using System.Collections.Generic;
using LastTrain.Config;

namespace LastTrain.Monsters
{
    /// <summary>
    /// План перегона: какие монстры и на какой дистанции пути выпускаются. Монстры распределяются
    /// равномерно по полезной части перегона в случайном порядке. Без MonoBehaviour — проверяется тестами.
    /// </summary>
    public static class SegmentPlan
    {
        public readonly struct Entry
        {
            public readonly MonsterKind Kind;
            /// <summary>Дистанция поезда по пути, после которой монстр выпускается.</summary>
            public readonly float TriggerDistance;

            public Entry(MonsterKind kind, float triggerDistance)
            {
                Kind = kind;
                TriggerDistance = triggerDistance;
            }
        }

        /// <param name="from">Начало полезной части перегона (поезд уже выехал).</param>
        /// <param name="to">Последняя дистанция поезда, на которой ещё есть смысл выпускать монстров.</param>
        public static List<Entry> Build(SegmentConfig config, float from, float to, System.Random random)
        {
            var result = new List<Entry>();
            if (config == null || config.isQuiet || config.TotalMonsters == 0)
                return result;

            var kinds = new List<MonsterKind>();
            for (var i = 0; i < config.crawlerCount; i++)
                kinds.Add(MonsterKind.Crawler);
            for (var i = 0; i < config.bruteCount; i++)
                kinds.Add(MonsterKind.Brute);
            for (var i = kinds.Count - 1; i > 0; i--)
            {
                var j = random.Next(i + 1);
                (kinds[i], kinds[j]) = (kinds[j], kinds[i]);
            }

            var span = to > from ? to - from : 0f;
            for (var i = 0; i < kinds.Count; i++)
                result.Add(new Entry(kinds[i], from + (i + 0.5f) / kinds.Count * span));
            return result;
        }
    }
}
