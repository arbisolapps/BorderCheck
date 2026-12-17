using TMPro;
using UnityEngine;

namespace BorderCheck.Vehicle
{
    /// <summary>
    /// Writes a registration on every number plate the car model has, front and back: a pale backing card with crisp
    /// text over the model's own plate, so no baked-in model plate text stays visible. A car with no modelled rear
    /// plate also gets one low on the tail, where the player is told to check it.
    /// </summary>
    public static class VehiclePlate
    {
        private const string PlateObjectName = "PlateText";

        public static void Apply(Transform car, string text, TMP_FontAsset font, Material backing)
        {
            foreach (var old in car.GetComponentsInChildren<Transform>(true))
                if (old.name == PlateObjectName) Object.Destroy(old.gameObject);

            float tailZ = TailZ(car);
            bool rear = false, mounted = false;

            // PlateMounts (set by the vehicle builder on each plate's real face, tilt included) where the prefab has them.
            foreach (var mount in car.GetComponentsInChildren<Transform>(true))
            {
                if (mount.name != "PlateMount") continue;
                bool tail = car.InverseTransformPoint(mount.position).z < tailZ;
                rear |= tail;
                mounted = true;
                var root = NewPlate(mount.parent, text, font, backing, new Vector2(mount.localScale.x, mount.localScale.y));
                root.SetLocalPositionAndRotation(mount.localPosition, mount.localRotation);
            }
            if (mounted)
            {
                if (!rear) Place(car, FallbackPlate(car), true, text, font, backing);
                return;
            }

            foreach (var plate in ModelPlates(car))
            {
                bool onTail = plate.center.z < tailZ;
                rear |= onTail;
                Place(car, plate, onTail, text, font, backing);
            }
            if (!rear) Place(car, FallbackPlate(car), true, text, font, backing);
        }

        private static void Place(Transform car, Bounds plate, bool onTail, string text, TMP_FontAsset font, Material backing)
        {
            var root = NewPlate(car, text, font, backing, new Vector2(plate.size.x, plate.size.y));
            // Just outside the plate's outer face, turned to read from that end of the car.
            root.localPosition = new Vector3(plate.center.x, plate.center.y, onTail ? plate.min.z - 0.012f : plate.max.z + 0.012f);
            root.localRotation = onTail ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
        }

        /// <summary>A backing card and registration text under <paramref name="parent"/>, readable from its -Z side.</summary>
        private static Transform NewPlate(Transform parent, string text, TMP_FontAsset font, Material backing, Vector2 plateSize)
        {
            var root = new GameObject(PlateObjectName).transform;
            root.SetParent(parent, false);
            var size = new Vector2(Mathf.Clamp(plateSize.x, 0.36f, 0.56f), Mathf.Clamp(plateSize.y, 0.1f, 0.15f));
            if (backing != null)
            {
                // Built from a shared quad mesh: CreatePrimitive would add a MeshCollider, a class the stripped player lacks.
                var card = new GameObject("PlateCard", typeof(MeshFilter), typeof(MeshRenderer));
                card.transform.SetParent(root, false);
                card.transform.localScale = new Vector3(size.x, size.y, 1f);
                card.GetComponent<MeshFilter>().sharedMesh = CardMesh();
                var r = card.GetComponent<MeshRenderer>();
                r.sharedMaterial = backing;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            var label = new GameObject("Text").AddComponent<TextMeshPro>();
            label.transform.SetParent(root, false);
            label.transform.localPosition = new Vector3(0f, 0f, -0.002f);
            label.rectTransform.sizeDelta = new Vector2(size.x * 0.92f, size.y * 0.86f);
            if (font != null) label.font = font;
            label.text = text;
            label.color = new Color(0.08f, 0.08f, 0.09f);
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMin = 0.2f;
            label.fontSizeMax = 2f;
            label.fontStyle = FontStyles.Bold;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            return root;
        }

        /// <summary>
        /// Bounds, in the car's local space (nose towards +Z), of every modelled number plate. Which end a plate is on
        /// comes from where it sits, not its name: some models carry their "rear" plate on the nose.
        /// </summary>
        private static System.Collections.Generic.List<Bounds> ModelPlates(Transform car)
        {
            var plates = new System.Collections.Generic.List<Bounds>();
            foreach (var mf in car.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.name.ToLowerInvariant().Contains("numberplate") || mf.sharedMesh == null) continue;
                var b = mf.sharedMesh.bounds;
                var plate = default(Bounds);
                for (int i = 0; i < 8; i++)
                {
                    var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var local = car.InverseTransformPoint(mf.transform.TransformPoint(corner));
                    if (i == 0) plate = new Bounds(local, Vector3.zero);
                    else plate.Encapsulate(local);
                }
                if (plate.size.x > 0.15f) plates.Add(plate);
            }
            return plates;
        }

        /// <summary>The car's lengthwise middle; anything behind it is on the tail.</summary>
        private static float TailZ(Transform car)
        {
            var body = car.Find("BodyCollider");
            var box = body != null ? body.GetComponent<BoxCollider>() : null;
            return box != null ? car.InverseTransformPoint(body.TransformPoint(box.center)).z : 0f;
        }

        private static Mesh _cardMesh;

        /// <summary>A 1 x 1 quad facing -Z, shared by every plate.</summary>
        private static Mesh CardMesh()
        {
            if (_cardMesh != null) return _cardMesh;
            _cardMesh = new Mesh { name = "PlateCard" };
            _cardMesh.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
            _cardMesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            _cardMesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            _cardMesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            return _cardMesh;
        }

        /// <summary>A plate-sized spot low on the tail, from the car's body collider.</summary>
        private static Bounds FallbackPlate(Transform car)
        {
            var body = car.Find("BodyCollider");
            var box = body != null ? body.GetComponent<BoxCollider>() : null;
            if (box == null) return new Bounds(new Vector3(0f, 0.55f, -2.2f), new Vector3(0.52f, 0.12f, 0.01f));
            var centre = new Vector3(box.center.x, box.center.y - box.size.y * 0.32f, box.center.z - box.size.z * 0.5f);
            return new Bounds(centre, new Vector3(0.52f, 0.12f, 0.01f));
        }
    }
}
