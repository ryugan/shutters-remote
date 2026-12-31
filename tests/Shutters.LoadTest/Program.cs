using System;
using System.Diagnostics;
using System.IO;
using System.Text;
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
    /// A house as heavy as asked by the script, on an emulated ESP32-S3: all the devices moving at once, many errors and
    /// every schedule at the same minute. Fails when the box keeps less than half of its memory or of its disk.
    /// Never flash it on a device.
    /// </summary>
    public static class Program
    {
        private const int GroupCount = 10;
        private const int ScenarioCount = 20;
        private const int ScheduleCount = 10;
        private const int RoundCount = 3;
        private const int ErrorCount = 60;
        private const string GroupMode = "group";
        // With the 8 MB layout. This firmware does not give the size of the drive.
        private const int DiskBytes = 2 * 1024 * 1024;
        private const int MaxLogBytes = 16 * 1024;

        // Written in the file, then what the box has to keep of it.
        private static int s_deviceCount;
        private static int s_loadedCount;
        private static int s_maxDevices;
        private static string s_sendingMode = "";
        private static bool s_isDebug;
        private static bool s_isHouseTest;
        private static long s_longestOrder;

        private static int s_peakLoad;
        // Percentages multiplied by milliseconds.
        private static long s_busyTime;
        private static long s_lastStep;

        public static void Main()
        {
            try
            {
                Run();
                Debug.WriteLine("ESSAI RÉUSSI");
            }
            catch (Exception error)
            {
                Debug.WriteLine("ESSAI EN ÉCHEC : " + error.Message + "\n" + error.StackTrace);
            }

            Thread.Sleep(Timeout.Infinite);
        }

        private static void Run()
        {
            IByteLink link = CompositionRoot.CreateSerialLink();
            AskForLoad(link);

            if (s_isHouseTest)
            {
                HouseTest.Run(link, s_sendingMode == GroupMode);
                return;
            }

            SaveConfiguration();
            Rtc.SetSystemTime(new DateTime(2027, 1, 1, 6, 0, 0));
            ResourceMeter meter = new();
            Stopwatch time = Stopwatch.StartNew();

            IErrorLog errors = CompositionRoot.CreateErrorLog();
            ServiceProvider services = CompositionRoot.CreateWithModule(
                link,
                new ZigbeeModuleLinkOptions(),
                new DebugStatusDisplay(new SystemClock()),
                errors,
                new SystemClock(),
                new MoveWatchOptions(),
                new ScheduleWatchOptions(1000));
            ShowStep("fichiers lus", time, meter);

            WaitForAll(services, Position.Open);
            ShowStep("premières positions reçues", time, meter);

            if (s_sendingMode == GroupMode)
            {
                WaitForGroup(services, s_loadedCount);
                ShowStep("groupe de tous les appareils prêt", time, meter);
            }

            for (int i = 0; i < RoundCount; i++)
            {
                RunScenario(services, "Close 1");
                WaitForAll(services, Position.Closed);
                RunScenario(services, "Open 1");
                WaitForAll(services, Position.Open);
            }

            ShowStep((RoundCount * 2 * s_loadedCount).ToString() + " ordres exécutés", time, meter);

            for (int i = 0; i < ErrorCount; i++)
            {
                errors.Record("Test de charge " + i.ToString(), new InvalidOperationException(new string('x', 200)));
            }

            ShowStep(ErrorCount.ToString() + " erreurs notées", time, meter);

            // Every schedule leaves at 07:30. The last of the file closes.
            Rtc.SetSystemTime(new DateTime(2027, 1, 1, 6, 29, 58));
            WaitForAll(services, Position.Closed);
            ShowStep(ScheduleCount.ToString() + " programmations parties ensemble", time, meter);

            ResourceUsage usage = meter.Take();
            meter.Dispose();
            Report(usage);
        }

        /// <summary>The script knows the number of devices, and what to write in the technical settings.</summary>
        private static void AskForLoad(IByteLink link)
        {
            byte[] request = ZigbeeModuleFrame.Encode("LOAD");
            byte[] buffer = new byte[ZigbeeModuleFrame.MaxLength];
            ZigbeeModuleFrameReader reader = new();

            for (int attempt = 0; attempt < 600; attempt++)
            {
                if (attempt % 100 == 0)
                {
                    link.Write(request);
                }

                int count = link.Read(buffer);

                for (int i = 0; i < count; i++)
                {
                    string[] fields = (reader.Add(buffer[i]) ?? "").Split(' ');

                    if (fields[0] == "LOAD")
                    {
                        s_deviceCount = int.Parse(fields[1]);
                        s_maxDevices = int.Parse(fields[2]);
                        s_sendingMode = fields[3];
                        s_isHouseTest = fields[4] == "1";
                        s_isDebug = fields[5] == "1";
                        s_loadedCount = Math.Min(s_deviceCount, s_maxDevices);
                        return;
                    }
                }

                Thread.Sleep(10);
            }

            throw new InvalidOperationException("nombre d'appareils jamais reçu");
        }

        private static void Report(ResourceUsage usage)
        {
            Debug.WriteLine("RELEVÉ appareils : " + s_deviceCount.ToString() + " dans le fichier, " + s_loadedCount.ToString() + " pilotés");
            Debug.WriteLine("RELEVÉ ordre à tous : " + s_longestOrder.ToString() + " ms au plus");
            Debug.WriteLine("RELEVÉ temps total : " + s_lastStep.ToString() + " ms");
            Debug.WriteLine("RELEVÉ processeur : " + (s_busyTime / s_lastStep).ToString() + " % en moyenne, " + s_peakLoad.ToString() + " % au plus");
            ReportStorage(usage);
        }

        internal static void ReportStorage(ResourceUsage usage)
        {
            long logBytes = GetSize(@"I:\errors.log") + GetSize(@"I:\errors.old.log");
            Debug.WriteLine("RELEVÉ mémoire : " + usage.PeakMemory.ToString() + " octets au plus, sur " + usage.FreeAtStart.ToString()
                + " (" + Percent(usage.PeakMemory, usage.FreeAtStart) + ")");
            Debug.WriteLine("RELEVÉ disque : " + usage.DiskBytes.ToString() + " octets, sur " + DiskBytes.ToString()
                + " (" + Percent(usage.DiskBytes, DiskBytes) + "), dont journal " + logBytes.ToString());

            Check(usage.PeakMemory < usage.FreeAtStart / 2, "plus de la moitié de la mémoire est utilisée");
            Check(usage.DiskBytes < DiskBytes / 2, "plus de la moitié du disque est utilisée");
            Check((logBytes > 0 || s_isHouseTest) && logBytes <= MaxLogBytes, "journal de " + logBytes.ToString() + " octets, " + MaxLogBytes.ToString() + " au plus attendus");
        }

        private static string Percent(long part, long total)
        {
            return (100.0 * part / total).ToString("F1") + " %";
        }

        private static long GetSize(string path)
        {
            return File.Exists(path) ? new FileInfo(path).Length : 0;
        }

        /// <summary>One device out of two is a light. The first two scenarios are the ones that move everything.</summary>
        private static void SaveConfiguration()
        {
            string[] devices = new string[s_deviceCount];
            string[] groups = new string[GroupCount];
            string[] scenarios = new string[ScenarioCount];
            string[] schedules = new string[ScheduleCount];
            string names = "";

            for (int i = 0; i < s_deviceCount; i++)
            {
                devices[i] = "{\"address\":\"" + new DeviceId((ulong)(i + 1)).ToString() + "\",\"name\":\"Device " + i.ToString()
                    + "\",\"type\":\"" + (i % 2 == 0 ? "shutter" : "light") + "\"}";
                names += (i == 0 ? "" : ",") + "\"Device " + i.ToString() + "\"";
            }

            for (int i = 0; i < GroupCount; i++)
            {
                groups[i] = "{\"name\":\"Group " + i.ToString() + "\",\"devices\":[" + names + "]}";
            }

            for (int i = 0; i < ScenarioCount; i++)
            {
                scenarios[i] = "{\"name\":\"" + (i % 2 == 0 ? "Open " : "Close ") + (i / 2 + 1).ToString()
                    + "\",\"actions\":[{\"target\":\"Group " + (i % GroupCount).ToString() + "\",\"do\":\""
                    + (i % 2 == 0 ? "open" : "close") + "\"}]}";
            }

            for (int i = 0; i < ScheduleCount; i++)
            {
                schedules[i] = "{\"name\":\"Schedule " + i.ToString() + "\",\"scenario\":\"" + (i % 2 == 0 ? "Open " : "Close ")
                    + (i / 2 + 1).ToString() + "\",\"at\":\"07:30\"}";
            }

            Save("devices", devices);
            Save("groups", groups);
            Save("scenarios", scenarios);
            Save("schedules", schedules);
            SaveTechnical();
        }

        internal static void SaveTechnical()
        {
            SaveText("technical", "{\"schemaVersion\":1,\"maxDevices\":" + s_maxDevices.ToString()
                + ",\"sendingMode\":\"" + s_sendingMode + "\",\"debug\":" + (s_isDebug ? "true" : "false") + "}");
        }

        internal static void Save(string name, string[] entries)
        {
            StringBuilder text = new("{\"schemaVersion\":1,\"" + name + "\":[");

            for (int i = 0; i < entries.Length; i++)
            {
                text.Append(i == 0 ? "" : ",");
                text.Append(entries[i]);
            }

            text.Append("]}");
            SaveText(name, text.ToString());
        }

        private static void SaveText(string name, string text)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            using FileStream file = new(@"I:\" + name + ".json", FileMode.Create, FileAccess.Write);
            file.Write(bytes, 0, bytes.Length);
        }

        private static void RunScenario(ServiceProvider services, string name)
        {
            Stopwatch time = Stopwatch.StartNew();
            GroupCommandResultDto result = ((IScenarioService)services.GetRequiredService(typeof(IScenarioService))).Run(name);
            s_longestOrder = time.ElapsedMilliseconds > s_longestOrder ? time.ElapsedMilliseconds : s_longestOrder;
            Check(result.IsComplete, "« " + name + " » : " + result.Failures.Length.ToString() + " appareil(s) en échec");
        }

        /// <summary>
        /// Waits for the group of the first devices. Before that, the orders would still leave one by one.
        /// </summary>
        internal static void WaitForGroup(ServiceProvider services, int size)
        {
            Device[] devices = ((IDeviceRepository)services.GetRequiredService(typeof(IDeviceRepository))).GetAll();
            IDeviceGroupBus bus = (IDeviceGroupBus)services.GetRequiredService(typeof(IDeviceBus));
            DeviceId[] ids = new DeviceId[size];

            for (int i = 0; i < ids.Length; i++)
            {
                ids[i] = devices[i].Id;
            }

            // A single device makes no group.
            for (int attempt = 0; ids.Length > 1 && !bus.IsGroupReady(bus.FindGroup(ids)); attempt++)
            {
                Check(attempt < 1200, "groupe toujours incomplet après 120 secondes");
                Thread.Sleep(100);
            }
        }

        internal static void WaitForAll(ServiceProvider services, Position expected)
        {
            IDeviceService service = (IDeviceService)services.GetRequiredService(typeof(IDeviceService));
            Device[] devices = ((IDeviceRepository)services.GetRequiredService(typeof(IDeviceRepository))).GetAll();
            Check(devices.Length == s_loadedCount, devices.Length.ToString() + " appareils chargés, " + s_loadedCount.ToString() + " attendus");
            int arrived = 0;

            for (int attempt = 0; attempt < 1800; attempt++)
            {
                arrived = 0;

                foreach (Device device in devices)
                {
                    DeviceState state = service.GetKnownState(device.Id);
                    arrived += state.HasKnownPosition && state.Position.Equals(expected) ? 1 : 0;
                }

                if (arrived == devices.Length)
                {
                    return;
                }

                // Tells a box that waits from an emulator that froze.
                if (attempt % 100 == 99)
                {
                    Debug.WriteLine("ATTENTE : " + arrived.ToString() + " appareils sur " + devices.Length.ToString() + " à " + expected.ToString());
                }

                Thread.Sleep(100);
            }

            throw new InvalidOperationException(arrived.ToString() + " appareils à " + expected.ToString() + " après 180 secondes");
        }

        private static void ShowStep(string step, Stopwatch time, ResourceMeter meter)
        {
            long end = time.ElapsedMilliseconds;
            ResourceUsage usage = meter.TakeWithoutDisk();
            s_peakLoad = Math.Max(s_peakLoad, usage.PeakLoad);
            s_busyTime += usage.AverageLoad * (end - s_lastStep);
            s_lastStep = end;
            Debug.WriteLine("OK : " + step + ", à " + end.ToString() + " ms. Processeur : " + usage.AverageLoad.ToString()
                + " % en moyenne, " + usage.PeakLoad.ToString() + " % au plus. Attente la plus longue : "
                + usage.LongestDelay.ToString() + " ms");
        }

        internal static void Check(bool condition, string failure)
        {
            if (!condition)
            {
                throw new InvalidOperationException(failure);
            }
        }
    }
}
