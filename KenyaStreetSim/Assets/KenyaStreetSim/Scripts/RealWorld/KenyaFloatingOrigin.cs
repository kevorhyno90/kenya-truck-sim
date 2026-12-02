using System;
using UnityEngine;

namespace KenyaStreetSim.RealWorld
{
    /// <summary>
    /// Floating-origin coordinate manager for the 54 km x 61 km Real-Kenya ETS2 world.
    /// Keeps the active player bus, WheelColliders, camera, and nearby streamed tiles within
    /// +/- 1,500 m of Unity's (0,0,0) origin so physics and rendering stay razor-stable anywhere
    /// from Nairobi CBD to Mombasa Island, Kisumu, Eldoret, or Moyale!
    /// </summary>
    public sealed class KenyaFloatingOrigin : MonoBehaviour
    {
        public static KenyaFloatingOrigin Instance { get; private set; }

        [Tooltip("Shift Unity origin whenever the tracked player exceeds this horizontal distance from (0,0).")]
        public float shiftThresholdMeters = 640f;

        /// <summary>Current world XZ offset (in KenyaWorldData coordinates) that sits at Unity scene (0, 0).</summary>
        public Vector2 OriginWorldXZ { get; private set; }

        public event Action<Vector2> OnOriginShifted;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public Vector3 WorldToScene(Vector2 worldXZ, float y)
        {
            return new Vector3(worldXZ.x - OriginWorldXZ.x, y, worldXZ.y - OriginWorldXZ.y);
        }

        public Vector2 SceneToWorldXZ(Vector3 scenePos)
        {
            return new Vector2(scenePos.x + OriginWorldXZ.x, scenePos.z + OriginWorldXZ.y);
        }

        public void SetOriginImmediate(Vector2 newOriginWorldXZ)
        {
            Vector2 delta = newOriginWorldXZ - OriginWorldXZ;
            OriginWorldXZ = newOriginWorldXZ;
            OnOriginShifted?.Invoke(delta);
            Physics.SyncTransforms();
        }

        /// <summary>
        /// Checks if trackedTarget moved beyond shiftThresholdMeters from scene origin and shifts
        /// Transforms, Rigidbodies, Tiles, and PhysX atomically so vehicles NEVER fall through terrain!
        /// </summary>
        public bool CheckAndShift(Transform trackedTarget, Transform[] extraRootsToShift)
        {
            if (trackedTarget == null) return false;
            Vector3 p = trackedTarget.position;
            if (Mathf.Abs(p.x) < shiftThresholdMeters && Mathf.Abs(p.z) < shiftThresholdMeters)
                return false;

            Vector2 shiftXZ = new Vector2(p.x, p.z);
            OriginWorldXZ += shiftXZ;
            Vector3 offset = new Vector3(-shiftXZ.x, 0f, -shiftXZ.y);

            // Shift all static tile meshes/colliders FIRST, then Rigidbodies & Transforms, then sync PhysX atomically!
            OnOriginShifted?.Invoke(shiftXZ);

            if (extraRootsToShift != null)
            {
                for (int i = 0; i < extraRootsToShift.Length; i++)
                {
                    var tr = extraRootsToShift[i];
                    if (tr == null) continue;
                    var rb = tr.GetComponent<Rigidbody>();
                    if (rb != null && !rb.isKinematic)
                    {
                        var prevInterp = rb.interpolation;
                        rb.interpolation = RigidbodyInterpolation.None;
                        tr.position += offset;
                        rb.position = tr.position;
                        rb.interpolation = prevInterp;
                    }
                    else
                    {
                        tr.position += offset;
                    }
                }
            }

            Physics.SyncTransforms();
            return true;
        }
    }
}
