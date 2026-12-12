using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ShampooFairy.Mvp
{
    // All lens bubbles share one mesh. Only the two timers change while playing.
    public sealed class MvpFoam : MonoBehaviour
    {
        private Mesh bubbles;
        private Material film;
        private float aspect;

        public static MvpFoam Create(Transform parent)
        {
            var lens = new GameObject("Shampoo on lens");
            lens.transform.SetParent(parent, false);
            var foam = lens.AddComponent<MvpFoam>();
            foam.bubbles = new Mesh { name = "Shampoo bubbles" };
            foam.film = new Material(Resources.Load<Shader>("ManorFoam"));
            lens.AddComponent<MeshFilter>().sharedMesh = foam.bubbles;
            var renderer = lens.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = foam.film;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return foam;
        }

        public void Cover(Camera view, float remaining, float duration)
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            transform.position = view.transform.position + view.transform.forward * (view.nearClipPlane + .1f);
            if (!Mathf.Approximately(aspect, view.aspect)) Populate(view.aspect);
            film.SetFloat("_Age", duration - remaining);
            film.SetFloat("_Remaining", remaining / Mathf.Max(.001f, Mathf.Min(.68f, duration * .25f)));
        }

        private void Populate(float ratio)
        {
            aspect = ratio;
            var vertices = new List<Vector3>();
            var corners = new List<Vector3>();
            var indices = new List<int>();
            var rng = new System.Random(41);
            float Roll() => (float)rng.NextDouble();

            // Positions and radii use screen height as a unit, with the reticle at (0,0).
            void Bubble(float x, float y, float r)
            {
                int n = vertices.Count;
                float phase = Roll();
                for (int k = 0; k < 4; k++)
                {
                    vertices.Add(new Vector3(x, y, r));
                    corners.Add(new Vector3((k & 1) == 0 ? -1 : 1, k < 2 ? -1 : 1, phase));
                }
                indices.Add(n); indices.Add(n+1); indices.Add(n+2);
                indices.Add(n+2); indices.Add(n+1); indices.Add(n+3);
            }

            // Stagger and jitter the large opaque lobes. Scatter little suds in clusters above.
            for (int row = -3; row <= 3; row++)
            {
                int extent = Mathf.CeilToInt(aspect / .4f) + 1;
                for (int col = -extent; col <= extent; col++)
                    Bubble((col + (row & 1) * .5f) * .2f + (Roll() - .5f) * .084f,
                        row * .18f + (Roll() - .5f) * .085f, .092f + Roll() * .077f);
            }
            Bubble(0, 0, .145f);
            for (int i = 0; i < 24 * aspect; i++)
            {
                float x = (Roll() - .5f) * aspect, y = Roll() - .5f;
                float r = .025f + Roll() * .061f;
                Bubble(x, y, r);
                float angle = Roll() * Mathf.PI * 2;
                for (int k = 0; k < 3; k++, angle += .65f)
                    Bubble(x + r * Mathf.Cos(angle), y + r * Mathf.Sin(angle), r * (.13f + Roll() * .32f));
            }
            bubbles.Clear();
            bubbles.SetVertices(vertices);
            bubbles.SetUVs(0, corners);
            bubbles.SetTriangles(indices, 0);
            // The shader projects directly to the screen. Keep the culling bounds at the lens.
            bubbles.bounds = new Bounds(Vector3.zero, Vector3.one * .1f);
        }

        private void OnDestroy()
        {
            if (bubbles) Destroy(bubbles);
            if (film) Destroy(film);
        }
    }
}
