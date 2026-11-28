using System;
using System.Collections;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-454: a presentation coroutine (hit, lunge, shake) must never leave the board half-animated because one step threw. C# cannot yield inside try/catch, so this steps the inner routine by hand:
    /// an exception is logged, <paramref name="onFault"/> runs (reset offsets, finish the death) and the routine ends instead of dying silently with its state dangling. Plain method, EditMode-testable (step it with MoveNext).
    /// </summary>
    public static class PresentationGuard
    {
        public static IEnumerator Run(IEnumerator inner, string label, Action onFault)
        {
            if (inner == null) yield break;
            while (true)
            {
                object current;
                try
                {
                    if (!inner.MoveNext()) yield break;
                    current = inner.Current;
                }
                catch (Exception ex)
                {
                    Debug.LogError("[Battle] presentation routine '" + label + "' failed and was completed early: " + ex);
                    try { onFault?.Invoke(); } catch (Exception ex2) { Debug.LogError("[Battle] fault handler of '" + label + "' failed: " + ex2.Message); }
                    yield break;
                }
                yield return current;
            }
        }
    }
}
