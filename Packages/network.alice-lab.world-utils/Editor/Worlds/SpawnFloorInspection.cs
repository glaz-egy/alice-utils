using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRC.SDK3.Components;

namespace network.alicelab.worldutils.editor
{
    [InitializeOnLoad]
    internal static class SpawnFloorInspection
    {
        static SpawnFloorInspection() => WorldInspection.CheckSpawns = Check;

        private static void Check(Scene scene, float distance, int layers, List<InspectionFinding> findings)
        {
            Physics.SyncTransforms();
            var physics = scene.GetPhysicsScene();
            var hits = new RaycastHit[8];
            foreach (var root in scene.GetRootGameObjects())
            foreach (var descriptor in root.GetComponentsInChildren<VRCSceneDescriptor>(true))
            {
                if (descriptor.spawns == null) continue;
                for (int index = 0; index < descriptor.spawns.Length; index++)
                {
                    var spawn = descriptor.spawns[index];
                    if (!spawn || spawn.gameObject.scene != scene) continue;
                    if (!HasFloor(scene, physics, spawn.position, distance, layers, ref hits))
                        findings.Add(new InspectionFinding(spawn.gameObject,
                            $"要確認　{descriptor.name} / spawns[{index}] の足元 {distance:g} m に床が見つかりません（レイヤー 0x{layers:X8}）"));
                }
            }
        }

        private static bool HasFloor(Scene scene, PhysicsScene physics, Vector3 position,
            float distance, int layers, ref RaycastHit[] hits)
        {
            // Start just above the feet so a spawn on the surface also finds its floor.
            const float surfaceTolerance = 0.01f;
            var origin = position + Vector3.up * surfaceTolerance;
            while (true)
            {
                int count = physics.Raycast(origin, Vector3.down, hits, distance + surfaceTolerance,
                    layers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                    if (hits[i].collider.gameObject.scene == scene) return true;

                // Additive scenes can share a physics world and fill the first buffer.
                if (count < hits.Length) return false;
                Array.Resize(ref hits, hits.Length * 2);
            }
        }
    }
}
