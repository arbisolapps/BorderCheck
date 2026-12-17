using System;
using System.Collections.Generic;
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

        [Header("Bay contents")]
        [Tooltip("Things that sit in the bay (spare wheel, jack, rag). Hidden while the lid is shut, so nothing can show through it.")]
        [SerializeField] private GameObject[] fittings;

        public bool IsOpen { get; private set; }
        public bool HasContraband { get; private set; }
        public event Action<ContrabandStash> OnStashOpened;

        private Quaternion _closedRot;
        private Quaternion _openRot;
        private readonly List<GameObject> _contents = new List<GameObject>();

        /// <summary>An open load area with nothing to lift: what is in it always shows.</summary>
        public bool Lidless => openLocalEulerOffset == Vector3.zero;

        private void Awake()
        {
            if (pivotTransform == null) pivotTransform = transform;
            _closedRot = pivotTransform.localRotation;
            _openRot = _closedRot * Quaternion.Euler(openLocalEulerOffset);
            if (fittings != null)
                foreach (var f in fittings) Hold(f);
        }

        /// <summary>
        /// Keeps <paramref name="item"/> in this bay: hidden while the lid is shut and shown from the moment it starts
        /// to open.
        /// </summary>
        public void Hold(GameObject item)
        {
            if (item == null) return;
            _contents.Add(item);
            item.SetActive(IsOpen || Lidless);
        }

        private void ShowContents(bool show)
        {
            for (int i = _contents.Count - 1; i >= 0; i--)
            {
                if (_contents[i] == null) _contents.RemoveAt(i);
                else if (_contents[i].activeSelf != show) _contents[i].SetActive(show);
            }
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
            if (IsOpen)
            {
                ShowContents(true);
                OnStashOpened?.Invoke(this);
            }
        }

        private void Update()
        {
            Quaternion target = IsOpen ? _openRot : _closedRot;
            pivotTransform.localRotation = Quaternion.Slerp(pivotTransform.localRotation, target, openSpeed * Time.deltaTime);
            // Hidden again only once the lid is all but shut.
            if (!IsOpen && !Lidless && Quaternion.Angle(pivotTransform.localRotation, _closedRot) < 2f) ShowContents(false);
        }
    }
}
