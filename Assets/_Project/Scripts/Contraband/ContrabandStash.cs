using System;
using UnityEngine;

namespace BorderCheck.Contraband
{
    /// <summary>
    /// Attach to an openable car part (Hood, Trunk, CargoBox) with a Collider.
    /// Smoothly swings open when tapped and reveals hidden UV markings / contraband inside.
    /// </summary>
    public class ContrabandStash : MonoBehaviour
    {
        [Header("Stash Identity")]
        public string stashId = "Trunk";

        [Header("Open Animation")]
        [SerializeField] private Transform pivotTransform;
        [SerializeField] private Vector3 openLocalEulerOffset = new Vector3(-65f, 0f, 0f);
        [SerializeField] private float openSpeed = 6f;

        [Header("Visuals")]
        [SerializeField] private GameObject uvMarkObject;
        [SerializeField] private GameObject contrabandVisual;

        public bool IsOpen { get; private set; }
        public bool HasContraband { get; private set; }
        public event Action<ContrabandStash> OnStashOpened;

        private Quaternion _closedRot;
        private Quaternion _openRot;

        private void Awake()
        {
            if (pivotTransform == null) pivotTransform = transform;
            _closedRot = pivotTransform.localRotation;
            _openRot = _closedRot * Quaternion.Euler(openLocalEulerOffset);
        }

        public void Configure(bool hasContraband)
        {
            HasContraband = hasContraband;
            IsOpen = false;
            pivotTransform.localRotation = _closedRot;
            if (contrabandVisual != null) contrabandVisual.SetActive(hasContraband);
            if (uvMarkObject != null) uvMarkObject.SetActive(false);
        }

        public void SetUvLightActive(bool uvOn)
        {
            if (uvMarkObject != null)
            {
                uvMarkObject.SetActive(uvOn && HasContraband);
            }
        }

        public void ToggleOpen()
        {
            IsOpen = !IsOpen;
            if (IsOpen) OnStashOpened?.Invoke(this);
        }

        private void Update()
        {
            Quaternion target = IsOpen ? _openRot : _closedRot;
            pivotTransform.localRotation = Quaternion.Slerp(pivotTransform.localRotation, target, openSpeed * Time.deltaTime);
        }
    }
}
