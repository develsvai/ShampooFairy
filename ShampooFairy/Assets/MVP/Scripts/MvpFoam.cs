using UnityEngine;
using UnityEngine.Rendering;

namespace ShampooFairy.Mvp
{
    public sealed partial class MvpMatch
    {
        // The flat camera culls the scene, so composite the same timed material over the 2D world.
        internal void DrawFlatFoam(Rect area)
        {
            if (FoamOnScreen && foam) foam.DrawFlat(area);
        }
    }

    // One illustrated splash, revealed by the synchronized blind timer.
    public sealed class MvpFoam : MonoBehaviour
    {
        private Mesh lens;
        private Material film;

        public static MvpFoam Create(Transform parent)
        {
            var obj = new GameObject("Shampoo on lens");
            obj.transform.SetParent(parent, false);
            var foam = obj.AddComponent<MvpFoam>();
            foam.lens = new Mesh
            {
                name = "Lens cover",
                vertices = new[] { new Vector3(-1,-1), new Vector3(1,-1), new Vector3(-1,1), new Vector3(1,1) },
                uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one },
                triangles = new[] { 0, 1, 2, 2, 1, 3 },
                // The shader projects directly to the screen. Keep the culling bounds at the lens.
                bounds = new Bounds(Vector3.zero, Vector3.one * .1f)
            };
            foam.film = new Material(Resources.Load<Shader>("ManorFoam"));
            foam.film.mainTexture = Resources.Load<Texture2D>("LensSuds");
            obj.AddComponent<MeshFilter>().sharedMesh = foam.lens;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = foam.film;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return foam;
        }

        public void Cover(Camera view, float remaining, float duration)
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            transform.position = view.transform.position + view.transform.forward * (view.nearClipPlane + .1f);
            float age = Mathf.Max(0, duration - remaining);
            float clearTime = Mathf.Max(.001f, Mathf.Min(.68f, duration * .25f));
            film.SetFloat("_Age", age);
            film.SetFloat("_Spread", Mathf.Min(age, .9f * (remaining / clearTime) - .18f));
        }

        internal void DrawFlat(Rect area) => Graphics.DrawTexture(area, film.mainTexture, film, 0);

        private void OnDestroy()
        {
            if (lens) Destroy(lens);
            if (film) Destroy(film);
        }
    }
}
