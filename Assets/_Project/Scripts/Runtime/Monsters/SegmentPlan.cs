using System;
using System.Collections.Generic;
using LastTrain.Config;

namespace LastTrain.Monsters
{
    /// <summary>
    /// План перегона: какие монстры и на какой дистанции пути выпускаются. Монстры распределяются
    /// равномерно по полезной части перегона, Громилы — вразбивку между Ползунами. Без MonoBehaviour — проверяется тестами.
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

            // Громилы раскладываются равномерно между Ползунами, а не перемешиваются случайно:
            // при случайном порядке две Громилы шли подряд. Случайный только сдвиг всей раскладки.
            var total = config.crawlerCount + config.bruteCount;
            var kinds = new List<MonsterKind>();
            for (var i = 0; i < total; i++)
                kinds.Add(MonsterKind.Crawler);
            if (config.bruteCount > 0)
            {
                var gap = (float)total / config.bruteCount;
                var shift = (float)random.NextDouble() * 0.5f + 0.25f;
                for (var k = 0; k < config.bruteCount; k++)
                    kinds[Math.Min(total - 1, (int)((k + shift) * gap))] = MonsterKind.Brute;
            }

            var span = to > from ? to - from : 0f;
            for (var i = 0; i < kinds.Count; i++)
                result.Add(new Entry(kinds[i], from + (i + 0.5f) / kinds.Count * span));
            return result;
        }
    }
}
