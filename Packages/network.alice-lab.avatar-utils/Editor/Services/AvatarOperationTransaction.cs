using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace network.alicelab.unityutils.editor.services
{
    public sealed class AvatarOperationTransaction : IDisposable
    {
        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();
        private readonly string _operationDirectory;
        private bool _committed;

        private AvatarOperationTransaction(string operationDirectory) => _operationDirectory = operationDirectory;
        public static AvatarOperationTransaction Begin(AvatarContext context, string operationId) => new AvatarOperationTransaction(GeneratedAssetService.CreateOperationDirectory(context.AvatarRoot, operationId));
        public string OutputDirectory => _operationDirectory;
        public void RecordObject(UnityEngine.Object target) => Undo.RecordObject(target, "Alice Unity Utils");
        public void RegisterCreatedObject(UnityEngine.Object target)
        {
            _createdObjects.Add(target);
            Undo.RegisterCreatedObjectUndo(target, "Alice Unity Utils");
        }
        public void Commit() => _committed = true;
        public void Dispose()
        {
            if (_committed) return;
            foreach (var target in _createdObjects) if (target != null) UnityEngine.Object.DestroyImmediate(target);
            if (Directory.Exists(_operationDirectory)) Directory.Delete(_operationDirectory, true);
            AssetDatabase.Refresh();
        }
    }
}
