using UnityEngine;

namespace PacificState.Vehicles
{
    /// <summary>
    /// Handles entering and exiting vehicles.
    /// When player approaches a vehicle door and presses the action key,
    /// the player is positioned inside the vehicle and vehicle controls take over.
    /// When the player exits, they are placed beside the open door.
    /// </summary>
    public class VehicleEnterExit : MonoBehaviour
    {
        // Tags and keys - no serialized fields needed
        public string exitTag = "Player"; // Tag for the player object
        public float exitDistance = 3f; // Distance from door to detect player
        public KeyCode exitKey = KeyCode.E; // Key to exit/enter vehicle

        // Entry transform names - no serialized fields needed
        public string driverDoorName = "Door_FL"; // Door where player enters (for left-hand drive)
        public string passengerDoorName = "Door_FR"; // Alternative door

        // Camera settings - no serialized fields needed
        public string chaseCameraName = "VehicleChaseCamera"; // Camera to enable/disable
        public Vector3 enterCameraOffset = new Vector3(0f, 2.6f, 7.6f);
        public Vector3 exitCameraOffset = new Vector3(0f, 2.6f, 7.6f);

        // Internal references - completely auto-initialized
        private GameObject _player;
        private Transform _closestDoor;
        private Transform _vehicleRoot;
        private PlayerController _playerController;
        private VehicleController _vehicleController;
        private bool _isInVehicle = false;
        private Camera _mainCamera;
        private VehicleChaseCamera _chaseCam;
        private GameObject _cameraObject;

        private void Start()
        {
            // Initialize player completely auto-magically
            _player = GameObject.FindGameObjectWithTag(exitTag);
            
            // If player not found in scene, create one automatically
            if (_player == null)
            {
                _player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                _player.name = "Player";
                _player.tag = exitTag;
                _player.transform.localScale = new Vector3(1f, 2f, 0.5f);
                var cc = _player.AddComponent<CharacterController>();
                var pc = _player.AddComponent<PlayerController>();
                pc.SetInVehicle(null); // Initialize
                Debug.Log("[VELA] Auto-created Player capsule");
            }

            // Ensure PlayerController component exists
            _playerController = _player.GetComponent<PlayerController>();
            if (_playerController == null)
                _playerController = _player.AddComponent<PlayerController>();

            Debug.Log("[VELA] VehicleEnterExit initialized for: " + (_player ? _player.name : "null"));
        }

        private void Update()
        {
            // Check for nearest door and update references
            FindNearestDoor();

            // Handle exit from vehicle
            if (_isInVehicle && Input.GetKeyDown(exitKey))
            {
                ExitVehicle();
            }

            // Handle entering vehicle
            if (!_isInVehicle && _closestDoor != null && _vehicleController != null && Input.GetKeyDown(exitKey))
            {
                EnterVehicle();
            }
        }

        private void FindNearestDoor()
        {
            // Find all door transforms in the vehicle hierarchy
            var doors = _player.transform.root.GetComponentsInChildren<Transform>(true);
            Transform nearestDoor = null;
            float minDistance = exitDistance;

            foreach (var d in doors)
            {
                if (d.name.StartsWith("Door_"))
                {
                    float dist = Vector3.Distance(_player.transform.position, d.position);
                    if (minDistance >= dist)
                    {
                        minDistance = dist;
                        nearestDoor = d;
                    }
                }
            }

            _closestDoor = nearestDoor;

            if (nearestDoor != null)
            {
                _vehicleRoot = nearestDoor.root;
                _vehicleController = _vehicleRoot.GetComponentInChildren<VehicleController>();
            }
            else
            {
                _vehicleController = null;
            }
        }

        /// <summary>
        /// Enter the vehicle from the current door position.
        /// </summary>
        public void EnterVehicle()
        {
            if (_isInVehicle || _closestDoor == null || _vehicleController == null)
                return;

            // Position player at driver seat position
            var doorTrans = _closestDoor;
            var root = doorTrans.root;

            // Calculate seat position: at door hinge, but moved forward into the vehicle
            Vector3 seatPosition = doorTrans.position;
            // Move forward along vehicle's forward direction (into the car)
            var vehicleForward = root.forward;
            seatPosition += vehicleForward * 1.5f; // 1.5m forward from door
            // Raise to door hinge height + slight offset
            seatPosition.y = doorTrans.position.y + 0.5f;

            _player.transform.position = seatPosition;
            _player.transform.rotation = root.rotation;

            // Enable the vehicle controller and disable player control
            _vehicleController.playerControlled = true;
            _isInVehicle = true;

            // Enable chase camera
            _cameraObject = GameObject.Find(chaseCameraName);
            if (_cameraObject != null)
            {
                _chaseCam = _cameraObject.GetComponent<VehicleChaseCamera>();
                if (_chaseCam != null)
                {
                    _chaseCam.target = _player.transform;
                }
            }

            Debug.Log("[VELA] Player entered vehicle " + root.name);
        }

        /// <summary>
        /// Exit the vehicle and place player beside the door.
        /// </summary>
        public void ExitVehicle()
        {
            if (!_isInVehicle)
                return;

            // Find the door we entered through (or find any open door)
            var doorTrans = _closestDoor;
            if (doorTrans == null)
            {
                // Try to find closest door
                var rootTransform = _player.transform.root;
                var doors = rootTransform.GetComponentsInChildren<Transform>(true);
                foreach (var d in doors)
                {
                    if (d.name.StartsWith("Door_"))
                    {
                        doorTrans = d;
                        break;
                    }
                }
            }

            if (doorTrans == null) { _isInVehicle = false; return; }

            // Position player beside the open door
            _isInVehicle = false;

            // Re-enable player controller
            _playerController.enabled = true;

            // Place player at exit position: door position + outward direction * distance
            Vector3 exitPos = doorTrans.position;
            // Determine outward direction (away from vehicle center)
            var vehicleRoot = doorTrans.root;
            var toPlayer = _player.transform.position - vehicleRoot.position;
            var outward = Vector3.Cross(Vector3.up, toPlayer).normalized * exitDistance;
            exitPos += outward;

            // Also raise player to ground level (door bottom)
            exitPos.y = doorTrans.position.y - 1.0f; // 1m below door hinge = ground approx

            _player.transform.position = exitPos;
            _player.transform.rotation = Quaternion.identity;

            // Reset vehicle control
            if (_vehicleController != null)
            {
                _vehicleController.playerControlled = false;
                _vehicleController.ResetVehicle();
            }

            // Reset chase camera target
            _cameraObject = GameObject.Find(chaseCameraName);
            if (_cameraObject != null)
            {
                _chaseCam = _cameraObject.GetComponent<VehicleChaseCamera>();
                if (_chaseCam != null)
                {
                    _chaseCam.target = null; // Will target player in world space
                }
            }

            Debug.Log("[VELA] Player exited vehicle");
        }

        /// <summary>
        /// Called by the vehicle door toggle to handle player sync.
        /// </summary>
        public void OnDoorToggled(bool isOpening)
        {
            if (_isInVehicle && isOpening)
            {
                // If door is opening while player is inside,
                // slowly exit or just notify
                Debug.Log("[VELA] Door opening while player inside vehicle");
            }
        }
    }
}