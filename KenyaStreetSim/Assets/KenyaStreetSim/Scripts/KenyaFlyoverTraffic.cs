using UnityEngine;

namespace KenyaStreetSim
{
    /// <summary>
    /// Smoothly drives lightweight animated traffic vehicles across elevated Kenyan city Superhighway Flyovers
    /// (Nairobi Expressway, Kisumu Kondele Flyover, Nakuru Soilo Overpass, Mombasa Changamwe Flyover!).
    /// </summary>
    public class KenyaFlyoverTraffic : MonoBehaviour
    {
        public float halfSpan = 105f;
        public float laneZOffset = 2.6f;
        public float speedMs = 18f;
        public float phaseOffset;

        private float posX;

        private void Start()
        {
            posX = Mathf.Lerp(-halfSpan, halfSpan, Mathf.Repeat(phaseOffset, 1f));
            UpdateLocalPose();
        }

        private void Update()
        {
            posX += speedMs * Time.deltaTime;
            if (speedMs > 0f && posX > halfSpan) posX = -halfSpan;
            else if (speedMs < 0f && posX < -halfSpan) posX = halfSpan;
            UpdateLocalPose();
        }

        private void UpdateLocalPose()
        {
            var lp = transform.localPosition;
            lp.x = posX;
            lp.z = laneZOffset;
            transform.localPosition = lp;
            transform.localRotation = Quaternion.Euler(0f, speedMs >= 0f ? 90f : -90f, 0f);
        }
    }
}
