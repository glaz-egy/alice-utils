using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace network.alicelab.unityutils.editor.services
{
    public static class GeneratedAssetService
    {
        public static string CreateOperationDirectory(GameObject target, string operationId)
            => CreateOperationDirectory(target, operationId, DateTime.Now);

        internal static string CreateOperationDirectory(GameObject target, string operationId, DateTime localTime)
        {
            if (UnityUtilsSettings.LegacyCopyRequired) throw new InvalidOperationException("Project Settings > Alice Unity Utilsで旧Core設定をコピーしてから実行してください。");
            var basePath = UnityUtilsSettings.instance.EffectiveGeneratedAssetPath.TrimEnd('/');
            var targetId = Sanitize(target.name) + "_" + Math.Abs(target.GetInstanceID()).ToString("x");
            var operation = $"{Sanitize(operationId)}_{localTime:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}";
            var path = $"{basePath}/{targetId}/{operation}";
            Directory.CreateDirectory(path);
            AssetDatabase.Refresh();
            return path;
        }

        private static string Sanitize(string value)
        {
            foreach (var invalid in Path.GetInvalidFileNameChars()) value = value.Replace(invalid, '_');
            return value.Replace(' ', '_');
        }
    }
}
