using UnityEngine;
using UnityEditor;

namespace BunnyUfo.EditorDrawersAndPickers.Editor
{
    [CustomPropertyDrawer(typeof(FolderRestrictedAttribute))]
    public class FolderRestrictedDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var attr = (FolderRestrictedAttribute)attribute;

            EditorGUI.BeginProperty(position, label, property);

            // Label
            var labelRect = new Rect(position.x, position.y, EditorGUIUtility.labelWidth, EditorGUIUtility.singleLineHeight);
            EditorGUI.LabelField(labelRect, label);

            // Value area
            float fieldX = position.x + EditorGUIUtility.labelWidth + 2;
            float fieldW = position.width - EditorGUIUtility.labelWidth - 2;
            var fieldRect = new Rect(fieldX, position.y, fieldW, EditorGUIUtility.singleLineHeight);

            // Draw button styled as ObjectField
            Object current = property.objectReferenceValue;
            string displayName = current != null ? current.name : $"None ({GetTypeName(property)})";

            var style = EditorStyles.objectField;
            if (GUI.Button(fieldRect, GUIContent.none, style))
            {
                FolderRestrictedPickerWindow.Show(property, attr.FolderPath, GetTypeFilter(property));
            }

            // Draw content on top
            var contentRect = new Rect(fieldRect.x + 2, fieldRect.y, fieldRect.width - 20, fieldRect.height);
            if (current != null)
            {
                Texture preview = AssetPreview.GetMiniThumbnail(current);
                var iconRect = new Rect(contentRect.x, contentRect.y + 1, 14, 14);
                var textRect = new Rect(contentRect.x + 16, contentRect.y, contentRect.width - 16, contentRect.height);
                if (preview != null)
                    GUI.DrawTexture(iconRect, preview, ScaleMode.ScaleToFit);
                EditorGUI.LabelField(textRect, displayName, EditorStyles.label);
            }
            else
            {
                EditorGUI.LabelField(contentRect, displayName, EditorStyles.label);
            }

            EditorGUI.EndProperty();
        }

        private string GetTypeFilter(SerializedProperty property)
        {
            string typeName = property.type;
            if (typeName.Contains("GameObject")) return "t:GameObject";
            if (typeName.Contains("Sprite")) return "t:Sprite";
            if (typeName.Contains("Texture")) return "t:Texture";
            return "t:Object";
        }

        private string GetTypeName(SerializedProperty property)
        {
            string typeName = property.type;
            if (typeName.Contains("GameObject")) return "Game Object";
            if (typeName.Contains("Sprite")) return "Sprite";
            if (typeName.Contains("Texture")) return "Texture";
            return "Object";
        }
    }
}
