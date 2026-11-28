using System;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>Plain allocation accounting for presentation work; it does not affect combat state.</summary>
    public sealed class BattleGcAllocationAudit
    {
        private bool _active;
        private long _battleStart, _clashStart, _total, _worst;
        private int _clashes;
        public bool Active => _active;
        public static long LastBattleBytes { get; private set; }

        public void BeginClash()
        {
            long now = GC.GetAllocatedBytesForCurrentThread();
            if (!_active) { _active = true; _battleStart = now; _total = 0; _worst = 0; _clashes = 0; }
            _clashStart = now;
        }

        public void EndClash()
        {
            if (!_active) return;
            long bytes = Math.Max(0L, GC.GetAllocatedBytesForCurrentThread() - _clashStart);
            _total += bytes; if (bytes > _worst) _worst = bytes; _clashes++;
        }

        public void FinishBattle()
        {
            if (!_active) return;
            long total = Math.Max(_total, Math.Max(0L, GC.GetAllocatedBytesForCurrentThread() - _battleStart));
            LastBattleBytes = total;
            Debug.Log("[GC] clashes=" + _clashes + " bytes=" + total + " avg=" + (_clashes > 0 ? total / _clashes : 0) + " worst=" + _worst);
            _active = false;
        }
    }
}
