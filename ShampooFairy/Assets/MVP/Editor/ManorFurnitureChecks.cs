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
        internal const int ExpectedFurnitureCount = 180;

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
                Room("lounge",10.9f,10.75f,2.92f,7.1f,7.85f,1.02f);
                Room("arcade",24.2f,7.55f,1.9f,22.3f,3.25f,1.48f);
                Room("bedroom",46.2f,14.4f,2.35f,42.1f,18.1f,.95f);
                Room("bath",52.05f,13.6f,2.15f,56.38f,10.9f,1.05f);
                Room("dining",37.3f,19.2f,2.92f,33.3f,16.6f,1.25f);
                Room("kitchen",25.5f,18.15f,2.25f,22.7f,14.45f,1.32f);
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
            // A composite model may have many mesh children, but only one root on the floor.
            var items = furniture ? furniture.transform.Cast<Transform>()
                .SelectMany(room => room.Cast<Transform>()).ToArray() : Array.Empty<Transform>();
            if (items.Length != ExpectedFurnitureCount) errors.Add($"배치 수 {items.Length}/{ExpectedFurnitureCount}");
            foreach (var t in items)
            {
                void Fail(string reason) => errors.Add($"{Place(t)}  {reason}");
                var go = t.gameObject;
                var source = PrefabUtility.GetCorrespondingObjectFromSource(go);
                var path = source ? AssetDatabase.GetAssetPath(source) : "";
                var filter = go.GetComponent<MeshFilter>();
                var mesh = filter ? filter.sharedMesh : null;
                var status = PrefabUtility.GetPrefabInstanceStatus(go);
                var box = go.GetComponent<BoxCollider>();
                if (!box) { Fail("루트 BoxCollider 누락"); continue; }
                if (go.layer != 8 || !box.enabled || box.isTrigger || go.GetComponentsInChildren<Collider>(true).Length != 1)
                    Fail("단일 충돌체 또는 레이어 8 불일치");
                if (!go.activeInHierarchy || !go.GetComponentsInChildren<MeshRenderer>().Any(r => r.enabled &&
                    r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh))
                    Fail("표시 가능한 메시 누락");
                if (counts.ContainsKey(path))
                {
                    string kind = Path.GetFileNameWithoutExtension(path);
                    if (status != PrefabInstanceStatus.Connected || !PrefabUtility.IsAnyPrefabInstanceRoot(go))
                        Fail("원본 프리팹과 연결되지 않음");
                    else counts[path]++;
                    if (go.name != kind || !mesh || mesh != AssetDatabase.LoadAssetAtPath<Mesh>($"{root}Meshes/{kind}.asset"))
                        Fail("프리팹 이름 또는 공유 메시 불일치");
                    var renderer = go.GetComponent<MeshRenderer>();
                    if (!renderer || !renderer.enabled || renderer.sharedMaterials.Length != 1 || renderer.sharedMaterial != material)
                        Fail("렌더러 비활성 또는 공유 재질 불일치");
                    var original = source.GetComponent<BoxCollider>();
                    if (!original || PrefabUtility.GetCorrespondingObjectFromSource(box) != original ||
                        box.center != original.center || box.size != original.size)
                        Fail("원본 충돌체 설정 불일치");
                }
                else if (status == PrefabInstanceStatus.MissingAsset || counts.ContainsKey($"{root}Prefabs/{go.name}.prefab") ||
                         (mesh && AssetDatabase.GetAssetPath(mesh).StartsWith(root, StringComparison.Ordinal)))
                    Fail($"프리팹 연결 누락 ({mesh?.name})");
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
            var summary = $"가구 {items.Length}개, FairyFurniture {counts.Count(p => p.Value > 0)}/17종, 연결 {counts.Values.Sum()}개, " +
                          $"충돌 검사 {checkedBoxes.Count}개, 오류 {errors.Count}건";
            var report = new[] { summary }.Concat(counts.OrderBy(p => p.Key)
                .Select(p => $"{Path.GetFileNameWithoutExtension(p.Key)} {p.Value}")).Concat(errors);
            File.WriteAllLines("Logs/MVP-furniture.txt", report);
            Debug.Log(summary);
            Require(errors.Count == 0, errors.Count == 0 ? summary : summary + "\n" + string.Join("\n", errors));
        }
    }
}
