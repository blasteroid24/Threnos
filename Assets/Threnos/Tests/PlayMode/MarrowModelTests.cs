using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Threnos.Tests
{
    /// <summary>Checks Marrow's model in the real scene: its budget, its reach and its power light.</summary>
    public sealed class MarrowModelTests
    {
        private const int MostTriangles = 25_000;
        private const int MostMaterials = 2;

        private Keyboard _keyboard;
        private SkinnedMeshRenderer _marrow;
        private InputSettings.BackgroundBehavior _background;
        private InputSettings.EditorInputBehaviorInPlayMode _editorInput;

        [UnitySetUp]
        public IEnumerator OpenTheRoom()
        {
            // Without a focused window, as in tools/test.sh, the Input System would ignore the keyboard.
            _background = InputSystem.settings.backgroundBehavior;
            _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;

            _keyboard = InputSystem.AddDevice<Keyboard>();
            yield return SceneManager.LoadSceneAsync("TrainingRoom");
            yield return null;
            _marrow = Object.FindAnyObjectByType<SkinnedMeshRenderer>();
        }

        [TearDown]
        public void RestoreInput()
        {
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
        }

        [Test]
        public void Model_StaysInsideTheBudget()
        {
            var mesh = _marrow.sharedMesh;
            var indices = Enumerable.Range(0, mesh.subMeshCount).Sum(part => (int)mesh.GetIndexCount(part));

            Assert.That(indices / 3, Is.LessThanOrEqualTo(MostTriangles));
            Assert.That(_marrow.sharedMaterials, Has.Length.LessThanOrEqualTo(MostMaterials));
        }

        [UnityTest]
        public IEnumerator PowerLight_FollowsThePowerBar()
        {
            Assert.That(SeamPower(), Is.EqualTo(0f));

            yield return Tap(Key.Digit1);
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.That(SeamPower(), Is.EqualTo(1f));

            yield return Tap(Key.R);
            Assert.That(SeamPower(), Is.EqualTo(0f));
        }

        [UnityTest]
        public IEnumerator BackKick_LiftsTheFoot_AndEndsWithBothFeetDown()
        {
            var foot = Bone("Foot.R");
            var standing = foot.position.y;
            Hold(Key.K);
            yield return null;
            Hold();

            var highest = 0f;
            for (var until = Time.realtimeSinceStartup + 1.2f; Time.realtimeSinceStartup < until;)
            {
                highest = Mathf.Max(highest, foot.position.y);
                yield return null;
            }

            Assert.That(highest, Is.GreaterThan(1f));
            Assert.That(foot.position.y, Is.EqualTo(standing).Within(0.02f));
        }

        [UnityTest]
        public IEnumerator BackKick_StopsAtTheDummy_WhenCloseUp()
        {
            const float DummyRadius = 0.18f;
            const float AnkleToSole = 0.07f;
            const float Slack = 0.03f;

            Hold(Key.D);
            yield return new WaitForSecondsRealtime(1.5f);
            Hold(Key.K);
            yield return null;
            Hold();

            var foot = Bone("Foot.R");
            var dummy = GameObject.Find("Dummy").transform.position;
            var closest = float.MaxValue;
            for (var until = Time.realtimeSinceStartup + 1.2f; Time.realtimeSinceStartup < until;)
            {
                if (foot.position.y > 0.6f) closest = Mathf.Min(closest, Mathf.Abs(dummy.x - foot.position.x));
                yield return null;
            }

            Assert.That(closest, Is.InRange(DummyRadius + AnkleToSole - Slack, DummyRadius + 2f * AnkleToSole + Slack));
        }

        [UnityTest]
        public IEnumerator Braid_HangsBehindTheBack_AfterASpin()
        {
            Hold(Key.K);
            yield return null;
            Hold();
            yield return new WaitForSecondsRealtime(2f);

            var neck = Bone("Neck");
            var forward = (Bone("Head").root.rotation * Vector3.forward).normalized;
            for (var link = 2; link <= 6; link++)
                Assert.That(Vector3.Dot(Bone("Braid" + link).position - neck.position, forward), Is.LessThan(-0.05f));
        }

        private float SeamPower() => _marrow.sharedMaterials.Single(m => m.HasFloat("_Power")).GetFloat("_Power");

        private Transform Bone(string bone) => _marrow.bones.Single(b => b.name == bone);

        private IEnumerator Tap(Key key)
        {
            Hold(key);
            yield return null;
            Hold();
            yield return null;
        }

        private void Hold(params Key[] keys) => InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));
    }
}
