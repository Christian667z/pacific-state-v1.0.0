using UnityEngine;

namespace PacificState.Vehicles
{
    /// <summary>
    /// Free camera controller for viewing vehicles from any angle.
    /// Can be toggled on/off via keyboard shortcut.
    /// Works in both Editor and Play Mode.
    /// </summary>
    public class FreeCameraController : MonoBehaviour
    {
        [Header("Camera Settings")]
        [Tooltip("Sensitivity for mouse look. Lower = less sensitive. Range: 10-50.")]
        public float lookSpeed = 20f;
        [Tooltip("Sensitivity for WASD movement. Lower = slower movement.")]
        public float moveSpeed = 5f;
        [Tooltip("Clamp pitch to prevent flipping upside down.")]
        public float minPitch = -80f;
        public float maxPitch = 80f;

        [Header("Toggle")]
        public KeyCode toggleKey = KeyCode.F; // Press F to toggle free camera
        public bool startDisabled = true; // Start in follow mode

        private bool _isFree = false;
        private float _yaw = 0f;
        private float _pitch = 0f;
        private Transform _playerTransform;
        private Vector3 _offset = new Vector3(0f, 5f, -10f);

        private void Start()
        {
            if (startDisabled)
            {
                _isFree = false;
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
            }
            else
            {
                _isFree = true;
                Cursor.visible = false;
                Cursor.lockState = CursorLockMode.Locked;
            }

            // Try to find player
            var playerGo = GameObject.FindGameObjectWithTag("Player");
            if (playerGo != null)
            {
                _playerTransform = playerGo.transform;
                _offset = transform.position - _playerTransform.position;
            }
        }

        private void Update()
        {
            // Toggle free camera
            if (Input.GetKeyDown(toggleKey))
            {
                _isFree = !_isFree;
                Cursor.visible = _isFree;
                Cursor.lockState = _isFree ? CursorLockMode.Locked : CursorLockMode.None;
            }

            if (_isFree)
            {
                // Free camera movement - simple and stable
                float h = Input.GetAxis("Mouse X") * lookSpeed * Time.deltaTime;
                float v = Input.GetAxis("Mouse Y") * lookSpeed * Time.deltaTime;

                // Apply rotation with clamping
                _pitch -= v;
                _pitch = Mathf.Clamp(_pitch, minPitch, maxPitch);
                _yaw += h;

                // Calculate rotation
                Quaternion rotation = Quaternion.Euler(_pitch, _yaw, 0f);
                
                // Move with WASD
                float moveX = Input.GetAxis("Horizontal") * moveSpeed * Time.deltaTime;
                float moveZ = Input.GetAxis("Vertical") * moveSpeed * Time.deltaTime;
                Vector3 move = new Vector3(moveX, 0, moveZ);
                move = rotation * move;

                transform.position += move;
                transform.rotation = rotation;

                // Look at player when not moving
                if (_playerTransform != null && move.sqrMagnitude < 0.01f)
                {
                    transform.LookAt(_playerTransform);
                }
            }
            else
            {
                // Follow player in normal mode
                if (_playerTransform != null)
                {
                    // Simple follow with offset
                    transform.position = _playerTransform.position + _offset;
                    
                    // Smoothly rotate to look at player
                    transform.LookAt(_playerTransform.position + Vector3.up * 2f);
                }
            }
        }
    }
}