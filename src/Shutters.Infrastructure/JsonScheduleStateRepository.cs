using System;
using System.Collections;
using System.IO;
using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Infrastructure
{
    /// <summary>
    /// Keeps the state of the schedules in a small file that the box writes itself, only when something changes: the
    /// memory of the device wears out.
    /// </summary>
    public class JsonScheduleStateRepository : IScheduleStateRepository
    {
        private readonly string _path;
        private readonly IStatusDisplay _display;

        public JsonScheduleStateRepository(string path, IStatusDisplay display)
        {
            _path = path ?? throw new ArgumentNullException(nameof(path));
            _display = display ?? throw new ArgumentNullException(nameof(display));
        }

        public ScheduleState Load()
        {
            string? text = new FileConfigurationSource(_path).ReadText();

            if (text == null)
            {
                return new ScheduleState(false, false, DateTime.MinValue);
            }

            // A power cut can happen during the writing.
            if (ConfigurationText.TryParse(text, out Hashtable? root) != null
                || root!["isSuspended"] is not bool isSuspended
                || root["isAway"] is not bool isAway
                || root["lastCheck"] is not string lastCheck
                || !long.TryParse(lastCheck, out long ticks)
                || ticks < DateTime.MinValue.Ticks
                || ticks > DateTime.MaxValue.Ticks)
            {
                _display.ShowMessage(LogLevel.Warning, nameof(JsonScheduleStateRepository), "Attention : l'état des programmations était illisible, passage sur l'état par défaut (programmations actives, maison occupée) pour la continuité de service.");
                return new ScheduleState(false, false, DateTime.MinValue);
            }

            return new ScheduleState(isSuspended, isAway, new DateTime(ticks));
        }

        public void Save(ScheduleState state)
        {
            // The date as a text: a number this long would lose its last digits in JSON.
            string text = "{\"schemaVersion\":1,\"isSuspended\":" + ToJson(state.IsSuspended)
                + ",\"isAway\":" + ToJson(state.IsAway)
                + ",\"lastCheck\":\"" + state.LastCheck.Ticks.ToString() + "\"}";

            try
            {
                File.WriteAllText(_path, text);
            }
            catch (Exception error)
            {
                _display.ShowMessage(LogLevel.Warning, nameof(JsonScheduleStateRepository), "État des programmations non enregistré : " + error.Message);
            }
        }

        private static string ToJson(bool value)
        {
            return value ? "true" : "false";
        }
    }
}
