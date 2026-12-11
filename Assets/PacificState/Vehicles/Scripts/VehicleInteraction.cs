using UnityEngine;

namespace PacificState.Vehicles
{
    /// <summary>Keyboard demo controls: E toggles doors, C cycles paint presets.</summary>
    public class VehicleInteraction : MonoBehaviour
    {
        public KeyCode doorKey = KeyCode.E;
        public KeyCode paintKey = KeyCode.C;

        private VehicleDoor[] _doors;
        private VehicleCustomization _customization;
        private VehicleController _controller;

        private void Awake()
        {
            _doors = GetComponentsInChildren<VehicleDoor>(true);
            _customization = GetComponent<VehicleCustomization>();
            _controller = GetComponent<VehicleController>();
        }

        private void Update()
        {
            if (_controller != null && !_controller.IsPlayerControlled)
                return;

            if (Input.GetKeyDown(doorKey))
            {
                for (int i = 0; i < _doors.Length; i++)
                    _doors[i].Toggle();
            }

            if (Input.GetKeyDown(paintKey) && _customization != null)
                _customization.NextPaintPreset();
        }
    }
}
