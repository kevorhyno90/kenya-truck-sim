using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace KenyaStreetSim
{
    /// <summary>
    /// Holdable on-screen real bus pedal (FUEL / BRAKE) for mouse & touch input.
    /// Continuously reports pressed state while held and safely releases on pointer exit or disable.
    /// </summary>
    public class KenyaHoldPedalButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public bool IsHeld { get; private set; }
        public event Action<bool> OnHeldChanged;

        public void OnPointerDown(PointerEventData eventData)
        {
            SetHeld(true);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            SetHeld(false);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            SetHeld(false);
        }

        private void OnDisable()
        {
            SetHeld(false);
        }

        private void SetHeld(bool held)
        {
            if (IsHeld == held) return;
            IsHeld = held;
            OnHeldChanged?.Invoke(held);
        }
    }
}
