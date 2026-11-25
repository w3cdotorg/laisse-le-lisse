using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LaisseLeLisse.Tests
{
    public class BuildScenesTests
    {
        const string ScratchScene = "Assets/LaisseLeLisse/Generated/TempBuildListProbe.unity";

        [Test]
        public void BuildSettings_AsCommitted_ListOnlyTheBeach()
        {
            // No ApplyBuildScenes() here: this reads the list exactly as the committed asset loaded it.
            var scenes = EditorBuildSettings.scenes;
            Assert.That(scenes.Length, Is.EqualTo(1), "only the Beach scene ships");
            Assert.That(scenes[0].enabled, Is.True);
            Assert.That(scenes[0].path, Is.EqualTo(LaisseLeLisse.Editor.BeachSceneBuilder.ScenePath));
        }

        [Test]
        public void BuildScenes_OnlyTheBeach()
        {
            var before = EditorBuildSettings.scenes;
            try
            {
                LaisseLeLisse.Editor.Builder.ApplyBuildScenes();
                var scenes = EditorBuildSettings.scenes;
                Assert.That(scenes.Length, Is.EqualTo(1), "only the Beach scene ships");
                Assert.That(scenes[0].enabled, Is.True);
                Assert.That(scenes[0].path, Is.EqualTo(LaisseLeLisse.Editor.BeachSceneBuilder.ScenePath));
            }
            finally { EditorBuildSettings.scenes = before; }
        }

        [Test]
        public void WorkbenchBuilder_LeavesTheBuildListAlone()
        {
            var before = EditorBuildSettings.scenes;
            // An untitled open scene cannot be kept while adding another, so swap the open scene and restore it afterwards.
            string openPath = SceneManager.GetActiveScene().path;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            try
            {
                LaisseLeLisse.Editor.PebbleWorkbenchBuilder.SaveScene(scene, ScratchScene);
                var after = EditorBuildSettings.scenes;
                Assert.That(after.Select(s => (s.path, s.enabled)), Is.EqualTo(before.Select(s => (s.path, s.enabled))),
                    "building the workbench scene does not touch the build list");
            }
            finally
            {
                EditorBuildSettings.scenes = before;
                AssetDatabase.DeleteAsset(ScratchScene);
                if (!string.IsNullOrEmpty(openPath)) EditorSceneManager.OpenScene(openPath, OpenSceneMode.Single);
            }
        }
    }
}
