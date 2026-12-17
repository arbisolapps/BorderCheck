using BorderCheck.Inspection;
using UnityEngine;

namespace BorderCheck.Vehicle
{
    /// <summary>
    /// The person behind the wheel. A queued car shows only the cheap built-in silhouette; when the officer comes
    /// close (booth window, pit, bonnet) the realistic driver model takes its place, seated by the head so any model
    /// height fits the window, and turns its head toward the officer once the window is down. Leaving again swaps the
    /// silhouette back, so at most one or two full drivers are animated at a time on 2 GB phones.
    /// </summary>
    public class DriverSeat : MonoBehaviour
    {
        [SerializeField] private GameObject silhouette;
        [Tooltip("Where the driver's head should be, in the car's space (centre of the window opening).")]
        [SerializeField] private Vector3 headLocal;
        [SerializeField] private DriverWindowGlass window;

        /// <summary>The full driver shows inside this distance from the camera, the silhouette beyond it.</summary>
        private const float NearDistance = 7.5f;
        private const float FarDistance = 9f;
        /// <summary>Beyond this the head no longer follows the officer.</summary>
        private const float LookDistance = 4.5f;

        private DriverRoster _roster;
        private Traveller _traveller;
        private GameObject _driver;
        private Animator _animator;
        private DriverLook _look;
        private bool _near;
        /// <summary>Frames left to re-check the head height once the seated pose is really playing.</summary>
        private int _settle;

        /// <summary>Editor setup, from the vehicle prefab builder.</summary>
        public void Configure(GameObject cheapSilhouette, Vector3 headInCar, DriverWindowGlass driverWindow)
        {
            silhouette = cheapSilhouette;
            headLocal = headInCar;
            window = driverWindow;
        }

        /// <summary>Gives this car its driver. Without models the silhouette simply stays.</summary>
        public void Seat(DriverRoster roster, Traveller traveller)
        {
            _roster = roster;
            _traveller = traveller;
        }

        private void Update()
        {
            if (_roster == null || _traveller == null || !_roster.HasModels) return;
            var cam = Camera.main;
            if (cam == null) return;
            float distance = Vector3.Distance(cam.transform.position, transform.TransformPoint(headLocal));
            bool near = _near ? distance < FarDistance : distance < NearDistance;
            if (near != _near) Show(near);
            if (_look != null)
            {
                bool talking = distance < LookDistance && (window == null || window.IsDown);
                _look.Target = talking ? cam.transform.position : (Vector3?)null;
            }
        }

        private void Show(bool full)
        {
            _near = full;
            if (full && _driver == null) Spawn();
            if (_driver != null) _driver.SetActive(full);
            if (silhouette != null) silhouette.SetActive(!full || _driver == null);
        }

        private void Spawn()
        {
            var (model, tint) = _roster.Pick(_traveller);
            if (model == null) return;
            _driver = Instantiate(model, transform);
            _driver.name = "Driver";
            DriverRoster.ApplyTint(_driver, tint);
            foreach (var r in _driver.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            _animator = _driver.GetComponent<Animator>();
            if (_animator == null) _animator = _driver.AddComponent<Animator>();
            _animator.runtimeAnimatorController = _roster.seated;
            _animator.applyRootMotion = false;
            _animator.cullingMode = AnimatorCullingMode.CullCompletely;
            _look = _driver.AddComponent<DriverLook>();
            Place(_driver.transform, _animator, transform.TransformPoint(headLocal), transform.rotation);
            _settle = 2;
        }

        private void LateUpdate()
        {
            // The first animated frames can differ from the pose sampled at spawn; nudge the head back onto its mark.
            if (_settle <= 0 || _driver == null || !_driver.activeSelf || _animator == null || !_animator.isHuman) return;
            _settle--;
            var bone = _animator.GetBoneTransform(HumanBodyBones.Head);
            if (bone != null) _driver.transform.position += transform.TransformPoint(headLocal) - bone.position;
        }

        /// <summary>
        /// Puts a seated model so its head bone lands on <paramref name="head"/>, facing along
        /// <paramref name="facing"/>. Samples the pose first, so the seated (not T-pose) head height is used.
        /// </summary>
        public static void Place(Transform model, Animator animator, Vector3 head, Quaternion facing)
        {
            model.rotation = facing;
            model.position = head;
            if (animator == null || !animator.isHuman) return;
            animator.Update(0f);
            var bone = animator.GetBoneTransform(HumanBodyBones.Head);
            if (bone == null) return;
            model.position += head - bone.position;
        }
    }
}
