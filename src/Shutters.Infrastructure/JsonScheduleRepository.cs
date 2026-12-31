using System;
using System.Collections;
using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Infrastructure
{
    /// <summary>Loads the schedules from a JSON text once, at construction.</summary>
    public class JsonScheduleRepository : IScheduleRepository
    {
        // In the order of SunEvent.
        private static readonly string[] SunNames = ["dawn", "sunrise", "sunset", "dusk"];

        // In the order of DayOfWeek.
        private static readonly string[] DayNames = ["sun", "mon", "tue", "wed", "thu", "fri", "sat"];

        private readonly IScenarioRepository _scenarios;
        private readonly Location? _location;
        private readonly IStatusDisplay _display;
        private readonly Schedule[] _schedules;

        public JsonScheduleRepository(
            IConfigurationSource source,
            IScenarioRepository scenarios,
            ISettingsRepository settings,
            IStatusDisplay display)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            _scenarios = scenarios ?? throw new ArgumentNullException(nameof(scenarios));
            _location = (settings ?? throw new ArgumentNullException(nameof(settings))).Get().Location;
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

            error = TryReadScheduleTime(fields, out ScheduleTime? time);

            if (time == null)
            {
                return error;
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

            schedule = new Schedule(name!, scenarioName, time, days, random, presence, isEnabled);
            return null;
        }

        /// <summary>Returns the reason of the refusal, or null when the time is read.</summary>
        private string? TryReadScheduleTime(Hashtable fields, out ScheduleTime? time)
        {
            time = null;
            int sunEvent = FindIndex(SunNames, fields["at"] as string);

            if (sunEvent < 0)
            {
                if (!TryReadTime(fields["at"] as string, out int minuteOfDay))
                {
                    return "heure invalide « " + fields["at"] + " », attendu de 00:00 à 23:59, dawn, sunrise, sunset ou dusk";
                }

                if (fields.Contains("offset") || fields.Contains("notBefore") || fields.Contains("notAfter"))
                {
                    return "« offset », « notBefore » et « notAfter » sont réservés aux heures du soleil";
                }

                time = ScheduleTime.At(minuteOfDay);
                return null;
            }

            if (_location == null)
            {
                return "« " + fields["at"] + " » demande la position « location » dans settings.json";
            }

            int offset = 0;

            if (fields.Contains("offset")
                && (!ConfigurationText.TryReadWholeNumber(fields["offset"], out offset)
                    || offset < -ScheduleTime.MaxOffsetMinutes
                    || offset > ScheduleTime.MaxOffsetMinutes))
            {
                string max = ScheduleTime.MaxOffsetMinutes.ToString();
                return "« offset » invalide, nombre entier de -" + max + " à " + max + " attendu";
            }

            int notBefore = 0;
            int notAfter = ScheduleTime.LastMinuteOfDay;

            if ((fields.Contains("notBefore") && !TryReadTime(fields["notBefore"] as string, out notBefore))
                || (fields.Contains("notAfter") && !TryReadTime(fields["notAfter"] as string, out notAfter)))
            {
                return "« notBefore » ou « notAfter » invalide, attendu de 00:00 à 23:59";
            }

            if (notBefore > notAfter)
            {
                return "« notBefore » est après « notAfter »";
            }

            time = ScheduleTime.AtSun((SunEvent)sunEvent, _location, offset, notBefore, notAfter);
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
                int day = FindIndex(DayNames, name as string);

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

        private static int FindIndex(string[] names, string? name)
        {
            for (int i = 0; i < names.Length; i++)
            {
                if (names[i] == name)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
