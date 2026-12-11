using UnityEngine;

namespace PacificState.Vehicles
{
    /// <summary>
    /// Player character controller for on-foot movement.
    /// Uses CharacterController for simple, stable ground movement.
    /// Compatible with both keyboard/mouse and touch joystick input.
    /// </summary>
    public class PlayerController : MonoBehaviour
    {
        [Header("Movement")]
        public float walkSpeed = 3.0f;
        public float runSpeed = 6.0f;
        public float jumpHeight = 1.5f;
        public float gravityMultiplier = 2.5f;

        [Header("Ground Check")]
        public float groundCheckDistance = 0.1f;
        public LayerMask groundLayer;

        [Header("Input")]
        [Tooltip("W: Accelerate, S: Reverse, A: Left, D: Right")]
        public KeyCode moveForwardKey = KeyCode.W;
        public KeyCode moveBackKey = KeyCode.S;
        public KeyCode moveLeftKey = KeyCode.A;
        public KeyCode moveRightKey = KeyCode.D;

        [Tooltip("Jump: Space, Sprint: Left Shift, Exit Vehicle: E")]
        public KeyCode jumpKey = KeyCode.Space;
        public KeyCode sprintKey = KeyCode.LeftShift;
        public KeyCode exitVehicleKey = KeyCode.E;

        private CharacterController _cc;
        public Vector3 _moveDirection;
        private bool _isGrounded;
        private float _currentSpeed;
        private Transform _cameraTransform;
        private bool _isSprinting;
        private VehicleEnterExit _inVehicle;

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            if (_cc == null)
            {
                _cc = gameObject.AddComponent<CharacterController>();
                Debug.Log("[VELA] Added CharacterController to Player");
            }

            // Try to find main camera for camera-relative movement
            var mainCam = Camera.main;
            if (mainCam != null)
            {
                _cameraTransform = mainCam.transform;
            }
        }

        private void Update()
        {
            // Check if currently in a vehicle
            if (_inVehicle != null)
            {
                // Player input is handled by the vehicle controller when in vehicle
                return;
            }

            // Ground check
            _isGrounded = _cc.isGrounded;
            if (_isGrounded && _moveDirection.y < 0f)
            {
                _moveDirection.y = -2f; // small negative to keep grounded
            }

            // Movement input - use configured keys
            float h = 0f, v = 0f;

            // Check for configured WASD keys
            if (Input.GetKey(moveForwardKey)) v += 1f;
            if (Input.GetKey(moveBackKey)) v -= 1f;
            if (Input.GetKey(moveLeftKey)) h -= 1f;
            if (Input.GetKey(moveRightKey)) h += 1f;

            // Also allow fallback to Input axes for editor convenience
            if (v == 0f) v = Input.GetAxis("Vertical");
            if (h == 0f) h = Input.GetAxis("Horizontal");

            // Calculate move direction in camera-relative space (for 3rd person)
            Vector3 cameraForward = Vector3.Scale(_cameraTransform.forward, new Vector3(1, 0, 1)).normalized;
            Vector3 move = v * cameraForward + h * Vector3.right;
            move = Vector3.ClampMagnitude(move, 1f);

            // Apply speed (walk/run)
            _currentSpeed = Input.GetKey(sprintKey) ? runSpeed : walkSpeed;
            _moveDirection = (move * _currentSpeed) + Vector3.up * _moveDirection.y;

            // Jump
            if (_isGrounded && Input.GetKeyDown(jumpKey))
            {
                _moveDirection.y = Mathf.Sqrt(jumpHeight * 3f * Mathf.Abs(Physics.gravity.y));
            }
        }

        private void FixedUpdate()
        {
            // Apply gravity
            _moveDirection.y += Physics.gravity.y * gravityMultiplier * Time.fixedDeltaTime;

            // Move the character
            _cc.Move(_moveDirection * Time.fixedDeltaTime);
        }

        /// <summary>
        /// Set the vehicle enter/exit reference when entering/leaving a vehicle.
        /// </summary>
        /// <param>vehicle InVehicle or null to clear.</param>
        public void SetInVehicle(VehicleEnterExit vehicle)
        {
            _inVehicle = vehicle;
        }

        /// <summary>
        /// Reset movement state when leaving a vehicle.
        /// </summary>
        public void ExitVehicle()
        {
            _inVehicle = null;
            _moveDirection = Vector3.zero;
            _isGrounded = false;
        }
    }
}
