using BorderCheck.Inspection;
using UnityEngine;

namespace BorderCheck.Vehicle
{
    /// <summary>
    /// The person behind the wheel. Cars further back in the queue show only the cheap built-in silhouette; once a car
    /// moves up to the entry barrier (<see cref="Feature"/>) the realistic driver model takes its place for good,
    /// seated by the head so any model height fits the window, and turns its head toward the officer once the window
    /// is down. Only the car at the barrier, the one being inspected, the pit car and a car leaving carry a full
    /// driver, so few are animated at a time on 2 GB phones, and the swap happens far from the officer.
    /// </summary>
    public class DriverSeat : MonoBehaviour
    {
        [SerializeField] private GameObject silhouette;
        [Tooltip("Where the driver's head should be, in the car's space (centre of the window opening).")]
        [SerializeField] private Vector3 headLocal;
        [SerializeField] private DriverWindowGlass window;

        /// <summary>Beyond this the head no longer follows the officer.</summary>
        private const float LookDistance = 4.5f;

        private DriverRoster _roster;
        private Traveller _traveller;
        private GameObject _driver;
        private Animator _animator;
        private DriverLook _look;
        private bool _featured, _shown;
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

        /// <summary>Swaps the silhouette for the realistic driver from now on (the car has reached the barrier).</summary>
        public void Feature() => _featured = true;

        /// <summary>Empties the seat for good: the car is parked and its driver has been taken away.</summary>
        public void Vacate()
        {
            if (_driver != null) Destroy(_driver);
            _driver = null;
            _look = null;
            _animator = null;
            if (silhouette != null) silhouette.SetActive(false);
            _roster = null;
            enabled = false;
        }

        private void Update()
        {
            if (_roster == null || _traveller == null || !_roster.HasModels) return;
            if (_featured && !_shown) Show();
            if (_look != null)
            {
                var cam = Camera.main;
                if (cam == null) return;
                float distance = Vector3.Distance(cam.transform.position, transform.TransformPoint(headLocal));
                bool talking = distance < LookDistance && (window == null || window.IsDown);
                _look.Target = talking ? cam.transform.position : (Vector3?)null;
            }
        }

        private void Show()
        {
            _shown = true;
            Spawn();
            if (silhouette != null) silhouette.SetActive(_driver == null);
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
            // Always animate: the driver is spawned at the barrier, often out of view. With CullCompletely a model that
            // has never been visible is never posed, so its skinned bounds stay invalid and it is never drawn, even up
            // close. Only the few featured cars carry a full driver, so keeping them animated is cheap.
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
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
