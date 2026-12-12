using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static ShampooFairy.Mvp.MvpManor;

namespace ShampooFairy.Mvp.Editor
{
    public static partial class MvpValidation
    {
        static void CaptureFurniture(Camera camera)
        {
            var pose = camera.transform;
            var position = pose.position;
            var rotation = pose.rotation;
            void Room(string name, float x, float row, float height, float targetX, float targetRow, float targetHeight)
            {
                var eye = Point(x, row) + Vector3.up * height;
                var target = Point(targetX, targetRow) + Vector3.up * targetHeight;
                pose.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));
                Capture(camera, "Manor-" + name);
            }
            try
            {
                Room("lounge",10.75f,13.15f,2.35f,7.52f,8.4f,1.02f);
                Room("arcade",24.2f,7.55f,1.62f,23.26f,3.5f,1.55f);
                Room("bedroom",45.6f,18.6f,2.42f,42.65f,15.32f,.95f);
                Room("bath",51.65f,12.6f,2.15f,55.48f,10.99f,1.05f);
                Room("dining",33.6f,19.39f,2.92f,31,16.5f,1.4f);
                Room("kitchen",26.25f,15.35f,1.9f,21.2f,16.5f,1.46f);
            }
            finally { pose.SetPositionAndRotation(position,rotation); }
        }

        // Run in Edit mode so the scene's prefab connections are still available.
        static void CheckFurniture()
        {
            const string root = "Assets/FairyFurniture/";
            const float epsilon = .001f;
            var errors = new List<string>();
            var counts = AssetDatabase.FindAssets("t:Prefab", new[] { root + "Prefabs" })
                .Select(AssetDatabase.GUIDToAssetPath).ToDictionary(path => path, _ => 0);
            var material = AssetDatabase.LoadAssetAtPath<Material>(root + "FairyWood.mat");
            var furniture = GameObject.Find("Furniture");
            if (!furniture) errors.Add("Furniture 그룹을 찾을 수 없습니다.");
            if (counts.Count != 17) errors.Add($"원본 프리팹 수 {counts.Count}/17");
            if (!material) errors.Add("공유 재질 FairyWood.mat 누락");

            string Place(Transform t) => $"{t.parent?.name}/{t.name} {t.position:F3}";
            var checkedBoxes = new HashSet<Collider>();
            Physics.SyncTransforms();
            var items = furniture ? furniture.GetComponentsInChildren<Transform>(true) : Array.Empty<Transform>();
            foreach (var t in items)
            {
                var go = t.gameObject;
                var source = PrefabUtility.GetCorrespondingObjectFromSource(go);
                var path = source ? AssetDatabase.GetAssetPath(source) : "";
                var filter = go.GetComponent<MeshFilter>();
                var mesh = filter ? filter.sharedMesh : null;
                var status = PrefabUtility.GetPrefabInstanceStatus(go);
                if (!counts.ContainsKey(path))
                {
                    if (status == PrefabInstanceStatus.MissingAsset || counts.ContainsKey($"{root}Prefabs/{go.name}.prefab") ||
                        (mesh && AssetDatabase.GetAssetPath(mesh).StartsWith(root, StringComparison.Ordinal)))
                        errors.Add($"{Place(t)} 프리팹 연결 누락 ({mesh?.name})");
                    continue; // Other decorative models and their footprints are not FairyFurniture.
                }

                string kind = Path.GetFileNameWithoutExtension(path);
                void Fail(string reason) => errors.Add($"{kind} {Place(t)}  {reason}");
                if (status != PrefabInstanceStatus.Connected || !PrefabUtility.IsAnyPrefabInstanceRoot(go))
                    Fail("원본 프리팹과 연결되지 않음");
                else counts[path]++;
                if (!mesh || mesh != AssetDatabase.LoadAssetAtPath<Mesh>($"{root}Meshes/{kind}.asset"))
                    Fail("공유 메시 불일치");
                var renderer = go.GetComponent<MeshRenderer>();
                if (!go.activeInHierarchy || !renderer || !renderer.enabled ||
                    renderer.sharedMaterials.Length != 1 || renderer.sharedMaterial != material)
                    Fail("렌더러 비활성 또는 공유 재질 불일치");

                var box = go.GetComponent<BoxCollider>();
                var original = source.GetComponent<BoxCollider>();
                if (!box || !original) { Fail("BoxCollider 누락"); continue; }
                if (go.layer != 8 || !box.enabled || box.isTrigger || go.GetComponentsInChildren<Collider>(true).Length != 1 ||
                    PrefabUtility.GetCorrespondingObjectFromSource(box) != original ||
                    box.center != original.center || box.size != original.size)
                    Fail("원본 충돌체 설정 또는 레이어 8 불일치");
                var scale = t.lossyScale;
                if (!(scale.x > 0 && box.bounds.max.y < 4.6f &&
                      Mathf.Approximately(scale.x, scale.y) && Mathf.Approximately(scale.x, scale.z) &&
                      t.up.y > .99999f && Mathf.Max(Mathf.Abs(t.forward.x), Mathf.Abs(t.forward.z)) > .99999f))
                {
                    Fail($"회전 {t.eulerAngles:F2}, 배율 {scale:F3}");
                    continue;
                }
                var center = t.TransformPoint(box.center);
                var half = Vector3.Scale(box.size, scale) * .5f;
                if (Mathf.Abs(center.y - half.y) > epsilon) Fail($"바닥 높이 {center.y - half.y:F4}m");
                if (Mathf.Min(half.x, half.y, half.z) <= epsilon) { Fail("잘못된 충돌체 크기"); continue; }

                // Inset by 1 mm to permit flush contact. Report each furniture pair only once.
                checkedBoxes.Add(box);
                foreach (var hit in Physics.OverlapBox(center, half - Vector3.one * epsilon, t.rotation,
                             MvpGrid.ObstacleMask, QueryTriggerInteraction.Ignore))
                    if (!checkedBoxes.Contains(hit)) Fail($"겹침 — {Place(hit.transform)}");
            }

            foreach (var entry in counts.Where(p => p.Value == 0)) errors.Add($"미배치 {entry.Key}");
            var summary = $"FairyFurniture {counts.Count(p => p.Value > 0)}/17종, 연결 {counts.Values.Sum()}개, " +
                          $"충돌 검사 {checkedBoxes.Count}개, 오류 {errors.Count}건";
            var report = new[] { summary }.Concat(counts.OrderBy(p => p.Key)
                .Select(p => $"{Path.GetFileNameWithoutExtension(p.Key)} {p.Value}")).Concat(errors);
            File.WriteAllLines("Logs/MVP-furniture.txt", report);
            Debug.Log(summary);
            Require(errors.Count == 0, errors.Count == 0 ? summary : summary + "\n" + string.Join("\n", errors));
        }
    }
}
