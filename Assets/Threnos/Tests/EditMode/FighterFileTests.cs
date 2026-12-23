using System;
using Threnos.Game;
using NUnit.Framework;

namespace Threnos.Tests
{
    public sealed class FighterFileTests
    {
        private const string Template =
            "{\"name\":\"Test\",\"health\":100,\"maxPower\":100,\"bodyRadius\":250,\"hurtRadius\":180,\"height\":1800,\"walkForwardPerTick\":40," +
            "\"walkBackPerTick\":30,\"sidestepTicks\":18,\"sidestepPerTick\":50,\"dashForwardTicks\":10,\"dashForwardPerTick\":100,\"dashBackTicks\":12,\"dashBackPerTick\":80,\"moves\":[" +
            "{\"id\":\"jab\",\"button\":\"BUTTON\",\"direction\":\"Any\",\"chainsTo\":[CHAIN],\"startup\":9," +
            "\"active\":2,\"recovery\":14,\"damage\":5,\"power\":4,\"hitStop\":2,\"reach\":900,\"advance\":150," +
            "\"hitBottom\":1350,\"hitTop\":1600}]}";

        [Test]
        public void Parse_ReadsAGoodFile() =>
            Assert.That(FighterFile.Parse(File("Light", "")).FindMove("jab").Frames.Total, Is.EqualTo(25));

        [Test]
        public void Parse_RejectsAnUnknownButton() =>
            Assert.Throws<FormatException>(() => FighterFile.Parse(File("Lihgt", "")));

        [Test]
        public void Parse_RejectsAChainToAMissingMove() =>
            Assert.Throws<ArgumentException>(() => FighterFile.Parse(File("Light", "cross")));

        [Test]
        public void Parse_RejectsAFileWithoutMoves() =>
            Assert.Throws<FormatException>(() => FighterFile.Parse("{\"name\":\"Test\"}"));

        [TestCase("Any", "\"Forward\",\"Light\"")]
        [TestCase("Command", "")]
        [TestCase("Command", "\"Light\"")]
        [TestCase("Command", "\"Forward\",\"Heavy\"")]
        [TestCase("Command", "\"SidestepLeft\",\"Light\"")]
        public void Parse_RejectsACommandThatCannotStartItsMove(string direction, string command) =>
            Assert.Throws<ArgumentException>(() => FighterFile.Parse(File("Light", "")
                .Replace("\"direction\":\"Any\"", $"\"direction\":\"{direction}\",\"command\":[{command}]")));

        private static string File(string button, string chain) =>
            Template.Replace("BUTTON", button).Replace("CHAIN", chain.Length == 0 ? "" : $"\"{chain}\"");
    }
}
