using BorderCheck.Inspection;
using BorderCheck.Vehicle;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace BorderCheck.UI
{
    /// <summary>
    /// Takes the passport photo: poses the traveller's own driver model (same model and tint as in the car) in front
    /// of a plain backdrop far above the post, renders one head-and-shoulders frame into a small texture, then removes
    /// the model. One render per traveller, so it costs nothing while the papers stay open.
    /// </summary>
    public class PassportPhotoBooth : MonoBehaviour
    {
        public static PassportPhotoBooth Instance { get; private set; }

        [SerializeField] private DriverRoster roster;
        [SerializeField] private Camera photoCamera;
        [Tooltip("Where the sitter's head goes; the camera looks at it from the front.")]
        [SerializeField] private Transform headMark;
        [SerializeField] private int photoLayer = 31;

        private RenderTexture _photo;
        private string _shotOf;

        private void Awake()
        {
            Instance = this;
            if (photoCamera != null) photoCamera.enabled = false;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_photo != null) _photo.Release();
        }

        /// <summary>The photo for <paramref name="t"/>, or null when there are no driver models to pose.</summary>
        public Texture Shoot(Traveller t)
        {
            if (t == null || roster == null || !roster.HasModels || photoCamera == null || headMark == null) return null;
            if (_photo != null && _shotOf == t.passportName) return _photo;

            var (model, tint) = roster.Pick(t);
            if (model == null) return null;
            if (_photo == null)
            {
                _photo = new RenderTexture(256, 320, 16, RenderTextureFormat.ARGB32) { name = "PassportPhoto" };
                _photo.Create();
            }

            var sitter = Instantiate(model);
            SetLayer(sitter.transform, photoLayer);
            DriverRoster.ApplyTint(sitter, tint);
            var animator = sitter.GetComponent<Animator>();
            if (animator == null) animator = sitter.AddComponent<Animator>();
            animator.runtimeAnimatorController = roster.seated;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            // Face the camera: the model's forward points back at the lens.
            var facing = Quaternion.LookRotation(photoCamera.transform.position - headMark.position, Vector3.up);
            facing = Quaternion.Euler(0f, facing.eulerAngles.y, 0f);
            sitter.transform.SetPositionAndRotation(headMark.position, facing);
            // Evaluate the seated clip directly: a model created this frame has not been animated yet.
            var clips = roster.seated != null ? roster.seated.animationClips : null;
            PlayableGraph graph = default;
            if (clips != null && clips.Length > 0 && animator.isHuman)
            {
                var playable = AnimationPlayableUtilities.PlayClip(animator, clips[0], out graph);
                playable.SetTime(clips[0].length * 0.5f);
                graph.Evaluate();
                var bone = animator.GetBoneTransform(HumanBodyBones.Head);
                if (bone != null) sitter.transform.position += headMark.position - bone.position;
            }

            photoCamera.targetTexture = _photo;
            photoCamera.Render();
            photoCamera.targetTexture = null;
            if (graph.IsValid()) graph.Destroy();
            Destroy(sitter);
            _shotOf = t.passportName;
            return _photo;
        }

        private static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++) SetLayer(t.GetChild(i), layer);
        }
    }
}
