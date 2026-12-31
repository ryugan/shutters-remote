using nanoFramework.TestFramework;
using Shutters.Application.Dto;
using Shutters.Domain.Model;
using Shutters.Tests.TestDoubles;

namespace Shutters.Tests.Application
{
    /// <summary>From the delivered example files to the orders sent and the final positions.</summary>
    [TestClass]
    public class ExampleConfigurationTests
    {
        /// <summary>
        /// The files that people copy must be right, and agree with each other: any refused shutter, group or scenario
        /// would show a message.
        /// </summary>
        [TestMethod]
        public void ExampleFiles_LoadWithoutAnyMessage()
        {
            ExampleHouse house = new();

            Assert.AreEqual("", house.Display.AllMessages);
            Assert.AreEqual(7, house.ScenarioRepository.GetAll().Length);
        }

        /// <summary>
        /// Runs every delivered scenario. The spy shows which orders left, and the simulator shows where the three
        /// shutters end up after starting at 50 %. "Favorite positions" only moves the living room, the only one with a
        /// favorite.
        /// </summary>
        [TestMethod]
        public void Scenarios_SendTheirOrdersAndMoveTheShutters()
        {
            AssertScenario("Good morning", "Open 1, Open 2, Open 3, ", "100 100 100");
            AssertScenario("Good night", "Close 1, Close 2, Close 3, ", "0 0 0");
            AssertScenario("Heat wave", "GoTo 20 1, GoTo 20 2, GoTo 20 3, ", "20 20 20");
            AssertScenario("More light", "GoTo 70 1, GoTo 70 2, GoTo 70 3, ", "70 70 70");
            AssertScenario("Favorite positions", "GoTo 30 3, ", "50 50 30");
            AssertScenario("Nap upstairs", "Close 1, Close 2, ", "0 0 50");
            AssertScenario("Quiet morning", "Open 2, Open 3, ", "50 100 100");
        }

        /// <summary>
        /// With the office out of reach, "Good night" still closes the two others, and the result names the office.
        /// </summary>
        [TestMethod]
        public void Scenario_WithAnUnreachableShutter_MovesTheOthersAndReportsIt()
        {
            ExampleHouse house = new();
            house.SetReachable(1, false);

            GroupCommandResultDto result = house.Scenarios.Run("Good night");
            string orders = house.Bus.Orders;
            house.SetReachable(1, true);

            Assert.AreEqual("Close 1, Close 2, Close 3, ", orders);
            Assert.AreEqual("0 50 0", house.GetPositionsAfter(20));
            Assert.AreEqual(1, result.Failures.Length);
            Assert.AreEqual("Office", result.Failures[0].Shutter.Name);
        }

        /// <summary>
        /// Sends the four orders to the "Upstairs" group. Only the bedroom and the office receive them: the living room
        /// stays at 50 %.
        /// </summary>
        [TestMethod]
        public void Group_SendsItsOrdersAndMovesOnlyItsShutters()
        {
            ExampleHouse house = new();

            house.Groups.Close("Upstairs");
            Assert.AreEqual("Close 1, Close 2, ", house.Bus.Orders);
            Assert.AreEqual("0 0 50", house.GetPositionsAfter(20));

            house.Bus.Forget();
            house.Groups.GoTo("Upstairs", new Position(70));
            Assert.AreEqual("GoTo 70 1, GoTo 70 2, ", house.Bus.Orders);
            Assert.AreEqual("70 70 50", house.GetPositionsAfter(20));

            house.Bus.Forget();
            house.Groups.Open("Upstairs");
            Assert.AreEqual("80 80 50", house.GetPositionsAfter(2));
            house.Groups.Stop("Upstairs");
            Assert.AreEqual("Open 1, Open 2, Stop 1, Stop 2, ", house.Bus.Orders);
            Assert.AreEqual("80 80 50", house.GetPositionsAfter(20));
        }

        /// <summary>
        /// With the bedroom out of reach, closing "Upstairs" still closes the office, and the result names the bedroom.
        /// </summary>
        [TestMethod]
        public void Group_WithAnUnreachableShutter_MovesTheOthersAndReportsIt()
        {
            ExampleHouse house = new();
            house.SetReachable(0, false);

            GroupCommandResultDto result = house.Groups.Close("Upstairs");
            house.SetReachable(0, true);

            Assert.AreEqual("50 0 50", house.GetPositionsAfter(20));
            Assert.AreEqual(1, result.Failures.Length);
            Assert.AreEqual("Bedroom", result.Failures[0].Shutter.Name);
        }

        private static void AssertScenario(string name, string orders, string positions)
        {
            ExampleHouse house = new();

            GroupCommandResultDto result = house.Scenarios.Run(name);

            Assert.IsTrue(result.IsComplete, name);
            Assert.AreEqual(orders, house.Bus.Orders, name);
            Assert.AreEqual(positions, house.GetPositionsAfter(20), name);
        }
    }
}
