using System.Collections.Generic;
using UnityEngine;

#pragma warning disable IDE0130
namespace KenyaStreetSim
#pragma warning restore IDE0130
{
    /// <summary>
    /// Lightweight role marker on each terminal's Station Manager so the on-foot driver
    /// can walk up and press [E] to view/collect regional parcels and dispatch info with zero string searches.
    /// </summary>
    public sealed class EnaStationManagerTag : MonoBehaviour
    {
        public static readonly List<EnaStationManagerTag> All = new(64);
        public BusStageZone stage;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => All.Clear();

        private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        private void OnDisable() { All.Remove(this); }
    }
}
