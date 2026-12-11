using System;
using BushPilot.Flight;
using UnityEngine;

namespace BushPilot.Missions
{
    /// <summary>
    /// Sequential checkpoint ring trigger along a delivery flight route.
    /// Highlights in gold when it is the active target and hides once passed.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class Checkpoint : MonoBehaviour
    {
        [SerializeField] private int _orderIndex;
        [SerializeField] private Renderer[] _visualRenderers;

        private bool _isActiveTarget;
        private bool _isCompleted;
        private Action<Checkpoint> _onTriggered;

        public int OrderIndex => _orderIndex;
        public bool IsCompleted => _isCompleted;

        public void Initialize(int index, Action<Checkpoint> onTriggered)
        {
            _orderIndex = index;
            _onTriggered = onTriggered;
            if (_visualRenderers == null || _visualRenderers.Length == 0)
            {
                _visualRenderers = GetComponentsInChildren<Renderer>();
            }
        }

        public void SetCheckpointState(bool isNextTarget, bool isCompleted)
        {
            _isActiveTarget = isNextTarget;
            _isCompleted = isCompleted;

            gameObject.SetActive(!isCompleted);
            if (isCompleted || _visualRenderers == null) return;

            Color ringColor = isNextTarget
                ? new Color(1f, 0.78f, 0.1f, 1f)
                : new Color(0.2f, 0.65f, 0.95f, 0.45f);

            foreach (Renderer r in _visualRenderers)
            {
                if (r != null && r.material != null) r.material.color = ringColor;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!_isActiveTarget || _isCompleted) return;

            AircraftController aircraft = other.GetComponentInParent<AircraftController>();
            if (aircraft != null && !aircraft.IsCrashed)
            {
                _onTriggered?.Invoke(this);
            }
        }
    }
}
