using System;
using System.Linq;
using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Reads a fighter's JSON file. The field names here are the file format, shared with Roblox.</summary>
    public static class FighterFile
    {
        public static FighterData Parse(string json)
        {
            var file = JsonUtility.FromJson<FighterEntry>(json);
            if (file == null || file.moves == null)
                throw new FormatException("The fighter file needs 'moves'.");

            var movement = new MovementData(
                file.bodyRadius, file.hurtRadius, file.height, file.walkForwardPerTick, file.walkBackPerTick,
                file.sidestepTicks, file.sidestepPerTick, file.dashForwardTicks, file.dashForwardPerTick,
                file.dashBackTicks, file.dashBackPerTick);
            return new FighterData(
                file.name, file.health, file.maxPower, file.powerPerSecond, movement,
                file.moves.Select(ToMove), ToFinisher(file.finisher), ToStore(file.store),
                ToArmor(file.armor), ToDecoy(file.decoy));
        }

        private static FinisherData ToFinisher(FinisherEntry entry)
        {
            // JsonUtility fills in an empty entry when the file has none.
            if (entry == null || entry.strikes == 0) return null;
            return new FinisherData(
                entry.strikes, entry.strikeDamage, entry.firstStrike, entry.strikeGap, entry.silence, entry.ending,
                entry.behind, entry.slamTicks);
        }

        private static StoreData ToStore(StoreEntry entry) =>
            entry == null || entry.most == 0 ? null : new StoreData(entry.most, entry.ticks);

        private static ArmorData ToArmor(ArmorEntry entry) => entry == null || entry.parts == 0
            ? null
            : new ArmorData(
                entry.parts, entry.partHealth, entry.damageShare, entry.pushShare, entry.speedPerPart, entry.bareHeadStart);

        private static DecoyData ToDecoy(DecoyEntry entry) => entry == null || entry.wait == 0
            ? null
            : new DecoyData(entry.wait, entry.rest, entry.glide, entry.warning);

        private static MoveData ToMove(MoveEntry move) => new MoveData(
            move.id, move.name,
            ToEnum<FighterButtons>(move.button, move.id), ToEnum<MoveDirection>(move.direction, move.id),
            move.chainsTo,
            new MoveFrames(move.startup, move.active, move.recovery),
            new MoveHit(
                new HitBox(move.reach, move.hitBottom, move.hitTop, move.hitWidth), move.damage, move.power,
                move.hitStop, move.marks, move.hitStun, move.blockStun, move.pushBack, move.blockDamage,
                move.knockdown, move.launch),
            move.advance, move.cost,
            string.IsNullOrEmpty(move.effect) ? MoveEffect.None : ToEnum<MoveEffect>(move.effect, move.id),
            move.damagePerMark, move.command?.Select(press => ToEnum<FighterButtons>(press, move.id)).ToArray(),
            // A file without 'hits' means one.
            Math.Max(1, move.hits), move.hitGap, move.storeBonus, move.pullTo, move.returnTicks, move.flySpeed,
            move.advanceAfter, move.leapHeight == 0 ? default : new Leap(move.leapHeight, move.leaves, move.lands));

        private static T ToEnum<T>(string value, string moveId) where T : struct
        {
            if (Enum.TryParse(value, out T result) && Enum.IsDefined(typeof(T), result)) return result;
            throw new FormatException($"Move '{moveId}': '{value}' is not a {typeof(T).Name}.");
        }

        [Serializable]
        private sealed class FighterEntry
        {
            public string name;
            public int health;
            public int maxPower;
            public int powerPerSecond;
            public int bodyRadius;
            public int hurtRadius;
            public int height;
            public int walkForwardPerTick;
            public int walkBackPerTick;
            public int sidestepTicks;
            public int sidestepPerTick;
            public int dashForwardTicks;
            public int dashForwardPerTick;
            public int dashBackTicks;
            public int dashBackPerTick;
            public MoveEntry[] moves;
            public FinisherEntry finisher;
            public StoreEntry store;
            public ArmorEntry armor;
            public DecoyEntry decoy;
        }

        [Serializable]
        private sealed class DecoyEntry
        {
            public int wait;
            public int rest;
            public int glide;
            public int warning;
        }

        [Serializable]
        private sealed class ArmorEntry
        {
            public int parts;
            public int partHealth;
            public int damageShare;
            public int pushShare;
            public int speedPerPart;
            public int bareHeadStart;
        }

        [Serializable]
        private sealed class StoreEntry
        {
            public int most;
            public int ticks;
        }

        [Serializable]
        private sealed class FinisherEntry
        {
            public int strikes;
            public int strikeDamage;
            public int firstStrike;
            public int strikeGap;
            public int silence;
            public int ending;
            public int behind;
            public int slamTicks;
        }

        [Serializable]
        private sealed class MoveEntry
        {
            public string id;
            public string name;
            public string button;
            public string direction;
            public string[] chainsTo;
            public string[] command;
            public int cost;
            public string effect;
            public int damagePerMark;
            public int startup;
            public int active;
            public int recovery;
            public int damage;
            public int power;
            public int hitStop;
            public int marks;
            public int reach;
            public int advance;
            public int hitBottom;
            public int hitTop;
            public int hitWidth;
            public int hitStun;
            public int blockStun;
            public int pushBack;
            public int blockDamage;
            public int knockdown;
            public int launch;
            public int hits;
            public int hitGap;
            public int storeBonus;
            public int pullTo;
            public int returnTicks;
            public int flySpeed;
            public int advanceAfter;
            public int leapHeight;
            public int leaves;
            public int lands;
        }
    }
}
