using UnityEngine;

namespace PacificState.Vehicles
{
    /// <summary>Simple smooth chase camera for the vehicle test scene.</summary>
    public class VehicleChaseCamera : MonoBehaviour
    {
        public Transform target;
        public Vector3 offset = new Vector3(0f, 2.6f, 7.6f);
        public float positionSmooth = 4f;
        public float rotationSmooth = 6f;
        public float lookHeight = 1.1f;

        private void Start()
        {
            if (target != null)
                Snap();
        }

        public void Snap()
        {
            if (target == null)
                return;
            transform.position = target.TransformPoint(offset);
            Vector3 look = target.position + Vector3.up * lookHeight - target.forward * 2f;
            transform.rotation = Quaternion.LookRotation(look - transform.position, Vector3.up);
        }

        private void LateUpdate()
        {
            if (target == null)
                return;

            Vector3 desired = target.TransformPoint(offset);
            float posT = 1f - Mathf.Exp(-positionSmooth * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, desired, posT);

            Vector3 lookAt = target.position + Vector3.up * lookHeight - target.forward * 2f;
            Quaternion desiredRotation = Quaternion.LookRotation(lookAt - transform.position, Vector3.up);
            float rotT = 1f - Mathf.Exp(-rotationSmooth * Time.deltaTime);
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRotation, rotT);
        }
    }
}
