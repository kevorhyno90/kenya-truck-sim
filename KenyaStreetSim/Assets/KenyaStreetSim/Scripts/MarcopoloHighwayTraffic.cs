using System.Collections.Generic;
using UnityEngine;

namespace KenyaStreetSim
{
    /// <summary>
    /// Endless Kenyan LHT highway traffic controller for the Marcopolo 1800 DD Test Drive scene.
    /// Moves real 3D Kenyan vehicles smoothly in both:
    ///   - Oncoming Right Lane (+X, heading -Z toward the player with headlights)
    ///   - Same-Direction Left Lane (-X, heading +Z ahead of the player for realistic overtaking)
    /// Includes smart following/braking so same-lane traffic never rear-ends a parked or slower player bus,
    /// and wraps oncoming traffic seamlessly ahead of the player so approaching vehicles are always in view.
    /// </summary>
    public class MarcopoloHighwayTraffic : MonoBehaviour
    {
        [System.Serializable]
        public class TrafficCar
        {
            public Transform root;
            public float laneX;
            public float speedMs; // positive = +Z (same direction), negative = -Z (oncoming)
            public float minZ;
            public float maxZ;
            [System.NonSerialized] public float hornPullOffset;
            [System.NonSerialized] public float hornTimer;
        }

        public static MarcopoloHighwayTraffic Instance { get; private set; }

        private void Awake() => Instance = this;
        private void OnDestroy() { if (Instance == this) Instance = null; }

        public static int NotifyPlayerHorn(Vector3 hornPos, Vector3 hornFwd)
        {
            if (Instance == null || Instance.vehicles == null) return 0;
            int reacted = 0;
            for (int i = 0; i < Instance.vehicles.Count; i++)
            {
                var v = Instance.vehicles[i];
                if (v == null || v.root == null) continue;
                Vector3 toCar = v.root.position - hornPos;
                toCar.y = 0f;
                float fwd = Vector3.Dot(toCar, hornFwd);
                if (fwd > -4f && fwd < 75f && Mathf.Abs(toCar.x) < 7.5f)
                {
                    v.hornTimer = 5.5f;
                    reacted++;
                }
            }
            return reacted;
        }

        public Transform playerBus;
        public float wrapAheadDist = 520f;
        public float wrapBehindDist = 140f;
        public float highwayMinZ = -140f;
        public float highwayMaxZ = 1520f;
        public List<TrafficCar> vehicles = new List<TrafficCar>();

        private void Update()
        {
            float dt = Time.deltaTime;
            float playerZ = playerBus != null ? playerBus.position.z : 0f;
            float playerX = playerBus != null ? playerBus.position.x : -4.2f;

            for (int i = 0; i < vehicles.Count; i++)
            {
                var v = vehicles[i];
                if (v == null || v.root == null) continue;

                Vector3 pos = v.root.position;
                if (v.hornTimer > 0f) v.hornTimer -= dt;
                float targetPull = v.hornTimer > 0f ? (v.speedMs > 0f ? -2.4f : 2.2f) : 0f;
                v.hornPullOffset = Mathf.MoveTowards(v.hornPullOffset, targetPull, dt * 2.8f);
                pos.x = v.laneX + v.hornPullOffset;
                float effectiveSpeed = v.speedMs;

                // Smart braking: never rear-end the player bus or another vehicle in the same lane!
                if (v.speedMs > 0f)
                {
                    if (playerBus != null && Mathf.Abs(playerX - v.laneX) < 3.4f)
                    {
                        float gapToPlayer = playerZ - pos.z;
                        if (gapToPlayer > 0f && gapToPlayer < 36f)
                            effectiveSpeed *= Mathf.InverseLerp(20f, 36f, gapToPlayer);
                    }
                    // Also yield to slower traffic ahead in the same lane
                    for (int j = 0; j < vehicles.Count; j++)
                    {
                        if (j == i || vehicles[j] == null || vehicles[j].root == null) continue;
                        if (Mathf.Abs(vehicles[j].laneX - v.laneX) > 1.8f) continue;
                        float gap = vehicles[j].root.position.z - pos.z;
                        if (gap > 0f && gap < 28f)
                            effectiveSpeed = Mathf.Min(effectiveSpeed, Mathf.Max(0f, vehicles[j].speedMs * Mathf.InverseLerp(16f, 28f, gap)));
                    }
                }
                else
                {
                    // Oncoming traffic heading -Z: yield if another oncoming vehicle is right ahead (-Z)
                    for (int j = 0; j < vehicles.Count; j++)
                    {
                        if (j == i || vehicles[j] == null || vehicles[j].root == null) continue;
                        if (Mathf.Abs(vehicles[j].laneX - v.laneX) > 1.8f) continue;
                        float gap = pos.z - vehicles[j].root.position.z;
                        if (gap > 0f && gap < 28f)
                            effectiveSpeed = Mathf.Max(effectiveSpeed, vehicles[j].speedMs * Mathf.InverseLerp(16f, 28f, gap));
                    }
                }

                pos.z += effectiveSpeed * dt;

                // Keep vehicles continuously populating the highway window ahead of the player
                if (v.speedMs < 0f)
                {
                    // Oncoming traffic heading -Z: once behind player, seamlessly respawn far ahead in oncoming lane
                    float backLimit = Mathf.Max(highwayMinZ, playerZ - wrapBehindDist);
                    if (pos.z < backLimit)
                    {
                        float targetZ = Mathf.Min(highwayMaxZ - 20f, playerZ + wrapAheadDist + (i % 4) * 34f);
                        pos.z = FindClearZ(targetZ, v.laneX, i, step: 45f);
                    }
                }
                else
                {
                    // Same-direction traffic heading +Z: stay ahead of the player for scenic highway overtaking
                    float frontLimit = Mathf.Min(highwayMaxZ, playerZ + wrapAheadDist + 140f);
                    float backLimit = Mathf.Max(highwayMinZ, playerZ - wrapBehindDist);
                    if (pos.z > frontLimit)
                    {
                        // Respawn cleanly ahead (or far behind only once player is cruising down highway)
                        float targetZ = Mathf.Min(highwayMaxZ - 25f, playerZ + 95f + (i % 4) * 55f);
                        pos.z = FindClearZ(targetZ, v.laneX, i, step: 42f);
                    }
                    else if (pos.z < backLimit)
                    {
                        float targetZ = Mathf.Min(highwayMaxZ - 25f, playerZ + 180f + (i % 3) * 50f);
                        pos.z = FindClearZ(targetZ, v.laneX, i, step: 42f);
                    }
                }

                v.root.position = pos;
            }
        }

        private float FindClearZ(float desiredZ, float laneX, int selfIdx, float step)
        {
            float z = desiredZ;
            for (int attempt = 0; attempt < 10; attempt++)
            {
                bool blocked = false;
                if (playerBus != null && Mathf.Abs(playerBus.position.x - laneX) < 3.4f && Mathf.Abs(playerBus.position.z - z) < 38f)
                    blocked = true;

                if (!blocked)
                {
                    for (int j = 0; j < vehicles.Count; j++)
                    {
                        if (j == selfIdx || vehicles[j] == null || vehicles[j].root == null) continue;
                        if (Mathf.Abs(vehicles[j].laneX - laneX) > 1.8f) continue;
                        if (Mathf.Abs(vehicles[j].root.position.z - z) < 28f)
                        {
                            blocked = true;
                            break;
                        }
                    }
                }
                if (!blocked) return Mathf.Clamp(z, highwayMinZ + 10f, highwayMaxZ - 10f);
                z += step;
            }
            return Mathf.Clamp(z, highwayMinZ + 10f, highwayMaxZ - 10f);
        }
    }
}
