using System;
using BushPilot.Cargo;
using BushPilot.Missions;
using UnityEngine;

namespace BushPilot.Missions
{
    /// <summary>Optional mid-flight VIP integrity challenge. No changes to aircraft physics.</summary>
    [DisallowMultipleComponent]
    public sealed class FlightRandomEvents : MonoBehaviour
    {
        [Range(0f, 1f)] [SerializeField] private float chance = .5f;
        [SerializeField] private int vipReward = 120;
        [Range(50f, 100f)] [SerializeField] private float integrityThreshold = 90f;

        private MissionManager _mission;
        private bool _rolled;
        private bool _vipActive;
        private MissionState _lastState;

        public event Action<string> OnUrgentBonus;
        public bool VipChallengeActive => _vipActive;
        public int PotentialBonus => _vipActive ? vipReward : 0;

        private void Start()
        {
            _mission = FindAnyObjectByType<MissionManager>();
            _lastState = _mission != null ? _mission.CurrentState : MissionState.Ready;
        }

        private void Update()
        {
            if (_mission == null) return;
            MissionState current = _mission.CurrentState;
            if (current == MissionState.Ready && _lastState != MissionState.Ready)
            {
                _rolled = false;
                _vipActive = false;
            }
            _lastState = current;
            if (_rolled || current == MissionState.Ready || current == MissionState.Success || current == MissionState.Failed)
                return;
            if (_mission.TotalCheckpoints <= 0 || _mission.CurrentCheckpointIndex < Mathf.CeilToInt(_mission.TotalCheckpoints / 2f))
                return;
            _rolled = true;
            _vipActive = UnityEngine.Random.value < chance;
            if (_vipActive)
                OnUrgentBonus?.Invoke($"DISPATCH VIP: Land with {integrityThreshold:0}%+ cargo integrity for +${vipReward}!");
        }

        public int GetEarnedBonus(CargoBay cargo)
        {
            if (!_vipActive || cargo == null || cargo.IntegrityPercent < integrityThreshold) return 0;
            return vipReward;
        }
    }
}
