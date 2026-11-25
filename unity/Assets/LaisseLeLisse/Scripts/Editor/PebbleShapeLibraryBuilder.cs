using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace LaisseLeLisse.Editor
{
    /// <summary>Samples every mesh under Assets/LaisseLeLisse/Scans into the shape library asset in Resources.</summary>
    public static class PebbleShapeLibraryBuilder
    {
        public const string ScansFolder = "Assets/LaisseLeLisse/Scans";
        public const string AssetPath = "Assets/LaisseLeLisse/Resources/" + PebbleShapeLibrary.ResourceName + ".asset";

        [MenuItem("Laisse-le lisse/Build Pebble Shape Library")]
        public static void Build()
        {
            Icosphere.Build(PebbleShapeLibrary.Subdivisions, out var directions, out _);
            var shapes = new List<PebbleShapeLibrary.Shape>();
            var guids = AssetDatabase.FindAssets("t:Mesh", new[] { ScansFolder });
            System.Array.Sort(guids, (a, b) => string.CompareOrdinal(AssetDatabase.GUIDToAssetPath(a), AssetDatabase.GUIDToAssetPath(b)));
            foreach (var guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                foreach (var mesh in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (!(mesh is Mesh m) || m.vertexCount < 4) continue;
                    shapes.Add(new PebbleShapeLibrary.Shape
                    {
                        Name = Path.GetFileNameWithoutExtension(path) + "/" + m.name,
                        Radii = PebbleShapeLibrary.SampleRadii(m.vertices, m.triangles, directions),
                    });
                }
            }

            var dir = Path.GetDirectoryName(AssetPath).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(Path.GetDirectoryName(dir).Replace('\\', '/'), Path.GetFileName(dir));
            var library = AssetDatabase.LoadAssetAtPath<PebbleShapeLibrary>(AssetPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<PebbleShapeLibrary>();
                library.Shapes = shapes;
                AssetDatabase.CreateAsset(library, AssetPath);
            }
            else
            {
                library.Shapes = shapes;
                EditorUtility.SetDirty(library);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Pebble shape library: " + shapes.Count + " shapes from " + guids.Length + " scan files.");
        }
    }
}
