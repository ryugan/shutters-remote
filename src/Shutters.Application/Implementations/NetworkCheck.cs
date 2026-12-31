using System;
using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Application.Implementations
{
    /// <summary>
    /// Says at startup which devices answer. When one does not, or when none is configured, it also searches the
    /// network: a device without power and a wrong address look the same otherwise.
    /// </summary>
    public class NetworkCheck : INetworkCheck
    {
        private readonly IDeviceRepository _devices;
        private readonly IDeviceNetwork _network;
        private readonly IStatusDisplay _display;
        private DeviceId[] _silentIds = [];
        private string _lastSummary = "";

        public NetworkCheck(IDeviceRepository devices, IDeviceNetwork network, IStatusDisplay display)
        {
            _devices = devices ?? throw new ArgumentNullException(nameof(devices));
            _network = network ?? throw new ArgumentNullException(nameof(network));
            _display = display ?? throw new ArgumentNullException(nameof(display));
            _network.DevicesRead += OnDevicesRead;
        }

        public void ShowNetwork()
        {
            _display.ShowMessage(LogLevel.Information, nameof(NetworkCheck), "Recherche des appareils du réseau Zigbee.");
            ScanResult result = _network.Scan();

            foreach (FoundDevice found in result.Devices)
            {
                Device? device = Find(found.Id);
                _display.ShowMessage(LogLevel.Information, nameof(NetworkCheck), "Trouvé : " + found.Id.ToString() + ", "
                    + Translate(found.Type) + ", " + (device == null ? "absent de devices.json." : "« " + device.Name + " »."));
            }

            LogLevel level = result.IsComplete ? LogLevel.Information : LogLevel.Warning;
            _display.ShowMessage(level, nameof(NetworkCheck), result.IsComplete
                ? "Recherche terminée, appareils trouvés : " + result.Devices.Length.ToString() + "."
                : "Recherche incomplète, appareils trouvés : " + result.Devices.Length.ToString() + ". Il peut en manquer.");

            foreach (DeviceId id in _silentIds)
            {
                ExplainSilence(id, result);
            }
        }

        /// <summary>The readings come back after each lost link: the same summary twice would only hide the rest.</summary>
        private void OnDevicesRead(object sender, DevicesReadEventArgs e)
        {
            string summary = Summarize(e.SilentIds);

            if (summary == _lastSummary)
            {
                return;
            }

            _lastSummary = summary;
            _silentIds = e.SilentIds;
            _display.ShowMessage(e.SilentIds.Length == 0 ? LogLevel.Information : LogLevel.Warning, nameof(NetworkCheck), summary);

            if (e.SilentIds.Length > 0 || _devices.GetAll().Length == 0)
            {
                ShowNetwork();
            }
        }

        private string Summarize(DeviceId[] silentIds)
        {
            int count = _devices.GetAll().Length;

            if (count == 0)
            {
                return "Aucun appareil dans devices.json.";
            }

            string summary = "Appareils qui répondent : " + (count - silentIds.Length).ToString() + " sur " + count.ToString() + ".";

            if (silentIds.Length == 0)
            {
                return summary;
            }

            if (silentIds.Length == count && count > 1)
            {
                return summary + " Vérifiez que le boîtier est dans le réseau de la maison et assez près des appareils,"
                    + " puis que le courant n'est pas coupé.";
            }

            summary += " Sans réponse : ";

            for (int i = 0; i < silentIds.Length; i++)
            {
                summary += (i == 0 ? "" : ", ") + "« " + GetName(silentIds[i]) + " »";
            }

            return summary + ".";
        }

        private void ExplainSilence(DeviceId id, ScanResult result)
        {
            foreach (FoundDevice found in result.Devices)
            {
                if (found.Id.Equals(id))
                {
                    _display.ShowMessage(LogLevel.Warning, nameof(NetworkCheck), "« " + GetName(id) + " » est connu du réseau"
                        + " mais ne répond pas : il est trop loin, ou son courant vient d'être coupé.");
                    return;
                }
            }

            if (result.IsComplete)
            {
                _display.ShowMessage(LogLevel.Warning, nameof(NetworkCheck), "« " + GetName(id) + " » n'est pas sur le réseau."
                    + " Vérifiez son courant, puis son adresse " + id.ToString() + " dans devices.json.");
            }
        }

        private string GetName(DeviceId id)
        {
            return Find(id)?.Name ?? id.ToString();
        }

        private Device? Find(DeviceId id)
        {
            foreach (Device device in _devices.GetAll())
            {
                if (device.Id.Equals(id))
                {
                    return device;
                }
            }

            return null;
        }

        private static string Translate(string type)
        {
            switch (type)
            {
                case "shutter":
                    return "volet";
                case "light":
                    return "lampe";
                default:
                    return "autre appareil, non piloté";
            }
        }
    }
}
