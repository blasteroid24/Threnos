using System.Collections.Generic;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>A phone is not needed here: a stand-in writes down what the motor was asked to do.</summary>
    public sealed class VibrationTests
    {
        private const FighterButtons None = FighterButtons.None;
        private const FighterButtons Light = FighterButtons.Light;
        private const FighterButtons Heavy = FighterButtons.Heavy;

        private Fight _fight;
        private Motor _motor;
        private Vibration _vibration;

        [SetUp]
        public void SetUp()
        {
            var file = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Threnos/Data/marrow-quill.json");
            var marrow = FighterFile.Parse(file.text);
            _fight = Fight.Duel(marrow, marrow);
            while (_fight.Distance > 900) _fight.Tick(new FighterInput(FighterButtons.Forward, None), default);
            _motor = new Motor();
            _vibration = new Vibration(_motor);
        }

        [Test]
        public void AJabOrAGuardedKick_DoesNotShake()
        {
            Hit(Light);
            Run(default, new FighterInput(Heavy, Heavy), new FighterInput(FighterButtons.Back, None));
            Assert.That(_fight.Fighter.Health, Is.GreaterThan(_fight.Fighter.Data.Health - 10), "The kick was not guarded.");
            Assert.That(_motor.Played, Is.Empty);
        }

        [Test]
        public void AHeavierHit_ShakesLongerAndStronger()
        {
            Hit(FighterButtons.Forward | FighterButtons.Palm);
            Hit(Heavy);
            Assert.That(_motor.Played, Has.Count.EqualTo(2));
            var (palm, kick) = (_motor.Made[_motor.Played[0]], _motor.Made[_motor.Played[1]]);
            Assert.That(kick.Milliseconds, Is.GreaterThan(palm.Milliseconds));
            Assert.That(kick.Amplitude, Is.GreaterThan(palm.Amplitude));
        }

        [Test]
        public void AKnockout_ShakesLongest()
        {
            _fight.HurtFighter(_fight.Fighter.Health - 1);
            Run(default, new FighterInput(Light, Light));
            Assert.That(_motor.Played, Has.Count.EqualTo(1));
            Assert.That(_motor.Made[_motor.Played[0]].Milliseconds, Is.GreaterThan(100));
        }

        [Test]
        public void TurnedOff_NothingShakes()
        {
            _vibration.Share = 0f;
            Hit(Heavy);
            Assert.That(_motor.Played, Is.Empty);
        }

        [Test]
        public void TurnedDown_ItIsWeaker()
        {
            Hit(Heavy);
            _vibration.Share = 0.25f;
            Hit(Heavy);
            Assert.That(
                _motor.Made[_motor.Played[1]].Amplitude, Is.LessThan(_motor.Made[_motor.Played[0]].Amplitude));
        }

        [Test]
        public void WithoutAMotor_NothingBreaks()
        {
            _vibration = new Vibration(null);
            Assert.DoesNotThrow(() => Hit(Heavy));
        }

        private void Hit(FighterButtons button)
        {
            Run(new FighterInput(button, button), default);
            while (_fight.Distance > 900) _fight.Tick(new FighterInput(FighterButtons.Forward, None), default);
        }

        private void Run(FighterInput player, FighterInput opponent, FighterInput held = default)
        {
            for (var tick = 0; tick < 80; tick++)
            {
                _fight.Tick(tick == 0 && held.Held == None ? player : held, tick == 0 ? opponent : default);
                _vibration.ShowTick(_fight);
            }
        }

        private sealed class Motor : IBuzzer
        {
            public readonly Dictionary<int, (int Milliseconds, int Amplitude)> Made = new Dictionary<int, (int, int)>();
            public readonly List<int> Played = new List<int>();

            public void Prepare(int slot, int milliseconds, int amplitude) => Made[slot] = (milliseconds, amplitude);
            public void Play(int slot) => Played.Add(slot);
            public void Dispose()
            {
            }
        }
    }
}
