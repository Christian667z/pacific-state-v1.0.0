using UnityEngine;

namespace PacificState.Vehicles
{
    /// <summary>
    /// Rotates a door around its local Y hinge. The prepared GLBs place the
    /// door pivot on the front hinge, so no extra pivot object is required.
    /// </summary>
    public class VehicleDoor : MonoBehaviour
    {
        public float openAngle = 68f;
        public float openSpeed = 2.2f;
        public bool IsOpen { get; private set; }

        private Quaternion _closedRotation;
        private float _current;
        private float _target;

        private void Awake()
        {
            _closedRotation = transform.localRotation;
        }

        private void Update()
        {
            if (Mathf.Approximately(_current, _target))
                return;

            _current = Mathf.MoveTowards(_current, _target, openSpeed * 90f * Time.deltaTime);
            transform.localRotation = _closedRotation * Quaternion.Euler(0f, _current, 0f);
        }

        public void Toggle()
        {
            if (IsOpen)
                Close();
            else
                Open();
        }

        public void Open()
        {
            IsOpen = true;
            _target = openAngle;
        }

        public void Close()
        {
            IsOpen = false;
            _target = 0f;
        }
    }
}
