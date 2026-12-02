using UnityEngine;

namespace AlpineRush
{
    public class ChaseCamera : MonoBehaviour
    {
        public Transform Target;
        public ArcadeVehicle Vehicle;
        Vector3 smooth;
        bool ready;
        bool wasAir;
        float shake;
        Camera cam;

        void LateUpdate()
        {
            if (Target == null) return;
            if (cam == null) cam = GetComponent<Camera>();
            Vector3 camUp = Vector3.Slerp(Target.up, Vector3.up, 0.42f).normalized;
            if (camUp.sqrMagnitude < 0.01f) camUp = Vector3.up;
            Vector3 desired = Target.position - Target.forward * 6.4f + camUp * 2.4f;
            Vector3 from = Target.position + camUp * 1.4f;
            if (Physics.Linecast(from, desired, out RaycastHit hit, AlpineLayers.WallMask, QueryTriggerInteraction.Ignore))
                desired = Vector3.Lerp(from, hit.point, 0.85f);

            float blend = 1f - Mathf.Exp(-6.5f * Time.deltaTime);
            if (!ready)
            {
                smooth = desired;
                ready = true;
            }
            smooth = Vector3.Lerp(smooth, desired, blend);
            bool air = Vehicle != null && !Vehicle.Grounded && Vehicle.SpeedKmh > 30f;
            if (wasAir && !air) shake = 0.45f;
            wasAir = air;
            shake = Mathf.MoveTowards(shake, 0f, 1.6f * Time.deltaTime);
            Vector3 shakeOffset = shake > 0.01f ? Random.insideUnitSphere * shake * 0.22f : Vector3.zero;
            transform.position = smooth + shakeOffset;
            Vector3 look = Target.position + Target.forward * 8f + camUp * 1.05f;
            var aim = Quaternion.LookRotation(look - transform.position, camUp);
            transform.rotation = Quaternion.Slerp(transform.rotation, aim, 1f - Mathf.Exp(-8f * Time.deltaTime));

            if (cam != null && Vehicle != null)
            {
                float fov = Mathf.Lerp(68f, 86f, Vehicle.Speed01);
                if (Vehicle.NitroActive) fov += 7f;
                fov += 16f * Vehicle.BoostKick;
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov, 6.5f * Time.deltaTime);
            }
        }
    }

    public class MinimapCamera : MonoBehaviour
    {
        public Transform Target;
        public float Height = 150f;

        void LateUpdate()
        {
            if (Target == null) return;
            transform.position = new Vector3(Target.position.x, Target.position.y + Height, Target.position.z);
            transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        }
    }
}
