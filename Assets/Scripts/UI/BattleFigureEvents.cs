using System;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>Placed on the object that has the Animator; animation Contact events are forwarded to listeners.</summary>
    public sealed class BattleFigureEvents : MonoBehaviour
    {
        public event Action Contacted;
        public int ContactCount { get; private set; }

        /// <summary>Called by the animation event named <see cref="BattleFigureAnim.ContactEventName"/>.</summary>
        public void Contact() { ContactCount++; Contacted?.Invoke(); }
    }
}
