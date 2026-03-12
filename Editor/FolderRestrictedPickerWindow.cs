using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;

namespace BunnyUfo.EditorDrawersAndPickers.Editor
{
    /// <summary>
    /// A picker window that shows asset previews in collapsible folder sections,
    /// restricted to a specific folder. Works like Unity's Object Picker
    /// but only shows assets from the allowed folder tree.
    /// </summary>
    public class FolderRestrictedPickerWindow : EditorWindow
    {
        private SerializedProperty _property;
        private string _folderPath;
        private string _searchFilter = "";
        private Vector2 _scrollPos;

        private List<AssetEntry> _allAssets = new List<AssetEntry>();
        private List<FolderGroup> _folderGroups = new List<FolderGroup>();
        private HashSet<string> _collapsedFolders = new HashSet<string>();
        private Dictionary<Object, Texture2D> _frontPreviews = new Dictionary<Object, Texture2D>();
        private const int PreviewResolution = 128;

        private float _thumbnailSize = 80f;
        private const float MinThumbnailSize = 40f;
        private const float MaxThumbnailSize = 200f;
        private const float ItemPadding = 6f;
        private const float LabelHeight = 20f;
        private const float FoldoutIndent = 12f;

        private struct AssetEntry
        {
            public Object Asset;
            public string Name;
            public string FolderKey;
        }

        private struct FolderGroup
        {
            public string Path;
            public List<AssetEntry> Assets;
        }

        public static void Show(SerializedProperty property, string folderPath, string typeFilter)
        {
            var window = CreateInstance<FolderRestrictedPickerWindow>();
            window.titleContent = new GUIContent("Select Asset");
            window._property = property;
            window._folderPath = folderPath;
            window.LoadAssets(typeFilter);
            window.BuildFolderGroups();

            window.ShowUtility();
            window.minSize = new Vector2(340, 400);
            window.position = new Rect(
                GUIUtility.GUIToScreenPoint(Event.current.mousePosition) - new Vector2(170, 0),
                new Vector2(420, 550)
            );
        }

        private void LoadAssets(string typeFilter)
        {
            _allAssets.Clear();
            string[] guids = AssetDatabase.FindAssets(typeFilter, new[] { _folderPath });

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Object asset = AssetDatabase.LoadAssetAtPath<Object>(path);
                if (asset == null) continue;

                string relativePath = path;
                if (relativePath.StartsWith(_folderPath + "/"))
                    relativePath = relativePath.Substring(_folderPath.Length + 1);

                int lastSlash = relativePath.LastIndexOf('/');
                string folderKey = lastSlash >= 0 ? relativePath.Substring(0, lastSlash) : "";

                _allAssets.Add(new AssetEntry
                {
                    Asset = asset,
                    Name = asset.name,
                    FolderKey = folderKey
                });
            }
        }

        private void BuildFolderGroups()
        {
            _folderGroups.Clear();

            var grouped = _allAssets
                .GroupBy(a => a.FolderKey)
                .OrderBy(g => g.Key);

            foreach (var group in grouped)
            {
                _folderGroups.Add(new FolderGroup
                {
                    Path = group.Key,
                    Assets = group.ToList()
                });
            }
        }

        private bool MatchesSearch(AssetEntry entry)
        {
            if (string.IsNullOrEmpty(_searchFilter)) return true;
            string lower = _searchFilter.ToLowerInvariant();
            return entry.Name.ToLowerInvariant().Contains(lower)
                || entry.FolderKey.ToLowerInvariant().Contains(lower);
        }

        private bool IsFolderCollapsed(string folderPath)
        {
            return _collapsedFolders.Contains(folderPath);
        }

        private void OnGUI()
        {
            if (_property == null || _property.serializedObject == null
                || _property.serializedObject.targetObject == null)
            {
                Close();
                return;
            }

            bool isSearching = !string.IsNullOrEmpty(_searchFilter);

            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            EditorGUI.BeginChangeCheck();
            _searchFilter = EditorGUILayout.TextField(_searchFilter, EditorStyles.toolbarSearchField);
            if (EditorGUI.EndChangeCheck())
                BuildFolderGroups();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.LabelField(_folderPath, EditorStyles.centeredGreyMiniLabel);

            var currentValue = _property.objectReferenceValue;
            var noneStyle = new GUIStyle(EditorStyles.miniButton);
            if (currentValue == null)
            {
                noneStyle.fontStyle = FontStyle.Bold;
                noneStyle.normal.textColor = new Color(0.4f, 0.7f, 1f);
            }
            if (GUILayout.Button("None", noneStyle))
            {
                _property.objectReferenceValue = null;
                _property.serializedObject.ApplyModifiedProperties();
                Close();
                return;
            }

            EditorGUILayout.Space(2);

            // Shift + Scroll to resize thumbnails
            // On Windows, Shift+Scroll converts vertical to horizontal scroll at OS level
            if (Event.current.type == EventType.ScrollWheel && Event.current.shift)
            {
                float scrollDelta = Mathf.Abs(Event.current.delta.y) > Mathf.Abs(Event.current.delta.x)
                    ? Event.current.delta.y
                    : Event.current.delta.x;
                float oldSize = _thumbnailSize;
                _thumbnailSize = Mathf.Clamp(
                    _thumbnailSize - scrollDelta * 5f,
                    MinThumbnailSize, MaxThumbnailSize);
                if (!Mathf.Approximately(oldSize, _thumbnailSize))
                    CleanupPreviews(); // re-render at new size
                Event.current.Use();
                Repaint();
            }

            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            float availableWidth = position.width - 20f;
            int columns = Mathf.Max(1, Mathf.FloorToInt(availableWidth / (_thumbnailSize + ItemPadding * 2)));

            foreach (var group in _folderGroups)
            {
                var visibleAssets = isSearching
                    ? group.Assets.Where(MatchesSearch).ToList()
                    : group.Assets;

                if (isSearching && visibleAssets.Count == 0)
                    continue;

                bool collapsed = !isSearching && IsFolderCollapsed(group.Path);

                // Full folder path as the header label
                string headerLabel = string.IsNullOrEmpty(group.Path) ? "(root)" : group.Path;
                headerLabel += $"  ({visibleAssets.Count})";

                var headerStyle = new GUIStyle(EditorStyles.foldout)
                {
                    fontStyle = FontStyle.Bold,
                    fontSize = 12
                };

                if (isSearching)
                {
                    EditorGUILayout.LabelField(headerLabel, EditorStyles.boldLabel);
                }
                else
                {
                    bool expanded = EditorGUILayout.Foldout(!collapsed, headerLabel, true, headerStyle);
                    if (expanded == collapsed)
                    {
                        if (expanded)
                            _collapsedFolders.Remove(group.Path);
                        else
                            _collapsedFolders.Add(group.Path);
                    }
                }

                if (isSearching || !collapsed)
                {
                    DrawAssetGrid(visibleAssets, columns, FoldoutIndent);
                    EditorGUILayout.Space(4);
                }
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawAssetGrid(List<AssetEntry> assets, int columns, float indent)
        {
            float itemSize = _thumbnailSize + ItemPadding * 2;
            float totalItemHeight = itemSize + LabelHeight;
            Object currentValue = _property.objectReferenceValue;

            for (int i = 0; i < assets.Count; i++)
            {
                if (i % columns == 0)
                {
                    EditorGUILayout.BeginHorizontal();
                    GUILayout.Space(indent);
                }

                var entry = assets[i];
                bool isSelected = currentValue == entry.Asset;

                var itemRect = GUILayoutUtility.GetRect(itemSize, totalItemHeight);

                if (isSelected)
                    EditorGUI.DrawRect(itemRect, new Color(0.17f, 0.36f, 0.53f, 0.6f));

                if (itemRect.Contains(Event.current.mousePosition))
                {
                    EditorGUI.DrawRect(itemRect, new Color(1f, 1f, 1f, 0.06f));
                    Repaint();
                }

                var previewRect = new Rect(
                    itemRect.x + ItemPadding,
                    itemRect.y + ItemPadding,
                    _thumbnailSize,
                    _thumbnailSize
                );

                Texture2D preview = GetFrontPreview(entry.Asset);
                if (preview == null)
                    preview = AssetPreview.GetMiniThumbnail(entry.Asset) as Texture2D;

                if (preview != null)
                    GUI.DrawTexture(previewRect, preview, ScaleMode.ScaleToFit);

                var labelRect = new Rect(
                    itemRect.x,
                    itemRect.y + itemSize,
                    itemSize,
                    LabelHeight
                );
                var labelStyle = new GUIStyle(EditorStyles.miniLabel)
                {
                    alignment = TextAnchor.UpperCenter,
                    wordWrap = true,
                    clipping = TextClipping.Clip
                };
                GUI.Label(labelRect, entry.Name, labelStyle);

                if (Event.current.type == EventType.MouseDown
                    && itemRect.Contains(Event.current.mousePosition))
                {
                    _property.objectReferenceValue = entry.Asset;
                    _property.serializedObject.ApplyModifiedProperties();
                    Event.current.Use();

                    if (Event.current.clickCount >= 2)
                        Close();
                    else
                        Repaint();
                }

                if (i % columns == columns - 1 || i == assets.Count - 1)
                    EditorGUILayout.EndHorizontal();
            }
        }

        private Texture2D GetFrontPreview(Object asset)
        {
            if (_frontPreviews.TryGetValue(asset, out var cached) && cached != null)
                return cached;

            var prefab = asset as GameObject;
            if (prefab == null) return null;

            var previewUtil = new PreviewRenderUtility();
            try
            {
                // Orthographic camera looking straight at the XY plane
                var cam = previewUtil.camera;
                cam.orthographic = true;
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 100f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.22f, 0.22f, 0.22f, 1f);

                // Instantiate prefab in the isolated preview scene
                var instance = previewUtil.InstantiatePrefabInScene(prefab);
                instance.transform.position = Vector3.zero;
                instance.transform.rotation = Quaternion.identity;
                instance.transform.localScale = Vector3.one;

                // Calculate bounds from all renderers
                var renderers = instance.GetComponentsInChildren<Renderer>();
                if (renderers.Length == 0)
                {
                    Object.DestroyImmediate(instance);
                    return null;
                }

                Bounds bounds = renderers[0].bounds;
                foreach (var r in renderers)
                    bounds.Encapsulate(r.bounds);

                // Position camera centered on bounds, looking from -Z toward +Z
                cam.transform.position = new Vector3(bounds.center.x, bounds.center.y, -10f);
                cam.transform.rotation = Quaternion.identity;
                cam.orthographicSize = Mathf.Max(bounds.extents.x, bounds.extents.y) * 1.15f;

                // Add a directional light so sprites are visible
                previewUtil.lights[0].intensity = 1f;
                previewUtil.lights[0].transform.rotation = Quaternion.Euler(0, 0, 0);
                previewUtil.ambientColor = Color.white;

                // Render
                var previewRect = new Rect(0, 0, PreviewResolution, PreviewResolution);
                previewUtil.BeginStaticPreview(previewRect);
                cam.Render();
                var result = previewUtil.EndStaticPreview();

                _frontPreviews[asset] = result;
                return result;
            }
            finally
            {
                previewUtil.Cleanup();
            }
        }

        private void CleanupPreviews()
        {
            foreach (var tex in _frontPreviews.Values)
            {
                if (tex != null)
                    DestroyImmediate(tex);
            }
            _frontPreviews.Clear();
        }

        private void OnDestroy()
        {
            CleanupPreviews();
        }

        private void OnLostFocus()
        {
            Close();
        }
    }
}
