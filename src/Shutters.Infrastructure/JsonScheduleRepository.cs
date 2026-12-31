using System;
using System.Collections;
using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Infrastructure
{
    /// <summary>Loads the schedules from a JSON text once, at construction.</summary>
    public class JsonScheduleRepository : IScheduleRepository
    {
        // In the order of DayOfWeek.
        private static readonly string[] DayNames = ["sun", "mon", "tue", "wed", "thu", "fri", "sat"];

        private readonly IScenarioRepository _scenarios;
        private readonly IStatusDisplay _display;
        private readonly Schedule[] _schedules;

        public JsonScheduleRepository(IConfigurationSource source, IScenarioRepository scenarios, IStatusDisplay display)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            _scenarios = scenarios ?? throw new ArgumentNullException(nameof(scenarios));
            _display = display ?? throw new ArgumentNullException(nameof(display));
            _schedules = Load(source.ReadText());
        }

        public Schedule[] GetAll()
        {
            return (Schedule[])_schedules.Clone();
        }

        private Schedule[] Load(string? text)
        {
            // These are optional: no file is not a mistake.
            if (text == null)
            {
                return [];
            }

            string? listError = ConfigurationText.TryReadList(text, "schedules", out ArrayList? entries);

            if (entries == null)
            {
                _display.ShowMessage("Programmations illisibles, aucune programmation chargée : " + listError + ".");
                return [];
            }

            Schedule[] schedules = new Schedule[entries.Count];
            int count = 0;

            for (int i = 0; i < entries.Count; i++)
            {
                string? error = TryConvert(entries, i, out Schedule? schedule);

                if (schedule == null)
                {
                    _display.ShowMessage("Programmation n° " + (i + 1).ToString() + " refusée : " + error + ".");
                    continue;
                }

                schedules[count++] = schedule;
            }

            Schedule[] loaded = new Schedule[count];
            Array.Copy(schedules, loaded, count);

            return loaded;
        }

        /// <summary>Returns the reason of the refusal, or null when the schedule is valid.</summary>
        private string? TryConvert(ArrayList entries, int index, out Schedule? schedule)
        {
            schedule = null;

            if (entries[index] is not Hashtable fields)
            {
                return "ce n'est pas un objet JSON";
            }

            string? name = fields["name"] as string;
            string? error = ConfigurationText.FindNameError(name);

            if (error != null)
            {
                return error;
            }

            if (ConfigurationText.IsNameDuplicated(entries, index))
            {
                return "nom en double";
            }

            if (fields["scenario"] is not string scenarioName || _scenarios.FindByName(scenarioName) == null)
            {
                return "scénario inconnu « " + fields["scenario"] + " »";
            }

            if (!TryReadTime(fields["at"] as string, out int minuteOfDay))
            {
                return "heure invalide « " + fields["at"] + " », attendu de 00:00 à 23:59";
            }

            bool[] days = [true, true, true, true, true, true, true];

            if (fields.Contains("days"))
            {
                error = TryReadDays(fields["days"] as ArrayList, days);

                if (error != null)
                {
                    return error;
                }
            }

            int random = 0;

            if (fields.Contains("random")
                && (!ConfigurationText.TryReadWholeNumber(fields["random"], out random)
                    || random < 0
                    || random > Schedule.MaxRandomMinutes))
            {
                return "« random » invalide, nombre entier de 0 à " + Schedule.MaxRandomMinutes.ToString() + " attendu";
            }

            if (!TryReadPresence(fields, out SchedulePresence presence))
            {
                return "« when » invalide « " + fields["when"] + " », valeurs possibles : home, away, always";
            }

            bool isEnabled = true;

            if (fields.Contains("enabled"))
            {
                if (fields["enabled"] is not bool value)
                {
                    return "« enabled » invalide, true ou false attendu";
                }

                isEnabled = value;
            }

            schedule = new Schedule(name!, scenarioName, minuteOfDay, days, random, presence, isEnabled);
            return null;
        }

        /// <summary>Reads "07:30" and nothing else: "7:30" or "07:30:00" may hide a mistake.</summary>
        private static bool TryReadTime(string? text, out int minuteOfDay)
        {
            minuteOfDay = 0;

            if (text == null || text.Length != 5 || text[2] != ':')
            {
                return false;
            }

            foreach (char letter in text.Substring(0, 2) + text.Substring(3, 2))
            {
                if (letter < '0' || letter > '9')
                {
                    return false;
                }
            }

            int hour = int.Parse(text.Substring(0, 2));
            int minute = int.Parse(text.Substring(3, 2));
            minuteOfDay = (hour * 60) + minute;

            return hour < 24 && minute < 60;
        }

        /// <summary>Returns the reason of the refusal, or null when the days are filled in.</summary>
        private static string? TryReadDays(ArrayList? names, bool[] days)
        {
            if (names == null || names.Count == 0)
            {
                return "la liste « days » est absente ou vide";
            }

            Array.Clear(days, 0, days.Length);

            foreach (object? name in names)
            {
                int day = FindDay(name as string);

                if (day < 0)
                {
                    return "jour inconnu « " + name + " », jours possibles : mon, tue, wed, thu, fri, sat, sun";
                }

                days[day] = true;
            }

            return null;
        }

        private static bool TryReadPresence(Hashtable fields, out SchedulePresence presence)
        {
            presence = SchedulePresence.Home;

            if (!fields.Contains("when"))
            {
                return true;
            }

            switch (fields["when"] as string)
            {
                case "home":
                    return true;
                case "away":
                    presence = SchedulePresence.Away;
                    return true;
                case "always":
                    presence = SchedulePresence.Always;
                    return true;
                default:
                    return false;
            }
        }

        private static int FindDay(string? name)
        {
            for (int i = 0; i < DayNames.Length; i++)
            {
                if (DayNames[i] == name)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
