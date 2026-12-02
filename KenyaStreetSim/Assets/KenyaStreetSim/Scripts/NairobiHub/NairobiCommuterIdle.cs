using UnityEngine;

namespace KenyaStreetSim.NairobiHub
{
    /// <summary>
    /// Relaxes rigged 3D Kenyan waiting commuters out of static T-pose into natural,
    /// warm standing posture with subtle breathing sway and curious head-glances toward arriving buses.
    /// </summary>
    public sealed class NairobiCommuterIdle : MonoBehaviour
    {
        private Transform leftArm;
        private Transform rightArm;
        private Transform headBone;
        private Quaternion baseLeftRot;
        private Quaternion baseRightRot;
        private Quaternion baseHeadRot;
        private float phase;

        private void Start()
        {
            phase = (transform.position.x * 0.37f + transform.position.z * 0.21f) % 6.28f;
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (leftArm == null && (n.Contains("upperarm.l") || n.Contains("upper_arm.l") || n.Contains("leftarm") || n.Contains("arm_l") || n.Contains("shoulder.l")))
                {
                    leftArm = t;
                    baseLeftRot = t.localRotation;
                }
                else if (rightArm == null && (n.Contains("upperarm.r") || n.Contains("upper_arm.r") || n.Contains("rightarm") || n.Contains("arm_r") || n.Contains("shoulder.r")))
                {
                    rightArm = t;
                    baseRightRot = t.localRotation;
                }
                else if (headBone == null && n.Contains("head"))
                {
                    headBone = t;
                    baseHeadRot = t.localRotation;
                }
            }

            // Relax arms naturally downward from T-pose!
            if (leftArm != null) leftArm.localRotation = baseLeftRot * Quaternion.Euler(0f, 0f, -66f);
            if (rightArm != null) rightArm.localRotation = baseRightRot * Quaternion.Euler(0f, 0f, +66f);
        }

        private void LateUpdate()
        {
            float t = Time.time + phase;
            if (leftArm != null)
                leftArm.localRotation = baseLeftRot * Quaternion.Euler(Mathf.Sin(t * 1.1f) * 3f, 0f, -66f);
            if (rightArm != null)
                rightArm.localRotation = baseRightRot * Quaternion.Euler(-Mathf.Sin(t * 1.1f) * 3f, 0f, +66f);
            if (headBone != null)
                headBone.localRotation = baseHeadRot * Quaternion.Euler(Mathf.Sin(t * 0.8f) * 4f, Mathf.Sin(t * 0.55f) * 14f, 0f);
        }
    }
}
