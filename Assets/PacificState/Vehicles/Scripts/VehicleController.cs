using UnityEngine;

namespace PacificState.Vehicles
{
    /// <summary>
    /// Arcade vehicle controller using four (or six) WheelColliders.
    /// The source models face -Z, so every WheelCollider is yawed 180 degrees
    /// and positive throttle drives the vehicle towards its visual front.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class VehicleController : MonoBehaviour
    {
        [Header("Wheels")]
        public WheelCollider[] allWheels;
        public WheelCollider[] steerWheels;
        public WheelCollider[] driveWheels;
        public Transform[] steerVisuals;
        public Transform[] spinVisuals;

        [Header("Engine")]
        public float maxMotorTorque = 2200f;
        public float maxReverseTorque = 1200f;
        public float maxSteerAngle = 32f;
        public float steerRate = 130f;
        public float brakeTorque = 3800f;
        public float handbrakeTorque = 6500f;
        public float topSpeed = 42f;
        public float downforce = 0.8f;

        [Header("Input")]
        public bool playerControlled = true;

        private Rigidbody _rb;
        private float _throttle;
        private float _steerInput;
        private bool _handbrake;
        private float _steerAngle;
        private float[] _spinAngles;
        private Vector3[] _baseWheelLocal;

        public float SpeedKph => _rb != null ? _rb.linearVelocity.magnitude * 3.6f : 0f;
        public bool IsPlayerControlled => playerControlled;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.centerOfMass = new Vector3(0f, 0.35f, 0f);
            _spinAngles = new float[spinVisuals != null ? spinVisuals.Length : 0];
            _baseWheelLocal = new Vector3[steerVisuals != null ? steerVisuals.Length : 0];
            for (int i = 0; i < _baseWheelLocal.Length; i++)
            {
                if (steerVisuals[i] != null)
                    _baseWheelLocal[i] = steerVisuals[i].localPosition;
            }
        }

        private void Update()
        {
            if (playerControlled)
            {
                _throttle = Input.GetAxis("Vertical");
                _steerInput = Input.GetAxis("Horizontal");
                _handbrake = Input.GetKey(KeyCode.Space);
            }

            UpdateWheelVisuals();
        }

        private void FixedUpdate()
        {
            float forwardSpeed = Vector3.Dot(_rb.linearVelocity, -transform.forward);

            float motor = 0f;
            if (_throttle > 0.01f && forwardSpeed < topSpeed)
                motor = _throttle * maxMotorTorque;
            else if (_throttle < -0.01f && forwardSpeed > -topSpeed * 0.45f)
                motor = _throttle * maxReverseTorque;

            for (int i = 0; i < driveWheels.Length; i++)
            {
                if (driveWheels[i] != null)
                    driveWheels[i].motorTorque = motor;
            }

            float targetSteer = _steerInput * maxSteerAngle;
            _steerAngle = Mathf.MoveTowards(_steerAngle, targetSteer, steerRate * Time.fixedDeltaTime);
            for (int i = 0; i < steerWheels.Length; i++)
            {
                if (steerWheels[i] != null)
                    steerWheels[i].steerAngle = _steerAngle;
            }

            bool coasting = Mathf.Abs(_throttle) < 0.05f;
            float speedBrake = coasting ? brakeTorque * Mathf.Clamp01(Mathf.Abs(forwardSpeed) / 2.5f) : 0f;
            float brake = _handbrake ? handbrakeTorque : speedBrake;
            for (int i = 0; i < allWheels.Length; i++)
            {
                if (allWheels[i] != null)
                    allWheels[i].brakeTorque = brake;
            }

            if (downforce > 0f)
                _rb.AddForce(-transform.up * (downforce * _rb.linearVelocity.sqrMagnitude), ForceMode.Force);
        }

        private void UpdateWheelVisuals()
        {
            for (int i = 0; i < allWheels.Length; i++)
            {
                WheelCollider wc = allWheels[i];
                if (wc == null)
                    continue;

                if (i < steerVisuals.Length && steerVisuals[i] != null)
                {
                    wc.GetWorldPose(out Vector3 posePosition, out _);
                    Vector3 local = transform.InverseTransformPoint(posePosition);
                    Vector3 p = _baseWheelLocal[i];
                    p.y = local.y;
                    steerVisuals[i].localPosition = p;
                    steerVisuals[i].localRotation = Quaternion.Euler(0f, wc.steerAngle, 0f);
                }

                if (i < spinVisuals.Length && spinVisuals[i] != null)
                {
                    _spinAngles[i] -= wc.rpm * 6f * Time.deltaTime;
                    spinVisuals[i].localRotation = Quaternion.Euler(_spinAngles[i], 0f, 0f);
                }
            }
        }

        /// <summary>Mobile / AI input hook. Set playerControlled to false first.</summary>
        public void SetInput(float throttle, float steer, bool handbrake)
        {
            _throttle = Mathf.Clamp(throttle, -1f, 1f);
            _steerInput = Mathf.Clamp(steer, -1f, 1f);
            _handbrake = handbrake;
        }

        /// <summary>Horn sound - triggers horn audio behaviour.</summary>
        public void Horn()
        {
            // Play horn sound or trigger horn animation
            // Could play an audio clip attached to the vehicle
            Debug.Log("[VELA] Horn activated");
        }

        public void ResetVehicle()
        {
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
            _steerAngle = 0f;
            _throttle = 0f;
            _steerInput = 0f;
        }
    }
}
