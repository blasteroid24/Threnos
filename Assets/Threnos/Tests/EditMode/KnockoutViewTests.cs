using System.Collections.Generic;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>How a beaten fighter goes down: by where the last blow lands, and whether it throws them.</summary>
    public sealed class KnockoutViewTests
    {
        private const int Close = 850;
        private const float Tick = 1f / CombatClock.TicksPerSecond;
        private static readonly string[] Bodies =
        {
            "Assets/Threnos/Models/Marrow/Reactions/Reactions.asset", "Assets/Threnos/Models/Vesper/Moves/Reactions.asset",
            "Assets/Threnos/Models/Tamsin/Moves/Reactions.asset", "Assets/Threnos/Models/Bako/Moves/Reactions.asset",
        };

        private Fight _fight;
        private Reactions _reactions;
        private ReactionPlayer _player;

        private FighterState Beaten => _fight.Fighter;

        [SetUp]
        public void SetUp()
        {
            var marrow = FighterFile.Parse(
                AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Threnos/Data/marrow-quill.json").text);
            _fight = Fight.Duel(marrow, marrow);
            _reactions = AssetDatabase.LoadAssetAtPath<Reactions>(Bodies[0]);
            _player = new ReactionPlayer(_reactions);
            while (_fight.Distance > Close) _fight.Tick(new FighterInput(FighterButtons.Forward, FighterButtons.None), default);
            _fight.Tick(default, default);
        }

        [TestCaseSource(nameof(Bodies))]
        public void EveryBody_KnowsEveryWayDown(string path)
        {
            var reactions = AssetDatabase.LoadAssetAtPath<Reactions>(path);
            foreach (var way in new[]
                { reactions.KnockoutHead, reactions.KnockoutBody, reactions.KnockoutLegs, reactions.StaysDown })
            {
                Assert.That(way.Clip, Is.Not.Null);
                Assert.That(reactions.Clips, Has.Member(way.Clip));
            }
        }

        [TestCase(FighterButtons.None, FighterButtons.Light, "jab", "FallsFlat")]
        [TestCase(FighterButtons.None, FighterButtons.Palm, "uppercut", "Knockout")]
        [TestCase(FighterButtons.None, FighterButtons.Heavy, "spinning-back-kick", "FoldsOver")]
        [TestCase(FighterButtons.Down, FighterButtons.Heavy, "low-kick", "LegGone")]
        public void TheLastBlow_SaysHowTheyGoDown_AndTheClipLandsWithTheSound(
            FighterButtons holds, FighterButtons presses, string move, string clip)
        {
            Beat(holds, presses, move);
            Assert.That(FallPath.LandTickOf(Beaten), Is.EqualTo(FallPath.KnockoutLandTick));
            var before = default(ClipMoment);
            foreach (var (frame, now) in Shown(FallPath.KnockoutLandTick))
            {
                if (frame == 0) Assert.That(now.Clip, Is.SameAs(_reactions.Stagger.Clip), "The blow itself comes first.");
                else Assert.That(now.Clip.name, Is.EqualTo(clip));
                if (now.Clip == before.Clip) Assert.That(now.Time, Is.GreaterThanOrEqualTo(before.Time), $"frame {frame}");
                before = now;
            }

            Assert.That(before.Time, Is.EqualTo(PeakOf(clip)).Within(0.001f));
        }

        [Test]
        public void TheLastBlow_IsTakenLikeAnyOther_IfTheMoveBringsAClipForIt()
        {
            var own = new AnimationClip();
            own.SetCurve("", typeof(Transform), "localPosition.x", AnimationCurve.Linear(0f, 0f, 0.8f, 1f));
            var made = new Reactions.Flinch { Clip = own, Peak = 0.1f };
            Beat(FighterButtons.None, FighterButtons.Heavy, "spinning-back-kick");
            foreach (var (frame, now) in Shown(4, made))
                Assert.That(now.Clip, Is.SameAs(frame == 0 ? own : _reactions.KnockoutBody.Clip), $"frame {frame}");
        }

        [Test]
        public void AMoveThatThrows_AlsoThrowsTheBeaten_AndTheyStayFlat()
        {
            Beat(FighterButtons.Down, FighterButtons.Palm, "leg-sweep");
            Assert.That(Beaten.GetsUp, Is.False);
            Assert.That(FallPath.LandTickOf(Beaten), Is.EqualTo(FallPath.LandTick));
            var flatFrom = -1f;
            foreach (var (frame, now) in Shown(FallPath.LandTick + 90))
            {
                if (frame < FallPath.LandTick) Assert.That(now.Clip, Is.SameAs(_reactions.SweepFall.Clip), $"frame {frame}");
                else
                {
                    Assert.That(now.Clip, Is.SameAs(_reactions.StaysDown.Clip), $"frame {frame}");
                    if (flatFrom < 0f) flatFrom = now.Time;
                    Assert.That(now.Time, Is.InRange(flatFrom, now.Clip.length));
                }
            }

            Assert.That(flatFrom, Is.EqualTo(_reactions.StaysDown.Peak).Within(Tick));
        }

        private float PeakOf(string clip) => clip switch
        {
            "FallsFlat" => _reactions.KnockoutHead.Peak,
            "FoldsOver" => _reactions.KnockoutBody.Peak,
            "LegGone" => _reactions.KnockoutLegs.Peak,
            _ => _reactions.Knockout.Peak,
        };

        private void Beat(FighterButtons holds, FighterButtons presses, string move)
        {
            _fight.HurtFighter(Beaten.Health - 1);
            _fight.Tick(default, new FighterInput(holds | presses, presses));
            for (var tick = 0; Beaten.Action != FighterAction.Down; tick++)
            {
                Assert.That(tick, Is.LessThan(60), "It never hit.");
                _fight.Tick(default, new FighterInput(holds, FighterButtons.None));
            }

            Assert.That(Beaten.HitBy.Id, Is.EqualTo(move));
        }

        /// <summary>What is seen on each tick from the hit until the given frame of the fall.</summary>
        private IEnumerable<(int Frame, ClipMoment Moment)> Shown(int until, Reactions.Flinch made = default)
        {
            for (var tick = 0; tick < 400 && Beaten.Frame <= until; tick++)
            {
                Assert.That(_player.TryTick(Beaten, _fight.HitStop, Beaten.Frame, false, null, made, out var moment), Is.True);
                yield return (Beaten.Frame, moment);
                _fight.Tick(default, default);
            }
        }
    }
}
