using System;
using nanoFramework.TestFramework;
using Shutters.Domain.Model;

namespace Shutters.Tests.Domain
{
    [TestClass]
    public class ScenarioTests
    {
        /// <summary>A scenario nobody can name, or that does nothing, is a mistake.</summary>
        [TestMethod]
        public void Scenario_RefusesAnEmptyNameOrNoAction()
        {
            ScenarioAction[] actions = [new(ScenarioActionType.Close)];

            Assert.ThrowsException(typeof(ArgumentException), () => new Scenario(" ", actions));
            Assert.ThrowsException(typeof(ArgumentException), () => new Scenario("Test", []));
        }

        /// <summary>"Raise" and "lower" need to know by how much, and the other actions have no use for it.</summary>
        [TestMethod]
        public void Action_HasAStepOnlyWhenItRaisesOrLowers()
        {
            MoveStep step = new(10);

            Assert.ThrowsException(typeof(ArgumentException), () => new ScenarioAction(ScenarioActionType.Raise));
            Assert.ThrowsException(typeof(ArgumentException), () => new ScenarioAction(ScenarioActionType.Lower));
            Assert.ThrowsException(typeof(ArgumentException), () => new ScenarioAction(ScenarioActionType.Open, null, null, step));
        }

        /// <summary>
        /// "Go to" without a position is incomplete, and "close" with a position is contradictory. Both are refused.
        /// </summary>
        [TestMethod]
        public void Action_HasAPositionOnlyWhenItGoesToOne()
        {
            Assert.ThrowsException(typeof(ArgumentException), () => new ScenarioAction(ScenarioActionType.GoTo));
            Assert.ThrowsException(typeof(ArgumentException), () => new ScenarioAction(ScenarioActionType.Close, null, Position.Open));
        }
    }
}
