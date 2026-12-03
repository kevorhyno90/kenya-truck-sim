using UnityEngine;

namespace KenyaStreetSim.NairobiHub
{
    /// <summary>
    /// Relaxes rigged 3D Kenyan commuters cleanly out of T-pose into natural standing posture
    /// (works in BOTH Edit Mode at build time via ApplyNaturalStandingPose and smoothly breathes in Play Mode).
    /// Uses exact geometric bone-direction alignment so arms ALWAYS hang naturally downward regardless of glTF bone roll!
    /// </summary>
    public sealed class NairobiCommuterIdle : MonoBehaviour
    {
        private Transform headBone;
        private Transform chestBone;
        private Quaternion baseHeadRot;
        private Quaternion baseChestRot;
        private float phase;
        private bool initialized;

        public static void ApplyNaturalStandingPose(Transform root)
        {
            if (root == null) return;
            Transform upperL = null, lowerL = null, handL = null;
            Transform upperR = null, lowerR = null, handR = null;

            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (n == "upperarm.l" || n == "upper_arm.l" || n == "leftarm") upperL = t;
                else if (n == "lowerarm.l" || n == "lower_arm.l" || n == "leftforearm") lowerL = t;
                else if (n == "hand.l" || n == "lefthand") handL = t;
                else if (n == "upperarm.r" || n == "upper_arm.r" || n == "rightarm") upperR = t;
                else if (n == "lowerarm.r" || n == "lower_arm.r" || n == "rightforearm") lowerR = t;
                else if (n == "hand.r" || n == "righthand") handR = t;
            }

            AlignBoneDirection(upperL, lowerL, (-root.up * 0.96f - root.right * 0.16f + root.forward * 0.08f).normalized);
            AlignBoneDirection(lowerL, handL,  (-root.up * 0.92f - root.right * 0.08f + root.forward * 0.24f).normalized);
            AlignBoneDirection(upperR, lowerR, (-root.up * 0.96f + root.right * 0.16f + root.forward * 0.08f).normalized);
            AlignBoneDirection(lowerR, handR,  (-root.up * 0.92f + root.right * 0.08f + root.forward * 0.24f).normalized);
        }

        private static void AlignBoneDirection(Transform bone, Transform child, Vector3 desiredWorldDir)
        {
            if (bone == null || child == null) return;
            Vector3 currentDir = (child.position - bone.position);
            if (currentDir.sqrMagnitude < 1e-6f) return;
            Quaternion delta = Quaternion.FromToRotation(currentDir.normalized, desiredWorldDir);
            bone.rotation = delta * bone.rotation;
        }

        private void Start()
        {
            phase = (transform.position.x * 0.37f + transform.position.z * 0.21f) % 6.28f;
            ApplyNaturalStandingPose(transform);

            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (headBone == null && n == "head") { headBone = t; baseHeadRot = t.localRotation; }
                else if (chestBone == null && (n == "chest" || n == "torso")) { chestBone = t; baseChestRot = t.localRotation; }
            }
            initialized = true;
        }

        private void LateUpdate()
        {
            if (!initialized) return;
            float t = Time.time + phase;
            if (chestBone != null)
                chestBone.localRotation = baseChestRot * Quaternion.Euler(Mathf.Sin(t * 1.4f) * 1.2f, 0f, 0f);
            if (headBone != null)
                headBone.localRotation = baseHeadRot * Quaternion.Euler(Mathf.Sin(t * 0.7f) * 3.5f, Mathf.Sin(t * 0.48f) * 14f, 0f);
        }
    }
}
