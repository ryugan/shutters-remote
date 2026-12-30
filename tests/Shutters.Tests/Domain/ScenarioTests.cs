using System;
using nanoFramework.TestFramework;
using Shutters.Domain.Model;

namespace Shutters.Tests.Domain
{
    [TestClass]
    public class ScenarioTests
    {
        [TestMethod]
        public void Scenario_RefusesAnEmptyNameOrNoAction()
        {
            ScenarioAction[] actions = new ScenarioAction[] { new ScenarioAction(ScenarioActionType.Close) };

            Assert.ThrowsException(typeof(ArgumentException), () => new Scenario(" ", actions));
            Assert.ThrowsException(typeof(ArgumentException), () => new Scenario("Test", new ScenarioAction[0]));
        }

        [TestMethod]
        public void Action_HasAPositionOnlyWhenItGoesToOne()
        {
            Assert.ThrowsException(typeof(ArgumentException), () => new ScenarioAction(ScenarioActionType.GoTo));
            Assert.ThrowsException(typeof(ArgumentException), () => new ScenarioAction(ScenarioActionType.Close, null, Position.Open));
        }
    }
}
