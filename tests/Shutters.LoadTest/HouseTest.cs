using System;
using System.Diagnostics;
using System.Threading;
using Microsoft.Extensions.DependencyInjection;
using nanoFramework.Runtime.Native;
using Shutters.Application;
using Shutters.Application.Dto;
using Shutters.Box;
using Shutters.Domain;
using Shutters.Domain.Model;
using Shutters.Infrastructure;
using Shutters.Infrastructure.ZigbeeModule;

namespace Shutters.LoadTest
{
    /// <summary>
    /// The everyday use of a house of 10 shutters: orders for one, a few, then all of them. Each order is repeated, for
    /// a mean that a single slow one does not change. The shutters are already open, so nothing else happens meanwhile.
    /// </summary>
    internal static class HouseTest
    {
        public const int DeviceCount = 10;

        private const int RepeatCount = 30;

        // The three shutters of "3 apart" belong to no group together.
        private static readonly string[] s_scenarios = ["1", "2", "3", "3 apart", "5", "10"];
        private static readonly int[][] s_targets = [[0], [0, 1], [0, 1, 2], [0, 3, 6], [0, 1, 2, 3, 4], []];
        private static readonly int[] s_groupSizes = [2, 3, 5];

        public static void Run(IByteLink link, bool usesGroups)
        {
            SaveConfiguration();
            Rtc.SetSystemTime(new DateTime(2027, 1, 1, 6, 0, 0));
            ResourceMeter meter = new();
            Stopwatch time = Stopwatch.StartNew();

            ServiceProvider services = CompositionRoot.CreateWithModule(
                link,
                new ZigbeeModuleLinkOptions(),
                new DebugStatusDisplay(new SystemClock()),
                CompositionRoot.CreateErrorLog(),
                new SystemClock(),
                new MoveWatchOptions(),
                new ScheduleWatchOptions(1000));
            Debug.WriteLine("RELEVÉ démarrage : " + time.ElapsedMilliseconds.ToString() + " ms");

            Program.WaitForAll(services, Position.Open);

            if (usesGroups)
            {
                Program.WaitForGroup(services, DeviceCount);

                foreach (int size in s_groupSizes)
                {
                    Program.WaitForGroup(services, size);
                }
            }

            Debug.WriteLine("RELEVÉ maison prête : " + time.ElapsedMilliseconds.ToString() + " ms");
            IScenarioService scenarios = (IScenarioService)services.GetRequiredService(typeof(IScenarioService));

            foreach (string name in s_scenarios)
            {
                Measure(scenarios, name, meter);
            }

            ResourceUsage usage = meter.Take();
            meter.Dispose();
            Program.ReportStorage(usage);
        }

        private static void Measure(IScenarioService scenarios, string name, ResourceMeter meter)
        {
            // Lets the previous orders end, and starts new measures.
            Thread.Sleep(1000);
            meter.TakeWithoutDisk();
            Stopwatch total = Stopwatch.StartNew();
            long first = 0;
            long longest = 0;

            for (int i = 0; i < RepeatCount; i++)
            {
                long start = total.ElapsedMilliseconds;
                GroupCommandResultDto result = scenarios.Run(name);
                long duration = total.ElapsedMilliseconds - start;
                first = i == 0 ? duration : first;
                longest = duration > longest ? duration : longest;
                Program.Check(result.IsComplete, "« " + name + " » : " + result.Failures.Length.ToString() + " appareil(s) en échec");
            }

            double mean = 1.0 * total.ElapsedMilliseconds / RepeatCount;
            ResourceUsage usage = meter.TakeWithoutDisk();
            Debug.WriteLine("RELEVÉ volets " + name + " : " + mean.ToString("F1") + " ms en moyenne, premier " + first.ToString() + " ms, " + longest.ToString()
                + " ms au plus, processeur " + usage.AverageLoad.ToString() + " %");
        }

        private static void SaveConfiguration()
        {
            string[] devices = new string[DeviceCount];
            string[] groups = new string[s_groupSizes.Length];
            string[] scenarios = new string[s_scenarios.Length];

            for (int i = 0; i < DeviceCount; i++)
            {
                devices[i] = "{\"address\":\"" + new DeviceId((ulong)(i + 1)).ToString() + "\",\"name\":\"" + GetName(i) + "\",\"type\":\"shutter\"}";
            }

            for (int i = 0; i < groups.Length; i++)
            {
                int[] members = new int[s_groupSizes[i]];

                for (int j = 0; j < members.Length; j++)
                {
                    members[j] = j;
                }

                groups[i] = "{\"name\":\"Group " + members.Length.ToString() + "\",\"devices\":" + Join(members) + "}";
            }

            for (int i = 0; i < scenarios.Length; i++)
            {
                scenarios[i] = "{\"name\":\"" + s_scenarios[i] + "\",\"actions\":[{\"target\":"
                    + (s_targets[i].Length == 0 ? "\"*\"" : Join(s_targets[i])) + ",\"do\":\"open\"}]}";
            }

            Program.Save("devices", devices);
            Program.Save("groups", groups);
            Program.Save("scenarios", scenarios);
            Program.SaveTechnical();
        }

        private static string Join(int[] places)
        {
            string names = "";

            foreach (int place in places)
            {
                names += (names.Length == 0 ? "" : ",") + "\"" + GetName(place) + "\"";
            }

            return "[" + names + "]";
        }

        private static string GetName(int place)
        {
            return "Shutter " + (place + 1).ToString();
        }
    }
}
