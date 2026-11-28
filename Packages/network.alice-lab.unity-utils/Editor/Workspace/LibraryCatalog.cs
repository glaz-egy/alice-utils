using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace network.alicelab.unityutils.workspace
{
    [Serializable] internal sealed class LibraryItem
    {
        public string source;
        public string provider;
        public string destination;
        public bool imported;
        public long importedAt;
        public string previewCacheName;
    }
    [Serializable] internal sealed class LibraryCatalogData
    {
        public int schemaVersion = 1;
        public List<LibraryItem> items = new List<LibraryItem>();
    }
    internal sealed class LibraryCatalog
    {
        private const string SavePath = "UserSettings/AliceUnityWorkspaceCatalog.json";
        private LibraryCatalogData data = new LibraryCatalogData();
        private readonly Dictionary<string, LibraryItem> items = new Dictionary<string, LibraryItem>(StringComparer.Ordinal);
        internal string Diagnostic { get; private set; }
        internal bool CanSave { get; private set; } = true;
        internal IEnumerable<LibraryItem> Items => items.Values;
        internal void Load()
        {
            items.Clear();
            CanSave = true;
            Diagnostic = null;
            data = new LibraryCatalogData();
            try
            {
                string readPath = UnityUtilsPaths.ReadPath(SavePath);
                if (File.Exists(readPath)) data = JsonUtility.FromJson<LibraryCatalogData>(File.ReadAllText(readPath));
                if (data == null || data.schemaVersion != 1 || data.items == null) throw new InvalidDataException(WorkspaceText.Get("ja_46237075a78c"));
                foreach (var item in data.items)
                {
                    if (item == null || string.IsNullOrWhiteSpace(item.source) || items.ContainsKey(item.source)) throw new InvalidDataException(WorkspaceText.Get("ja_bff64d14101a"));
                    items.Add(item.source, item);
                }
            }
            catch (Exception e) { CanSave = false; Diagnostic = e.Message + WorkspaceText.Get("ja_8cb10f2a4a2a"); items.Clear(); }
        }
        internal LibraryItem Find(string source) => source != null && items.TryGetValue(source, out var item) ? item : null;
        internal LibraryItem Get(string source)
        {
            if (!items.TryGetValue(source, out var item)) { item = new LibraryItem { source = source }; items.Add(source, item); }
            return item;
        }
        internal void Save()
        {
            if (!CanSave) return;
            try { data.items = new List<LibraryItem>(items.Values); WorkspaceSettings.Write(SavePath, data); }
            catch (Exception e) { CanSave = false; Diagnostic = e.Message; }
        }
    }
}
