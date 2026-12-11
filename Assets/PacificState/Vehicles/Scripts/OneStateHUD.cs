using UnityEngine;
using UnityEngine.UI;
using System.Collections;

namespace PacificState.Vehicles
{
    /// <summary>
    /// One State style HUD with virtual joysticks and action buttons.
    /// Designed for mobile touch but works with mouse in Game View.
    /// Two joysticks: left for movement/drive, right for camera control.
    /// Action buttons on the right: Jump/Sprint, Enter/Exit, Horn/Lights/Repair/Reset.
    /// </summary>
    public class OneStateHUD : MonoBehaviour
    {
        [Header("Joystick Layout")]
        public float joystickRadius = 80f;
        public float deadZone = 15f;
        public bool useMouseForPC = true; // When false, only touch input

        // Simple joystick struct to avoid needing external packages
        [System.Serializable]
        public struct Joystick
        {
            public Vector2 Direction { get; set; }
            public float Radius { get; set; }
            public bool UseAxis { get; set; }
        }

        [Header("Left Joystick - Movement")]
        public Joystick leftJoystick; // Reference to joystick UI element (direction only)
        public KeyCode moveForwardKey = KeyCode.W;
        public KeyCode moveBackKey = KeyCode.S;
        public KeyCode moveLeftKey = KeyCode.A;
        public KeyCode moveRightKey = KeyCode.D;

        [Header("Right Joystick - Camera")]
        public Joystick rightJoystick; // Reference to joystick UI element (direction only)

        [Header("Action Buttons")]
        public Button jumpButton;
        public Button sprintButton;
        public Button exitVehicleButton;
        public Button hornButton;
        public Button lightsButton;
        public Button repairButton;
        public Button resetVehicleButton;

        [Header("Vehicle Reference")]
        public VehicleController targetVehicle;
        public PlayerController playerController;

        // Cached reference to the chase camera
        private VehicleChaseCamera _chaseCam;

        // Input state
        private Vector2 _leftStickInput = Vector2.zero;
        private Vector2 _rightStickInput = Vector2.zero;
        private bool _jumpPressed = false;
        private bool _sprintPressed = false;
        private bool _exitPressed = false;
        private bool _hornPressed = false;
        private bool _lightsPressed = false;
        private bool _repairPressed = false;
        private bool _resetPressed = false;

        // Vehicle state
        private bool _isInVehicle = false;

        // UI reference paths (set in inspector or automatically found)
        private RectTransform _canvasRect;

        private void Awake()
        {
            // Find canvas
            var canvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
            if (canvas != null)
                _canvasRect = canvas.transform as RectTransform;

            // Try to find joysticks and buttons in the canvas
            if (_canvasRect != null)
            {
                FindHUDElements();
            }

            // Subscribe to button events
            SetupButtonListeners();

            // Find chase camera
            var camObj = GameObject.Find("VehicleChaseCamera");
            if (camObj != null)
            {
                _chaseCam = camObj.GetComponent<VehicleChaseCamera>();
            }
        }

        private void FindHUDElements()
        {
            // Search for joystick and button UI elements in the canvas
            if (_canvasRect == null) return;

            // Try to find left joystick
            var leftObj = GameObject.Find("/Canvas/LeftJoystick");
            if (leftObj == null)
                leftObj = GameObject.FindGameObjectWithTag("LeftJoystick");

            var rightObj = GameObject.Find("/Canvas/RightJoystick");
            if (rightObj == null)
                rightObj = GameObject.FindGameObjectWithTag("RightJoystick");

            // Try to find buttons
            var jumpBtn = GameObject.Find("/Canvas/JumpButton");
            if (jumpBtn == null) jumpBtn = GameObject.FindGameObjectWithTag("JumpButton");

            var sprintBtn = GameObject.Find("/Canvas/SprintButton");
            if (sprintBtn == null) sprintBtn = GameObject.FindGameObjectWithTag("SprintButton");

            var exitBtn = GameObject.Find("/Canvas/ExitVehicleButton");
            if (exitBtn == null) exitBtn = GameObject.FindGameObjectWithTag("ExitVehicleButton");

            var hornBtn = GameObject.Find("/Canvas/HornButton");
            if (hornBtn == null) hornBtn = GameObject.FindGameObjectWithTag("HornButton");

            var lightsBtn = GameObject.Find("/Canvas/LightsButton");
            if (lightsBtn == null) lightsBtn = GameObject.FindGameObjectWithTag("LightsButton");

            var repairBtn = GameObject.Find("/Canvas/RepairButton");
            if (repairBtn == null) repairBtn = GameObject.FindGameObjectWithTag("RepairButton");

            var resetBtn = GameObject.Find("/Canvas/ResetVehicleButton");
            if (resetBtn == null) resetBtn = GameObject.FindGameObjectWithTag("ResetVehicleButton");

            // Assign found references
            if (leftObj != null) leftJoystick.Direction = Vector2.zero;
            if (rightObj != null) rightJoystick.Direction = Vector2.zero;
        }

        private void SetupButtonListeners()
        {
            // Button listeners - add listeners if buttons exist
            if (jumpButton != null)
                jumpButton.onClick.AddListener(OnJumpPressed);

            if (sprintButton != null)
                sprintButton.onClick.AddListener(OnSprintPressed);

            if (exitVehicleButton != null)
                exitVehicleButton.onClick.AddListener(OnExitVehicle);

            if (hornButton != null)
                hornButton.onClick.AddListener(OnHornPressed);

            if (lightsButton != null)
                lightsButton.onClick.AddListener(OnLightsPressed);

            if (repairButton != null)
                repairButton.onClick.AddListener(OnRepairPressed);

            if (resetVehicleButton != null)
                resetVehicleButton.onClick.AddListener(OnResetVehiclePressed);
        }

        private void Update()
        {
            // Handle input every frame
            HandleInput();

            // Update joystick visuals if using UI joysticks
            UpdateJoystickVisuals();
        }

        private void HandleInput()
        {
            // Reset input state each frame
            _leftStickInput = Vector2.zero;
            _rightStickInput = Vector2.zero;
            _jumpPressed = false;
            _sprintPressed = false;
            _exitPressed = false;
            _hornPressed = false;
            _lightsPressed = false;
            _repairPressed = false;
            _resetPressed = false;

            // Left joystick / movement input
            // Priority: UI joystick first, then keyboard/mouse fallback
            if (leftJoystick.Direction.sqrMagnitude > 0.01f)
            {
                // Get UI joystick input (usually returns normalized vector)
                _leftStickInput = leftJoystick.Direction;
                // Apply dead zone
                if (_leftStickInput.sqrMagnitude < (deadZone / 100f)) // assuming 0-1 range
                    _leftStickInput = Vector2.zero;
            }
            else
            {
                // Keyboard / mouse fallback for PC
                float h = 0f, v = 0f;

                // Simple keyboard input
                if (useMouseForPC)
                {
                    h = Input.GetAxis("Horizontal");
                    v = Input.GetAxis("Vertical");
                }
                else
                {
                    // Touch/keys
                    if (Input.GetKey(moveForwardKey)) v += 1f;
                    if (Input.GetKey(moveBackKey)) v -= 1f;
                    if (Input.GetKey(moveLeftKey)) h -= 1f;
                    if (Input.GetKey(moveRightKey)) h += 1f;
                }

                // Normalize
                if (h != 0f || v != 0f)
                    _leftStickInput = new Vector2(h, v).normalized;

                // Dead zone
                if (_leftStickInput.sqrMagnitude < 0.01f)
                    _leftStickInput = Vector2.zero;
            }

            // Right joystick / camera control
            if (rightJoystick.Direction.sqrMagnitude > 0.01f)
            {
                _rightStickInput = rightJoystick.Direction;
            }
            else
            {
                // Mouse delta for camera control (PC only)
                if (useMouseForPC)
                {
                    _rightStickInput = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
                }
            }

            // Clamp right stick input for camera sensitivity
            _rightStickInput = Vector2.ClampMagnitude(_rightStickInput, 1f);

            // Action buttons
            if (Input.GetKeyDown(KeyCode.Space)) _jumpPressed = true;
            if (Input.GetKeyDown(KeyCode.LeftShift)) _sprintPressed = true;
            if (Input.GetKeyDown(KeyCode.E)) _exitPressed = true;
            if (Input.GetKeyDown(KeyCode.J)) _hornPressed = true; // Horn
            if (Input.GetKeyDown(KeyCode.L)) _lightsPressed = true; // Lights
            if (Input.GetKeyDown(KeyCode.R)) _repairPressed = true; // Repair
            if (Input.GetKeyDown(KeyCode.Backspace)) _resetPressed = true; // Reset vehicle

            // Process inputs
            ProcessLeftInput();
            ProcessRightInput();
            ProcessActions();
        }

        private void ProcessLeftInput()
        {
            if (_isInVehicle && targetVehicle != null)
            {
                // When in vehicle, left stick controls vehicle movement
                float throttle = _leftStickInput.y; // Forward/backward
                float steer = _leftStickInput.x;   // Left/right

                // Apply to vehicle controller
                targetVehicle.SetInput(throttle, steer, Input.GetKey(KeyCode.Space));

                // Also handle sprint (shift) to affect speed
                if (_sprintPressed)
                {
                    // Could increase motor torque temporarily
                    _sprintPressed = false; // Consume input
                }
            }
            else
            {
                // When on foot, move character
                if (playerController != null)
                {
                    // The PlayerController handles movement in its own Update
                    // via CharacterController.SimpleMove or similar
                }
            }
        }

        private void ProcessRightInput()
        {
            // Camera control via right stick
            if (_isInVehicle && targetVehicle != null && _chaseCam != null)
            {
                // In vehicle: adjust chase camera position/rotation slightly
                // _chaseCam.offset += new Vector3(_rightStickInput.x, _rightStickInput.y, 0) * 0.1f;
            }
            else
            {
                // On foot: enable free look with right stick if chase cam exists
                if (_chaseCam != null)
                {
                    // Simple free look input
                    _chaseCam.enabled = true;
                }
            }
        }

        private void ProcessActions()
        {
            // Jump
            if (_jumpPressed)
            {
                if (_isInVehicle && targetVehicle != null)
                {
                    // In vehicle: could honk or just ignore
                }
                else
                {
                    // On foot: jump via space key (PlayerController handles this)
                    if (playerController != null)
                    {
                        // Signal jump - PlayerController reads Input.GetKeyDown(KeyCode.Space) in Update
                    }
                }
                _jumpPressed = false;
            }

            // Sprint
            if (_sprintPressed)
            {
                // Toggle sprint state
                _sprintPressed = false;
            }

            // Exit vehicle
            if (_exitPressed)
            {
                if (_isInVehicle && targetVehicle != null && playerController != null)
                {
                    playerController.ExitVehicle();
                    _isInVehicle = false;
                    targetVehicle = null;
                }
                else if (!_isInVehicle && playerController != null)
                {
                    // Try to enter vehicle - check if near one
                    // This would be better handled by VehicleEnterExit trigger
                }
                _exitPressed = false;
            }

            // Horn
            if (_hornPressed)
            {
                if (_isInVehicle && targetVehicle != null)
                {
                    // Call horn method on vehicle
                    if (targetVehicle != null)
                    {
                        targetVehicle.Horn();
                    }
                    _hornPressed = false;
                }
                else
                {
                    // On foot: honk horn (if in range of vehicle)
                    // Could raycast to find nearest vehicle
                    _hornPressed = false;
                }
            }

            // Lights
            if (_lightsPressed)
            {
                if (_isInVehicle && targetVehicle != null)
                {
                    // Toggle headlights - could add a method to VehicleCustomization
                    _lightsPressed = false;
                }
                else
                {
                    // On foot: no action needed
                    _lightsPressed = false;
                }
            }

            // Repair
            if (_repairPressed)
            {
                if (_isInVehicle && targetVehicle != null)
                {
                    // Reset vehicle position/velocity
                    targetVehicle.ResetVehicle();
                    _repairPressed = false;
                }
                else if (!_isInVehicle && playerController != null)
                {
                    // Find nearest vehicle and reset - raycast approach
                    _repairPressed = false;
                }
                _repairPressed = false;
            }

            // Reset vehicle
            if (_resetPressed)
            {
                if (_isInVehicle && targetVehicle != null)
                {
                    targetVehicle.ResetVehicle();
                    Debug.Log("[HUD] Vehicle reset");
                    _resetPressed = false;
                }
                else if (!_isInVehicle && playerController != null)
                {
                    // Find nearest vehicle and reset
                    _resetPressed = false;
                }
                _resetPressed = false;
            }
        }

        private void UpdateJoystickVisuals()
        {
            // Update joystick UI positions based on input direction
            // This is handled by the joystick UI components themselves
        }

        // Button press handlers
        private void OnJumpPressed()
        {
            // Jump handled via space key in PlayerController
        }

        private void OnSprintPressed()
        {
            // Sprint toggled
        }

        private void OnExitVehicle()
        {
            if (playerController != null)
            {
                playerController.ExitVehicle();
            }
        }

        private void OnHornPressed()
        {
            if (targetVehicle != null)
            {
                targetVehicle.Horn();
            }
        }

        private void OnLightsPressed()
        {
            // Light toggle - could be implemented in VehicleCustomization
        }

        private void OnRepairPressed()
        {
            if (targetVehicle != null)
            {
                targetVehicle.ResetVehicle();
            }
        }

        private void OnResetVehiclePressed()
        {
            if (targetVehicle != null)
            {
                targetVehicle.ResetVehicle();
                Debug.Log("[HUD] Vehicle reset");
            }
        }

        // Public methods for external use

        /// <summary>
        /// Set the vehicle the player is currently in.
        /// </summary>
        public void SetInVehicle(bool inVehicle, VehicleController vehicle = null)
        {
            _isInVehicle = inVehicle;
            targetVehicle = vehicle;

            if (inVehicle && vehicle != null)
            {
                // Player is now in vehicle - disable player control
                // The vehicle controller handles its own input
                if (playerController != null)
                    playerController.enabled = false;
            }
            else
            {
                // Player exited vehicle - restore player control
                if (playerController != null)
                    playerController.enabled = true;
            }
        }

        /// <summary>
        /// Update the vehicle reference when player enters/exits.
        /// </summary>
        public void UpdateVehicleReference(VehicleController vehicle)
        {
            targetVehicle = vehicle;
            if (vehicle != null)
            {
                // Vehicle entered - disable player controller temporarily
                if (playerController != null)
                    playerController.enabled = false;
            }
            else
            {
                // Exited - re-enable player controller
                if (playerController != null)
                    playerController.enabled = true;
            }
        }
    }
}