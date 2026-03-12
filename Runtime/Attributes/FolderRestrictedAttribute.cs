using UnityEngine;

namespace BunnyUfo.EditorDrawersAndPickers
{
    /// <summary>
    /// Restricts an Object Picker field in the Inspector to only show assets
    /// from the specified folder (and its subfolders).
    /// Usage: [FolderRestricted("Assets/SPUM/Resources/Units")]
    /// </summary>
    public class FolderRestrictedAttribute : PropertyAttribute
    {
        public string FolderPath { get; }

        public FolderRestrictedAttribute(string folderPath)
        {
            FolderPath = folderPath;
        }
    }
}
