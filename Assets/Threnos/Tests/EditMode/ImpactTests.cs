using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>How the freezes grow through a combo, a row of bursts and at the end of a round.</summary>
    public sealed class ImpactTests
    {
        private const FighterButtons None = FighterButtons.None;
        private const FighterButtons Light = FighterButtons.Light;
        private const FighterButtons Heavy = FighterButtons.Heavy;
        private const int Close = 900;

        private Fight _fight;

        [SetUp]
        public void SetUp()
        {
            var file = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Threnos/Data/marrow-quill.json");
            var marrow = FighterFile.Parse(file.text);
            _fight = Fight.Duel(marrow, marrow);
            while (_fight.Distance > Close) _fight.Tick(new FighterInput(FighterButtons.Forward, None), default);
            Tick();
        }

        [Test]
        public void EachHitOfACombo_FreezesATickLonger()
        {
            var freezes = new List<int>();
            Press(Light);
            foreach (var next in new[] { Light, Heavy, None })
            {
                UntilTheFreeze();
                freezes.Add(_fight.HitStop);
                Press(next);
                while (_fight.HitStop > 0) Tick();
            }

            Assert.That(freezes, Is.EqualTo(new[] { 3, 4 + 1, 10 + 2 }));
        }

        [Test]
        public void TheExtraFreeze_HasALimit()
        {
            var jab = _fight.Fighter.Data.FindMove("jab");
            Assert.That(ComboRules.HitStopOf(jab, 20), Is.EqualTo(3 + ComboRules.MostExtraHitStop));
        }

        [Test]
        public void ANewCombo_StartsLightAgain()
        {
            for (var time = 0; time < 2; time++)
            {
                Press(Light);
                UntilTheFreeze();
                Assert.That(_fight.HitStop, Is.EqualTo(3));
                for (var tick = 0; tick < 60; tick++) Tick();
            }
        }

        [Test]
        public void EachMarkThatBursts_FreezesTheFight_ALittleLongerThanTheOneBefore()
        {
            _fight.FillPower();
            for (var palm = 0; palm < 2; palm++)
            {
                Press(FighterButtons.Forward | FighterButtons.Palm);
                for (var tick = 0; tick < 60; tick++) Tick();
                while (_fight.Distance > Close) _fight.Tick(new FighterInput(FighterButtons.Forward, None), default);
            }

            foreach (var press in new[] { FighterButtons.Down, Light, FighterButtons.Down, Light }) Press(press);
            var freezes = new List<int>();
            for (var tick = 0; tick < 200; tick++)
            {
                Tick();
                if (_fight.Events.Any(e => e.Kind == CombatEventKind.MarkBurst)) freezes.Add(_fight.HitStop);
            }

            Assert.That(freezes.Count, Is.GreaterThanOrEqualTo(4));
            Assert.That(freezes, Is.EqualTo(Enumerable.Range(Fight.MarkBurstHitStop, freezes.Count)));
        }

        [Test]
        public void EvenAJab_EndsARoundWithALongFreeze_ThenSlowMotion()
        {
            _fight.HurtFighter(_fight.Fighter.Health - 1);
            _fight.Tick(default, new FighterInput(Light, Light));
            UntilTheFreeze();
            Assert.That(_fight.HitStop, Is.EqualTo(Fight.KnockoutHitStop));
            for (var tick = 0; tick < Fight.KnockoutHitStop; tick++)
            {
                Tick();
                Assert.That(_fight.HasAdvanced, Is.False);
            }

            Assert.That(_fight.Fighter.Frame, Is.EqualTo(0));
            for (var tick = 0; tick < 2 * Fight.KnockoutSlowTicks; tick++)
            {
                Tick();
                Assert.That(_fight.HasAdvanced, Is.EqualTo(tick % 2 == 1), $"Tick {tick}");
            }

            Assert.That(_fight.Fighter.Frame, Is.EqualTo(Fight.KnockoutSlowTicks));
            Tick();
            Assert.That(_fight.HasAdvanced, Is.True);
        }

        [Test]
        public void ANewRound_IsNotSlow()
        {
            _fight.HurtFighter(1000);
            Tick();
            _fight.Reset();
            for (var tick = 0; tick < 5; tick++)
            {
                Tick();
                Assert.That(_fight.HasAdvanced, Is.True);
            }
        }

        private void UntilTheFreeze()
        {
            for (var tick = 0; _fight.HitStop == 0; tick++)
            {
                Assert.That(tick, Is.LessThan(60), "It never hit.");
                Tick();
            }
        }

        private void Press(FighterButtons buttons) =>
            _fight.Tick(new FighterInput(buttons, buttons & FighterButtons.Attacks), default);

        private void Tick() => _fight.Tick(default, default);
    }
}
