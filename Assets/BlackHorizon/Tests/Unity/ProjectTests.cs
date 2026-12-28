using System.Collections;
using System.Linq;
using BlackHorizon.Game.Editor;
using BlackHorizon.Game.Rendering;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace BlackHorizon.Tests
{
    /// <summary>What can only be tested inside Unity. The rest of the tests also run without it, see tools/dotnet.</summary>
    public sealed class ProjectTests
    {
        [Test]
        public void The_project_is_complete()
        {
            Assert.That(ProjectChecks.Find(), Is.Empty);
        }

        /// <summary>Starts the game and looks at its picture. Any error in the console fails the test, too.</summary>
        [UnityTest]
        public IEnumerator The_game_starts_and_draws_a_picture()
        {
            EditorSceneManager.OpenScene(ProjectSetup.ScenePath);
            yield return new EnterPlayMode();

            double patience = Time.realtimeSinceStartupAsDouble + 60;
            while (WorldRenderer.Active == null || WorldRenderer.Active.Loaded < 1)
            {
                Assert.That(Time.realtimeSinceStartupAsDouble, Is.LessThan(patience), "the ground is loaded within a minute");
                yield return null;
            }

            for (int i = 0; i < 30; i++)
            {
                yield return null;
            }

            yield return new WaitForEndOfFrame();
            Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
            float[] brightness = picture.GetPixels32().Select(c => (c.r + c.g + c.b) / 765f).ToArray();
            float mean = brightness.Average(), spread = Mathf.Sqrt(brightness.Average(b => (b - mean) * (b - mean)));
            Object.Destroy(picture);
            Assert.That(mean, Is.InRange(0.05f, 0.9f));
            Assert.That(spread, Is.GreaterThan(0.05f), "sky, ground and aircraft differ in brightness");
            yield return new ExitPlayMode();
        }
    }
}
