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

        // Range: the move's reach, its step and the dummy's radius, less a little.
        private static Strike[] Strikes => new[]
        {
            new Strike
            {
                Name = "Jab", Keys = new[] { Key.J }, EndsCombo = false, Joint = "Hand.L",
                JointToSurface = 0.07f, Range = 1.2f,
            },
            new Strike
            {
                Name = "Cross", Keys = new[] { Key.J }, EndsCombo = true, Joint = "Hand.R",
                JointToSurface = 0.07f, Range = 1.2f,
            },
            new Strike
            {
                Name = "Elbow", Keys = new[] { Key.J }, EndsCombo = true, Joint = "LowerArm.L",
                JointToSurface = 0.05f, Range = 1.2f,
            },
            new Strike
            {
                Name = "Low kick", Keys = new[] { Key.S, Key.K }, EndsCombo = false, Joint = "Foot.R",
                JointToSurface = 0.09f, Range = 1.2f,
            },
            new Strike
            {
                Name = "Knee", Keys = new[] { Key.D, Key.K }, EndsCombo = false, Joint = "LowerLeg.R",
                JointToSurface = 0.05f, Range = 1.2f,
            },
            new Strike
            {
                Name = "Twin palm", Keys = new[] { Key.D, Key.L }, EndsCombo = false, Joint = "Hand.R",
                JointToSurface = 0.07f, Range = 1.35f,
            },
            new Strike
            {
                Name = "Uppercut", Keys = new[] { Key.L }, EndsCombo = false, Joint = "Hand.L",
                JointToSurface = 0.07f, Range = 1.15f,
            },
            new Strike
            {
                Name = "Leg sweep", Keys = new[] { Key.S, Key.L }, EndsCombo = false, Joint = "Foot.R",
                JointToSurface = 0.09f, Range = 1.2f,
            },
        };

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
            const float StandingAnkle = 0.085f;

            var foot = Bone("Foot.R");
            Hold(Key.K);
            yield return null;
            Hold();

            var highest = 0f;
            for (var until = Time.realtimeSinceStartup + 1.2f; Time.realtimeSinceStartup < until;)
            {
                highest = Mathf.Max(highest, foot.position.y);
                yield return null;
            }

            // The stance bounces on its toes, so watch a whole bounce for the foot to come flat on the floor.
            var lowest = float.MaxValue;
            for (var until = Time.realtimeSinceStartup + 1f; Time.realtimeSinceStartup < until;)
            {
                lowest = Mathf.Min(lowest, foot.position.y);
                Assert.That(foot.position.y, Is.LessThan(2f * StandingAnkle));
                yield return null;
            }

            Assert.That(highest, Is.GreaterThan(1f));
            Assert.That(lowest, Is.EqualTo(StandingAnkle).Within(0.02f));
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
        public IEnumerator Strike_TouchesTheDummy_FromAsFarAsItHits([ValueSource(nameof(Strikes))] Strike strike)
        {
            const float Slack = 0.04f;

            yield return WalkTo(strike.Range);
            var closest = 0f;
            yield return Closest(strike, gap => closest = gap);

            Assert.That(closest, Is.EqualTo(strike.JointToSurface).Within(Slack));
        }

        [UnityTest]
        public IEnumerator Strike_StaysOutOfTheDummy_WhenCloseUp([ValueSource(nameof(Strikes))] Strike strike)
        {
            yield return WalkTo(0f);
            var closest = 0f;
            yield return Closest(strike, gap => closest = gap);

            Assert.That(closest, Is.GreaterThan(0f));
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

        [UnityTest]
        public IEnumerator Walk_KeepsStandingFeetStill([Values(Key.A, Key.D)] Key key)
        {
            const float MostSlide = 0.06f;

            // The fighter starts near the dummy, so make room to walk in.
            Hold(Key.A);
            yield return new WaitForSecondsRealtime(key == Key.D ? 0.8f : 0.2f);
            Hold(key);
            yield return new WaitForSecondsRealtime(0.15f);
            var slide = 0f;
            yield return MostSlideOfAStandingFoot(0.5f, worst => slide = worst);

            Assert.That(slide, Is.LessThan(MostSlide));
        }

        [UnityTest]
        public IEnumerator Sidestep_StepsTheWayTheFighterGoes([Values(false, true)] bool fromTheFarSide)
        {
            // Half of the step. Feet that go the wrong way would slide much farther.
            const float MostSlide = 0.2f;

            if (fromTheFarSide)
            {
                // Needle Step goes through the dummy, and from there the same key steps to the other hand.
                yield return Tap(Key.Digit1);
                yield return WalkTo(0f);
                yield return Enter(Key.D);
                yield return new WaitForSecondsRealtime(1.5f);
            }

            Hold(Key.W);
            yield return null;
            Hold();
            var slide = 0f;
            yield return MostSlideOfAStandingFoot(0.28f, worst => slide = worst);

            Assert.That(slide, Is.LessThan(MostSlide));
        }

        [UnityTest]
        public IEnumerator Stance_KeepsTheFistsOutOfTheDummy_WhenCloseUp([Values(Key.None, Key.D)] Key held)
        {
            const float DummyRadius = 0.18f;
            const float WristToKnuckles = 0.07f;
            const float Slack = 0.03f;

            yield return WalkTo(0f);
            if (held != Key.None) Hold(held);
            var dummy = GameObject.Find("Dummy").transform.position;
            var closest = float.MaxValue;
            for (var until = Time.realtimeSinceStartup + 1.5f; Time.realtimeSinceStartup < until;)
            {
                yield return null;
                foreach (var hand in new[] { "Hand.L", "Hand.R" })
                    closest = Mathf.Min(closest, Mathf.Abs(dummy.x - Bone(hand).position.x) - DummyRadius);
            }

            Assert.That(closest, Is.GreaterThan(WristToKnuckles - Slack));
        }

        /// <summary>Reports the farthest a foot moved along the floor while it stood on it.</summary>
        private IEnumerator MostSlideOfAStandingFoot(float seconds, System.Action<float> report)
        {
            const float StandingAnkle = 0.095f;

            var feet = new[] { Bone("Foot.L"), Bone("Foot.R") };
            var from = new Vector3?[feet.Length];
            var worst = 0f;
            for (var until = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < until;)
            {
                yield return null;
                for (var i = 0; i < feet.Length; i++)
                {
                    var foot = feet[i].position;
                    if (foot.y > StandingAnkle)
                    {
                        from[i] = null;
                        continue;
                    }

                    from[i] ??= foot;
                    var slid = foot - from[i].Value;
                    slid.y = 0f;
                    worst = Mathf.Max(worst, slid.magnitude);
                }
            }

            Hold();
            report(worst);
        }

        [UnityTest]
        public IEnumerator Braid_ComesToRest_InTheStance([Values(Key.None, Key.A, Key.D, Key.K)] Key before)
        {
            const float MostSwing = 45f;

            if (before != Key.None) Hold(before);
            yield return new WaitForSecondsRealtime(0.5f);
            Hold();
            // The kick itself takes a second.
            yield return new WaitForSecondsRealtime(before == Key.K ? 1.5f : 0.6f);
            var most = 0f;
            for (var until = Time.realtimeSinceStartup + 4f; Time.realtimeSinceStartup < until;)
            {
                most = Mathf.Max(most, Vector3.Angle(Vector3.down, Bone("Braid6").position - Bone("Braid1").position));
                yield return null;
            }

            Assert.That(most, Is.LessThan(MostSwing));
        }

        [UnityTest]
        public IEnumerator NeedleStep_TouchesTheDummy()
        {
            const float WristToKnuckles = 0.07f;
            const float Slack = 0.04f;

            yield return Tap(Key.Digit1);
            yield return WalkTo(1.35f);
            var closest = 0f;
            yield return ClosestTo(new[] { "Hand.R" }, Enter(Key.D), 1.2f, gaps => closest = gaps[0]);

            Assert.That(closest, Is.EqualTo(WristToKnuckles).Within(Slack));
        }

        [UnityTest]
        public IEnumerator NeedleStep_TakesTheFeetAlong_ToTheOtherSide()
        {
            const float LeastToTheDummy = 0.5f;

            yield return Tap(Key.Digit1);
            yield return WalkTo(1.35f);
            yield return Enter(Key.D);
            var dummy = GameObject.Find("Dummy").transform.position;
            var hips = Bone("Hips");
            var feet = new[] { Bone("Foot.L"), Bone("Foot.R") };
            var side = Mathf.Sign(dummy.x - hips.position.x);
            var closest = float.MaxValue;
            for (var until = Time.realtimeSinceStartup + 0.5f; Time.realtimeSinceStartup < until;)
            {
                yield return null;
                if ((hips.position.x - dummy.x) * side < 0f) continue;
                foreach (var foot in feet) closest = Mathf.Min(closest, (foot.position.x - dummy.x) * side);
            }

            Assert.That(closest, Is.InRange(LeastToTheDummy, 2f));
        }

        [UnityTest]
        public IEnumerator Afterimages_ShowInFastMoves_AndGoAway()
        {
            yield return Tap(Key.Digit1);
            yield return WalkTo(0.9f);
            Assert.That(Afterimages(), Is.Zero);

            var most = 0;
            yield return Tap(Key.I);
            for (var until = Time.realtimeSinceStartup + 1.5f; Time.realtimeSinceStartup < until;)
            {
                most = Mathf.Max(most, Afterimages());
                yield return null;
            }

            Assert.That(most, Is.GreaterThanOrEqualTo(3));
            yield return new WaitForSecondsRealtime(2.5f);
            Assert.That(Afterimages(), Is.Zero);
        }

        [UnityTest]
        public IEnumerator Resonance_KeepsTheFighterInPlace()
        {
            const float MostMove = 0.2f;

            yield return Tap(Key.Digit1);
            var hips = Bone("Hips");
            yield return Enter(Key.S);
            yield return new WaitForSecondsRealtime(0.2f);
            var start = hips.position;
            var most = 0f;
            var highest = 0f;
            for (var until = Time.realtimeSinceStartup + 1f; Time.realtimeSinceStartup < until;)
            {
                most = Mathf.Max(most, Mathf.Abs(hips.position.x - start.x));
                highest = Mathf.Max(highest, Bone("Hand.R").position.y - Bone("Head").position.y);
                yield return null;
            }

            Assert.That(most, Is.LessThan(MostMove));
            Assert.That(highest, Is.GreaterThan(0.1f), "The hand goes up before the snap.");
        }

        [UnityTest]
        public IEnumerator LastChord_LandsEveryStrikeOnTheDummy()
        {
            // Fists end 7 cm past the wrist, and the elbow and knee are padded by 5.
            const float LeastGap = 0.02f;
            const float MostGap = 0.12f;

            yield return Tap(Key.Digit1);
            yield return WalkTo(0.9f);
            var joints = new[] { "Hand.L", "Hand.R", "LowerArm.L", "LowerLeg.R" };
            var closest = new float[joints.Length];
            yield return ClosestTo(joints, Tap(Key.I), 2.2f, gaps => closest = gaps);

            for (var i = 0; i < joints.Length; i++)
                Assert.That(closest[i], Is.InRange(LeastGap, MostGap), joints[i]);
        }

        [UnityTest]
        public IEnumerator Body_MovesNoFasterThanTheWalk_WhenTheWalkStartsStopsOrTurns()
        {
            const int StrideTicks = 60;
            const int ChangeTicks = 14;
            const float Allowed = 1.15f;

            yield return Tap(Key.P);
            // Getting going is one of the things under test, so it must not count as the walk's own speed.
            for (var i = 0; i < ChangeTicks; i++) yield return StepTick(_ => { }, Key.A);
            var walk = 0f;
            for (var i = 0; i < StrideTicks; i++)
                yield return StepTick(moved => walk = Mathf.Max(walk, moved), Key.A);

            var turn = 0f;
            for (var i = 0; i < ChangeTicks; i++)
                yield return StepTick(moved => turn = Mathf.Max(turn, moved), Key.D);

            // The turn ends in the walk forward, which is faster than the one back.
            var forward = 0f;
            for (var i = 0; i < ChangeTicks; i++)
                yield return StepTick(moved => forward = Mathf.Max(forward, moved), Key.D);

            var stop = 0f;
            for (var i = 0; i < ChangeTicks; i++)
                yield return StepTick(moved => stop = Mathf.Max(stop, moved));

            var start = 0f;
            for (var i = 0; i < ChangeTicks; i++)
                yield return StepTick(moved => start = Mathf.Max(start, moved), Key.A);

            Assert.That(turn, Is.LessThan(Mathf.Max(walk, forward) * Allowed), "Turning around lurches.");
            Assert.That(stop, Is.LessThan(walk * Allowed), "Stopping lurches.");
            Assert.That(start, Is.LessThan(walk * Allowed), "Starting lurches.");
        }

        /// <summary>Runs one combat tick and reports how far the upper body moved, not counting the walk itself.</summary>
        private IEnumerator StepTick(System.Action<float> report, params Key[] held)
        {
            var parts = new[] { Bone("Hips"), Bone("Head"), Bone("Hand.L"), Bone("Hand.R") };
            var fighter = _marrow.transform.root;
            var before = parts.Select(part => fighter.InverseTransformPoint(part.position)).ToArray();
            Hold(held.Append(Key.Digit5).ToArray());
            yield return null;
            Hold(held);
            yield return null;
            report(parts.Select((part, i) =>
                Vector3.Distance(fighter.InverseTransformPoint(part.position), before[i])).Average());
        }

        /// <summary>Makes a move and reports how near each joint came to the dummy's surface, from any side.</summary>
        private IEnumerator ClosestTo(string[] joints, IEnumerator start, float seconds, System.Action<float[]> report)
        {
            const float DummyRadius = 0.18f;

            var bones = joints.Select(Bone).ToArray();
            var dummy = GameObject.Find("Dummy").transform.position;
            var gaps = Enumerable.Repeat(float.MaxValue, joints.Length).ToArray();
            yield return start;
            for (var until = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < until;)
            {
                for (var i = 0; i < bones.Length; i++)
                {
                    var away = bones[i].position - dummy;
                    away.y = 0f;
                    gaps[i] = Mathf.Min(gaps[i], away.magnitude - DummyRadius);
                }

                yield return null;
            }

            report(gaps);
        }

        /// <summary>Walks until the fighter is this close, or for as long as it takes to bump into the dummy.</summary>
        private IEnumerator WalkTo(float distance)
        {
            var fighter = _marrow.transform.root;
            var dummy = GameObject.Find("Dummy").transform;
            Hold(Key.D);
            for (var until = Time.realtimeSinceStartup + 1.5f; Time.realtimeSinceStartup < until;)
            {
                if (Vector3.Distance(fighter.position, dummy.position) <= distance) break;
                yield return null;
            }

            Hold();
            yield return null;
        }

        /// <summary>Makes the strike and reports how near its joint came to the dummy's surface.</summary>
        private IEnumerator Closest(Strike strike, System.Action<float> report)
        {
            const float DummyRadius = 0.18f;

            var joint = Bone(strike.Joint);
            var dummy = GameObject.Find("Dummy").transform.position;
            var closest = float.MaxValue;
            var down = true;
            for (var until = Time.realtimeSinceStartup + 1.4f; Time.realtimeSinceStartup < until;)
            {
                if (down) Hold(strike.Keys);
                else Hold();
                // Pressing again and again goes through the whole combo.
                down = strike.EndsCombo && !down;
                yield return null;
                closest = Mathf.Min(closest, Mathf.Abs(dummy.x - joint.position.x) - DummyRadius);
            }

            report(closest);
        }

        private static int Afterimages() =>
            Object.FindObjectsByType<MeshRenderer>().Count(ghost => ghost.name == "Afterimage" && ghost.enabled);

        private float SeamPower() => _marrow.sharedMaterials.Single(m => m.HasFloat("_Power")).GetFloat("_Power");

        private Transform Bone(string bone) => _marrow.bones.Single(b => b.name == bone);

        /// <summary>A direction and Light, twice: Needle Step with D, Resonance with S.</summary>
        private IEnumerator Enter(Key direction)
        {
            for (var i = 0; i < 2; i++)
            {
                Hold(direction);
                yield return null;
                Hold(direction, Key.J);
                yield return null;
                Hold();
                yield return null;
            }
        }

        private IEnumerator Tap(Key key)
        {
            Hold(key);
            yield return null;
            Hold();
            yield return null;
        }

        private void Hold(params Key[] keys) => InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));

        /// <summary>One move to try, and the joint that lands it.</summary>
        public sealed class Strike
        {
            public string Name { get; set; }
            public Key[] Keys { get; set; }

            /// <summary>Whether it only comes at the end of a row of presses.</summary>
            public bool EndsCombo { get; set; }

            public string Joint { get; set; }

            /// <summary>How far the fist, sole, elbow or kneecap sticks out past that joint.</summary>
            public float JointToSurface { get; set; }

            public float Range { get; set; }
            public override string ToString() => Name;
        }
    }
}
