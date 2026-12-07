using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastTrain.Train
{
    /// <summary>
    /// Общая блокировка тяги: тяга разрешена, только когда ни одна система её не держит
    /// (запуск в депо, отключение тяги разрядом, разрушение поезда).
    /// </summary>
    public sealed class TractionInterlock : MonoBehaviour
    {
        public const string StartupReason = "startup";

        readonly HashSet<string> _locks = new HashSet<string>();

        public bool IsTractionAllowed => _locks.Count == 0;
        public IReadOnlyCollection<string> ActiveLocks => _locks;

        /// <summary>true — тяга разрешена.</summary>
        public event Action<bool> Changed;

        public bool IsLockedBy(string reason) => _locks.Contains(reason);

        public void SetLock(string reason, bool locked)
        {
            var wasAllowed = IsTractionAllowed;
            if (locked)
                _locks.Add(reason);
            else
                _locks.Remove(reason);

            if (wasAllowed != IsTractionAllowed)
                Changed?.Invoke(IsTractionAllowed);
        }
    }
}
