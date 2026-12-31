using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using Microsoft.Extensions.DependencyInjection;
using nanoFramework.Runtime.Native;
using Shutters.Application;
using Shutters.Application.Dto;
using Shutters.Application.Implementations;
using Shutters.Box;
using Shutters.Domain;
using Shutters.Domain.Exceptions;
using Shutters.Domain.Model;
using Shutters.Infrastructure;
using Shutters.Infrastructure.ZigbeeModule;

namespace Shutters.VirtualChip
{
    /// <summary>
    /// The whole chain on an emulated ESP32-S3: real files, real serial port, real wiring. The other end of the wire
    /// is the fake module of scripts/run-on-virtual-chip.ps1, which reads the last line. Never flash it on a device.
    /// </summary>
    public static class Program
    {
        // The last one is a light: 0 is off.
        private const string Devices = @"{""schemaVersion"":1,""devices"":[
            {""address"":""0x00124B0000000001"",""name"":""Bedroom""},
            {""address"":""0x00124B0000000002"",""name"":""Office""},
            {""address"":""0x00124B0000000003"",""name"":""Lamp"",""type"":""light""}]}";

        // A shutter that is nowhere, while two devices of the network are not here.
        private const string FirstDevices = @"{""schemaVersion"":1,""devices"":[
            {""address"":""0x00124B0000000001"",""name"":""Bedroom""},
            {""address"":""0x00124B0000000009"",""name"":""Garage""}]}";

        // The second group holds a single shutter.
        private const string Groups = @"{""schemaVersion"":1,""groups"":[
            {""name"":""Upstairs"",""devices"":[""Bedroom"",""Office""]},
            {""name"":""Study"",""devices"":[""Office""]},
            {""name"":""Ground floor"",""devices"":[""Lamp""]}]}";

        private const string Scenarios = @"{""schemaVersion"":1,""scenarios"":[
            {""name"":""Good morning"",""actions"":[{""target"":""*"",""do"":""open""}]},
            {""name"":""Good night"",""actions"":[{""target"":""*"",""do"":""close""}]},
            {""name"":""One shutter"",""actions"":[{""target"":""Bedroom"",""do"":""goto"",""position"":30}]},
            {""name"":""Shutter and light"",""actions"":[{""target"":[""Bedroom"",""Lamp""],""do"":""close""}]},
            {""name"":""Group of one"",""actions"":[{""target"":""Study"",""do"":""open""}]},
            {""name"":""Group of two"",""actions"":[{""target"":""Upstairs"",""do"":""goto"",""position"":50}]},
            {""name"":""Several groups"",""actions"":[{""target"":[""Study"",""Ground floor""],""do"":""open""}]},
            {""name"":""All but one"",""actions"":[{""target"":""*"",""except"":""Office"",""do"":""goto"",""position"":40}]},
            {""name"":""More light"",""actions"":[{""target"":""*"",""do"":""raise"",""by"":20}]},
            {""name"":""Less light upstairs"",""actions"":[{""target"":""Upstairs"",""do"":""lower"",""by"":20}]},
            {""name"":""Overlapping groups"",""actions"":[{""target"":[""Upstairs"",""Study""],""do"":""lower"",""by"":20}]}]}";

        private const string Schedules = @"{""schemaVersion"":1,""schedules"":[
            {""name"":""Morning"",""scenario"":""Good morning"",""at"":""07:30""}]}";

        private const string Settings = @"{""schemaVersion"":1,""language"":""fr"",""timeZone"":""Europe/Paris""}";

        private const string Technical = @"{""schemaVersion"":1,""debug"":true}";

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
            ShowFreeMemory("au départ");
            IErrorLog errors = CompositionRoot.CreateErrorLog();
            IByteLink link = CompositionRoot.CreateSerialLink();
            Save("settings", Settings);
            Save("technical", Technical);
            CheckNetwork(link, errors);
            Save("devices", Devices);
            Save("groups", Groups);
            Save("scenarios", Scenarios);
            Save("schedules", Schedules);

            // Friday 1 January 2027, 07:00 in Paris.
            Rtc.SetSystemTime(new DateTime(2027, 1, 1, 6, 0, 0));

            ServiceProvider services = CompositionRoot.CreateWithModule(
                link,
                new ZigbeeModuleLinkOptions(),
                new DebugStatusDisplay(new SystemClock()),
                errors,
                new SystemClock(),
                new MoveWatchOptions(),
                new ScheduleWatchOptions(1000));

            WaitForReading(services);
            RunScenario(services, "Good night", 0, 0, 0);
            RunScenario(services, "One shutter", 30, 0, 0);
            RunScenario(services, "Group of one", 30, 100, 0);
            RunScenario(services, "Group of two", 50, 50, 0);
            RunScenario(services, "Several groups", 50, 100, 100);
            RunScenario(services, "Shutter and light", 0, 100, 0);
            RunScenario(services, "More light", 20, 100, 20);
            RunScenario(services, "Less light upstairs", 0, 80, 20);
            RunScenario(services, "All but one", 40, 80, 40);
            RunScenario(services, "Overlapping groups", 20, 60, 40);
            CheckStop(services);
            CheckOppositeOrder(services);
            CheckWallRemote(services);
            CheckPowerCut(services);

            // The schedule leaves 5 seconds later.
            Rtc.SetSystemTime(new DateTime(2027, 1, 1, 6, 29, 55));
            WaitFor(services, "programmation de 07:30", 100, 100, 100);
            DateTime departure = new(2027, 1, 1, 6, 30, 0);
            Check(DateTime.UtcNow >= departure, "les volets se sont ouverts avant 07:30");
            Check(errors.Read().Length == 0, "le journal des erreurs n'est pas vide : " + errors.Read());
            ShowFreeMemory("à la fin");
        }

        /// <summary>
        /// First start with mistakes in the file: the box says who does not answer, then lists the network, so that the
        /// right address can be copied.
        /// </summary>
        private static void CheckNetwork(IByteLink link, IErrorLog errors)
        {
            Save("devices", FirstDevices);
            KeepingDisplay display = new();
            ServiceProvider services = CompositionRoot.CreateWithModule(
                link,
                new ZigbeeModuleLinkOptions(),
                display,
                errors,
                new SystemClock(),
                new MoveWatchOptions(),
                new ScheduleWatchOptions(1000));

            for (int attempt = 0; attempt < 600 && !display.Has("« Garage » n'est pas sur le réseau."); attempt++)
            {
                Thread.Sleep(100);
            }

            Check(display.Has("Appareils qui répondent : 1 sur 2. Sans réponse : « Garage »."), "bilan de démarrage absent");
            Check(display.Has("Recherche terminée, appareils trouvés : 3."), "recherche du réseau incomplète");
            Check(display.Has("Trouvé : 0x00124B0000000002, "), "appareil non déclaré jamais trouvé");
            Check(display.Has("« Garage » n'est pas sur le réseau."), "appareil absent non signalé");
            ((IDisposable)services.GetRequiredService(typeof(ScheduleWatch))).Dispose();
            ((IDisposable)services.GetRequiredService(typeof(MoveWatch))).Dispose();
            ((IDisposable)services.GetRequiredService(typeof(IDeviceBus))).Dispose();
            ((IDisposable)services.GetRequiredService(typeof(ResourceWatch))).Dispose();
            Thread.Sleep(500);
            Debug.WriteLine("OK : bilan de démarrage et recherche du réseau");
        }

        private static void Save(string name, string text)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            using FileStream file = new(@"I:\" + name + ".json", FileMode.Create, FileAccess.Write);
            file.Write(bytes, 0, bytes.Length);
        }

        private static void WaitForReading(ServiceProvider services)
        {
            Device[] all = GetAll(services);
            Check(all.Length == 3, all.Length.ToString() + " volet(s) lu(s) dans le fichier, 3 attendus");

            for (int attempt = 0; attempt < 400; attempt++)
            {
                if (Describe(services).IndexOf('?') < 0)
                {
                    Debug.WriteLine("OK : première lecture, volets à " + Describe(services));
                    return;
                }

                Thread.Sleep(100);
            }

            throw new InvalidOperationException("volets jamais lus : " + Describe(services));
        }

        private static void RunScenario(ServiceProvider services, string name, int bedroom, int office, int lamp)
        {
            GroupCommandResultDto result = ((IScenarioService)services.GetRequiredService(typeof(IScenarioService))).Run(name);
            Check(result.IsComplete, "« " + name + " » : " + result.Failures.Length.ToString() + " volet(s) en échec");
            WaitFor(services, "« " + name + " »", bedroom, office, lamp);
        }

        /// <summary>Stopped on the way, a shutter stays between its start and the position it was going to.</summary>
        private static void CheckStop(ServiceProvider services)
        {
            IDeviceService devices = (IDeviceService)services.GetRequiredService(typeof(IDeviceService));
            DeviceId bedroom = GetAll(services)[0].Id;

            devices.Open(bedroom);
            Thread.Sleep(700);
            devices.Stop(bedroom);
            Thread.Sleep(3000);

            int percent = devices.ReadState(bedroom).Position.Percent;
            Check(percent > 20 && percent < 100, "stop : volet à " + percent.ToString() + " %, attendu entre 20 et 100");
            Debug.WriteLine("OK : stop en route, volets à " + Describe(services));
        }

        /// <summary>The second order arrives while the first one moves the shutter: the last one wins.</summary>
        private static void CheckOppositeOrder(ServiceProvider services)
        {
            IDeviceService devices = (IDeviceService)services.GetRequiredService(typeof(IDeviceService));
            DeviceId bedroom = GetAll(services)[0].Id;

            devices.Open(bedroom);
            Thread.Sleep(500);
            devices.Close(bedroom);
            WaitFor(services, "ordre contraire en route", 0, 60, 40);
        }

        /// <summary>Someone else moves a shutter. The box follows it without having asked for anything.</summary>
        private static void CheckWallRemote(ServiceProvider services)
        {
            Ask("télécommande 1 70");
            WaitFor(services, "télécommande murale", 70, 60, 40);
        }

        /// <summary>
        /// A shutter without power fails alone, and the others of the scenario move. Its power back, it obeys again.
        /// </summary>
        private static void CheckPowerCut(ServiceProvider services)
        {
            IScenarioService scenarios = (IScenarioService)services.GetRequiredService(typeof(IScenarioService));
            DeviceId office = GetAll(services)[1].Id;

            Ask("couper 2");
            WaitForAnswer(services, office, false);
            GroupCommandResultDto result = scenarios.Run("Good night");
            Check(result.Failures.Length == 1, "volet coupé : " + result.Failures.Length.ToString() + " échec(s), 1 attendu");
            Check(result.Failures[0].Device.Name == "Office", "volet coupé : échec de " + result.Failures[0].Device.Name);
            WaitFor(services, "volet coupé pendant « Good night »", 0, 60, 0);

            Ask("rétablir 2");
            WaitForAnswer(services, office, true);
            RunScenario(services, "Good night", 0, 0, 0);
        }

        /// <summary>The script reads this line on the console, and plays the hand of a person.</summary>
        private static void Ask(string action)
        {
            Debug.WriteLine("ACTION : " + action);
        }

        private static void WaitForAnswer(ServiceProvider services, DeviceId id, bool isExpected)
        {
            IDeviceService devices = (IDeviceService)services.GetRequiredService(typeof(IDeviceService));

            for (int attempt = 0; attempt < 50; attempt++)
            {
                bool hasAnswered = true;

                try
                {
                    devices.ReadState(id);
                }
                catch (DeviceCommandException)
                {
                    hasAnswered = false;
                }

                if (hasAnswered == isExpected)
                {
                    return;
                }

                Thread.Sleep(300);
            }

            throw new InvalidOperationException(isExpected ? "l'appareil rétabli ne répond pas" : "l'appareil coupé répond encore");
        }

        private static void WaitFor(ServiceProvider services, string step, int bedroom, int office, int lamp)
        {
            string expected = bedroom.ToString() + " " + office.ToString() + " " + lamp.ToString() + " ";

            for (int attempt = 0; attempt < 400; attempt++)
            {
                if (Describe(services) == expected)
                {
                    Debug.WriteLine("OK : " + step + ", volets à " + expected);
                    return;
                }

                Thread.Sleep(100);
            }

            throw new InvalidOperationException(step + " : volets à " + Describe(services) + "après 40 secondes, attendu " + expected);
        }

        /// <summary>Positions in the order of the file, "?" when unknown.</summary>
        private static string Describe(ServiceProvider services)
        {
            IDeviceService devices = (IDeviceService)services.GetRequiredService(typeof(IDeviceService));
            string positions = "";

            foreach (Device device in GetAll(services))
            {
                DeviceState state = devices.GetKnownState(device.Id);
                positions += (state.HasKnownPosition ? state.Position.Percent.ToString() : "?") + " ";
            }

            return positions;
        }

        private static Device[] GetAll(ServiceProvider services)
        {
            return ((IDeviceRepository)services.GetRequiredService(typeof(IDeviceRepository))).GetAll();
        }

        private static void Check(bool condition, string failure)
        {
            if (!condition)
            {
                throw new InvalidOperationException(failure);
            }
        }

        private static void ShowFreeMemory(string moment)
        {
            Debug.WriteLine("Mémoire libre " + moment + " : " + nanoFramework.Runtime.Native.GC.Run(true).ToString() + " octets");
        }
    }
}
