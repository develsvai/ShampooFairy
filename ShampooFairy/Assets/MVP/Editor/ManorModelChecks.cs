using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using static ShampooFairy.Mvp.MvpManor;

namespace ShampooFairy.Mvp.Editor
{
    public static partial class MvpValidation
    {
        static void CheckModels()
        {
            var m = match;
            m.BeginRound(4, 1, 2, 5, 0);
            m.BotsEnabled = false;
            Input(); // Release the previous test's keys before switching maps.
            var s = m.Settings;
            var models = new[] { s.phantom, s.fuzzy, s.poisonVial, s.shampoo, s.portalActive, s.portalInactive };
            var names = new[] { "Phantom", "Fuzzy", "PoisonVial", "Shampoo", "PortalActive", "PortalInactive" };
            Require(models.Select(x => AssetDatabase.GetAssetPath(x)).SequenceEqual(
                names.Select(n => $"Assets/FairyModels/Prefabs/{n}.prefab")) &&
                !AssetDatabase.GetDependencies(MvpBuilder.Path).Contains("Assets/FairyModels/Prefabs/Fairy.prefab"),
                "six supplied prefabs assigned by role, Fairy prefab excluded from scene dependencies");
            Require(m.Actors.Where(a => !a.IsVirus).All(a => a.Visual.Find("Cat") &&
                a.Visual.Find("Cat").childCount == 2), "all fairy roles keep the original winged cat");

            var player = m.Selected;
            var virus = m.Actors.Single(a => a.IsVirus);
            var bug = m.Bugs.Single();
            var active = m.Portals.Single(p => p.Active);
            var inactive = m.Portals.Single(p => !p.Active);
            var poison = m.Pickups.First(p => p.Virus);
            var shampoo = m.Pickups.First(p => !p.Virus);

            // One temporary group at normal first-person scale. CheckRound starts a fresh game.
            var origin = Point(32.5f, 11f);
            player.Teleport(origin);
            player.Face(origin + Vector3.right);
            m.Select(player);
            virus.Teleport(origin + new Vector3(1.46f, 0, .29f));
            virus.Face(origin);
            bug.Root.transform.position = origin + new Vector3(1.10f, 0, -.24f);
            bug.Root.transform.forward = (origin - bug.Position).normalized;
            active.Root.transform.position = origin + new Vector3(2.70f, 0, 2.10f);
            inactive.Root.transform.position = origin + new Vector3(2.70f, 0, -2.10f);
            poison.Root.transform.position = poison.Position = origin + new Vector3(1.19f, 0, .66f);
            shampoo.Root.transform.position = shampoo.Position = origin + new Vector3(1.19f, 0, -.67f);
            m.Art.AnimateCharacters(.4f);
            m.UpdateCamera();

            var instances = new[] { virus.Visual.Find("Phantom"), bug.Visual.Find("Fuzzy"),
                poison.Bottle, shampoo.Bottle, active.OpenModel.transform, inactive.ClosedModel.transform };
            Require(instances.Select((t, i) => t && t.gameObject.activeInHierarchy &&
                t.GetComponent<MeshFilter>().sharedMesh == models[i].GetComponent<MeshFilter>().sharedMesh &&
                t.GetComponent<MeshRenderer>().sharedMaterial == models[i].GetComponent<MeshRenderer>().sharedMaterial)
                .All(ok => ok), "six live models share their source meshes and palette material");
            Require(instances.All(t => t.GetComponentsInChildren<Collider>(true).All(c => !c.enabled)) &&
                models.All(x => x.GetComponent<BoxCollider>().enabled), "only instance colliders disabled");
            Require(instances.All(t => Vector3.Dot(-t.forward, MvpActor.Flat(origin - t.position).normalized) > .94f),
                "faces, labels and portal mouths visible from the player");
            var fuzzy = instances[1].GetComponent<Renderer>();
            var phantom = instances[0].GetComponent<Renderer>();
            var height = fuzzy.bounds.size.y;
            Require(Mathf.Approximately(fuzzy.transform.lossyScale.x, .45f) &&
                Mathf.Approximately(phantom.transform.lossyScale.x, .50f) &&
                height > .29f && height < .33f && Mathf.Abs(fuzzy.bounds.center.y - .255f) < .03f &&
                phantom.bounds.size.y > height && phantom.bounds.max.y < m.ActorTop(virus),
                $"Fuzzy height {height:F3}m at reticle height, Phantom {phantom.bounds.size.y:F3}m below name tag");
            Capture(m.ViewCamera, "Manor-models");

            Input(Key.C);
            m.UpdateCamera();
            Require(m.Overview && m.ViewCamera.orthographic, "model comparison enters the tactical view");
            Require(Mathf.Approximately(fuzzy.transform.lossyScale.x, 1.89f) &&
                Mathf.Approximately(phantom.transform.lossyScale.x, 2.1f) && phantom.bounds.size.y > fuzzy.bounds.size.y &&
                m.Portals.All(p => p.Entrance.up == Vector3.up && p.Entrance.gameObject.activeInHierarchy),
                "map preserves creature proportions and upright portals");
            Input();
            Input(Key.C);
            m.UpdateCamera();
            Require(m.FirstPerson && Mathf.Abs(height - fuzzy.bounds.size.y) < .001f,
                "returning from map restores the same model size");
            player.Teleport(active.Position);
            m.UpdateCamera();
            Require(!active.Entrance.gameObject.activeSelf && active.Halo.gameObject.activeInHierarchy,
                "standing in the portal keeps its marker without obscuring the lens");
            player.Teleport(origin);
            m.UpdateCamera();
            Require(active.OpenModel.activeInHierarchy, "stepping away restores the portal");
            virus.Teleport(virus.Spawn);
            player.Energy = 0;
            player.Teleport(shampoo.Position);
            Sim(1);
            player.Teleport(poison.Position);
            Sim(1);
            Require(player.Energy > 0 && !shampoo.Bottle.gameObject.activeInHierarchy && !poison.Bottle.gameObject.activeInHierarchy,
                "both supply models disappear on collection");
            player.Teleport(origin);
            Sim(Mathf.CeilToInt(s.pickupRespawn / .05f) + 1);
            Require(shampoo.Bottle.gameObject.activeInHierarchy && poison.Bottle.gameObject.activeInHierarchy,
                "both supply models reappear after the refill interval");
        }
    }
}
