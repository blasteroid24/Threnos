using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>When a foot is heard.</summary>
    public sealed class FootworkPlayerTests
    {
        private const FighterButtons None = FighterButtons.None;
        private const FighterButtons Back = FighterButtons.Back;

        private Fight _fight;
        private Footwork _footwork;
        private FootworkPlayer _feet;

        [SetUp]
        public void SetUp()
        {
            var file = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Threnos/Data/marrow-quill.json");
            var marrow = FighterFile.Parse(file.text);
            _fight = Fight.Duel(marrow, marrow);
            _footwork = AssetDatabase.LoadAssetAtPath<Footwork>("Assets/Threnos/Models/Marrow/Footwork/Footwork.asset");
            _feet = new FootworkPlayer(_footwork);
        }

        [Test]
        public void Standing_IsSilent()
        {
            Assert.That(Enumerable.Range(0, 200).Select(_ => Tick(None, None)), Is.All.EqualTo(Footfall.None));
        }

        [Test]
        public void Walking_IsHeard_WheneverAFootComesDown()
        {
            var walked = 0f;
            var steps = 0;
            for (var i = 0; i < 20; i++)
            {
                var before = _fight.Fighter.Position;
                if (Tick(Back, None) == Footfall.Step) steps++;
                walked += before.DistanceTo(_fight.Fighter.Position) * GroundSpace.MetersPerUnit;
            }

            Assert.That(_fight.Fighter.Action, Is.EqualTo(FighterAction.WalkBack));
            Assert.That(steps, Is.EqualTo(Landings(_footwork.BackStep) + Landings(_footwork.BackStep + 0.5f)));
            Assert.That(steps, Is.GreaterThan(0));

            int Landings(float share) => Mathf.FloorToInt(walked / _footwork.BackStride + 1f - Mathf.Repeat(share, 1f));
        }

        [Test]
        public void ADash_LandsOnce_EvenInSlowMotion([Values(1, 2)] int timesShown)
        {
            var heard = new List<(int Frame, Footfall Footfall)>();
            Tick(Back, Back);
            Tick(None, None);
            Tick(Back, Back);
            for (var i = 0; i < 30; i++)
            {
                _fight.Tick(default);
                for (var j = 0; j < timesShown; j++)
                {
                    _feet.Tick(_fight.Fighter, 0f);
                    if (_feet.Footfall == Footfall.Landing) heard.Add((_fight.Fighter.Frame, _feet.Footfall));
                }
            }

            var landing = Mathf.RoundToInt(_fight.Fighter.Data.Movement.DashBackTicks * _footwork.DashBackLanding);
            Assert.That(heard, Is.EqualTo(new[] { (landing, Footfall.Landing) }));
        }

        private Footfall Tick(FighterButtons held, FighterButtons pressed)
        {
            var before = _fight.Fighter.Position;
            _fight.Tick(new FighterInput(held, pressed), default);
            _feet.Tick(_fight.Fighter, before.DistanceTo(_fight.Fighter.Position) * GroundSpace.MetersPerUnit);
            return _feet.Footfall;
        }
    }
}
