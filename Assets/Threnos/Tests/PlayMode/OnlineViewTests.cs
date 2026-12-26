using System.Collections;
using System.Reflection;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using Threnos.Online;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace Threnos.Tests
{
    /// <summary>
    /// Puts the real arena, with all its bodies, effects and sounds, on one side of a made-up bad connection. Whatever is shown late or is
    /// taken back must not break anything. How it looks and sounds is for people.
    /// </summary>
    public sealed class OnlineViewTests
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        private const int Fighters = 6;

        /// <summary>One way, in ticks. Every packet that would have been the 20th is lost.</summary>
        private const int Delay = 8;
        private const int LosesEvery = 20;
        private const int Ticks = 4000;
        private const int TicksPerFrame = 100;

        private readonly PressPacket[] _toUs = new PressPacket[Delay];
        private readonly PressPacket[] _toThem = new PressPacket[Delay];
        private Keyboard _keyboard;
        private KeptSettings _settings;

        [UnitySetUp]
        public IEnumerator OpenTheMenu()
        {
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _settings = new KeptSettings(knowsControls: true);
            for (var i = 0; i < Delay; i++) (_toUs[i], _toThem[i]) = (new PressPacket(), new PressPacket());
            yield return Arena.OpenMenu(_keyboard);
        }

        [TearDown]
        public void PutBack()
        {
            _settings.PutBack();
            InputSystem.RemoveDevice(_keyboard);
        }

        [UnityTest]
        public IEnumerator TheRealArena_ShowsAMatchOverABadLine_WithoutAFault()
        {
            var room = Object.FindAnyObjectByType<TrainingRoom>();
            var mind = MindFile.Parse(((TextAsset)typeof(TrainingRoom).GetField("_mindFile", Hidden).GetValue(room)).text);
            // From here on only this test moves the fight.
            room.enabled = false;
            for (var fighter = 0; fighter < Fighters; fighter++)
            {
                room.Choose(fighter);
                room.LetOpponentIn();
                var (own, other) = (room.Match.Fight.Fighter.Data, room.Match.Fight.Opponent.Data);
                var us = new RollbackSide(own, other, playsFighter: true, inputDelay: 2);
                var them = new RollbackSide(own, other, playsFighter: false, inputDelay: 2);
                Set(room, nameof(TrainingRoom.Match), us.Match);
                Set(room, nameof(TrainingRoom.Fight), us.Match.Fight);
                var (ourMind, theirMind) = (new OpponentMind(mind, fighter + 1), new OpponentMind(mind, fighter + 101));
                var (ourRound, theirRound) = (0, 0);
                var jumps = 0;
                for (var now = 0; now < Ticks; now++)
                {
                    var place = now % Delay;
                    var arrives = now >= Delay && now % LosesEvery != 0;
                    if (arrives) us.Receive(_toUs[place]);
                    if (arrives) them.Receive(_toThem[place]);
                    if (!us.MustWait && us.Advance(Decide(ourMind, us.Match, us.Match.Fight.Fighter, ref ourRound))) room.ShowTick();
                    if (us.TicksPlayedAgain > 0) jumps++;
                    if (!them.MustWait) them.Advance(Decide(theirMind, them.Match, them.Match.Fight.Opponent, ref theirRound));
                    us.Write(_toThem[place]);
                    them.Write(_toUs[place]);
                    if (now % TicksPerFrame == 0) yield return null;
                }

                Assert.That(us.Agreement.IsBroken, Is.False);
                Assert.That(us.Tick, Is.GreaterThan(Ticks * 9 / 10), "It waited nearly all the time.");
                Assert.That(jumps, Is.GreaterThan(20), "Nothing had to be corrected.");
                room.StandBy();
                yield return null;
            }
        }

        /// <summary>The arena cannot be given a match yet. That comes with the first online screens.</summary>
        private static void Set(TrainingRoom room, string property, object value) =>
            typeof(TrainingRoom).GetProperty(property, Hidden).SetValue(room, value);

        private static FighterInput Decide(OpponentMind mind, Match match, FighterState self, ref int round)
        {
            if (match.Round != round) mind.Forget(self);
            round = match.Round;
            return match.Phase == MatchPhase.Fighting ? mind.Decide(self) : default;
        }
    }
}
