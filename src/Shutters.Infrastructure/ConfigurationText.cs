using System;
using System.Collections;
using System.Text;
using nanoFramework.Json;

namespace Shutters.Infrastructure
{
    /// <summary>Reading rules shared by the configuration files.</summary>
    internal static class ConfigurationText
    {
        // Limit of a device name in Matter, for a later milestone.
        private const int MaxNameBytes = 32;
        private const int SupportedSchemaVersion = 1;
        private const char ByteOrderMark = '\uFEFF';

        /// <summary>The sentence for a value that means nothing: the box goes on, but the trace says with what.</summary>
        /// <param name="setting">Its name in the file, with what was read when it can be shown.</param>
        /// <param name="usedValue">The default value.</param>
        public static string DescribeDefault(string setting, string usedValue, string expected)
        {
            return "Attention : le paramétrage de " + setting + " était inconnu, passage sur la valeur par défaut « " + usedValue
                + " » pour la continuité de service. Attendu : " + expected + ".";
        }

        /// <summary>The same for a whole file.</summary>
        public static string DescribeDefaults(string fileName, string usedValues, string reason)
        {
            return "Attention : " + fileName + " était illisible, passage sur les valeurs par défaut (" + usedValues
                + ") pour la continuité de service : " + reason + ".";
        }

        /// <summary>Returns the reason of the failure, or null when the list was read.</summary>
        public static string? TryReadList(string text, string listName, out ArrayList? entries)
        {
            string? error = TryParse(text, out Hashtable? root);
            entries = root?[listName] as ArrayList;

            if (error != null)
            {
                return error;
            }

            return entries == null ? "la liste « " + listName + " » est absente" : null;
        }

        /// <summary>Returns the reason of the failure, or null when the text was read.</summary>
        public static string? TryParse(string text, out Hashtable? root)
        {
            root = null;
            Hashtable parsed;

            try
            {
                // Read without a type: with one, a single malformed entry makes the whole file unreadable.
                parsed = (Hashtable)JsonConvert.DeserializeObject(text.TrimStart(ByteOrderMark), typeof(Hashtable));
            }
            catch (Exception)
            {
                // The library throws several exception types on malformed text, and none may stop the device.
                return "JSON invalide";
            }

            if (parsed["schemaVersion"] is not int version || version != SupportedSchemaVersion)
            {
                return "schemaVersion absent ou non pris en charge, attendu " + SupportedSchemaVersion.ToString();
            }

            root = parsed;
            return null;
        }

        /// <summary>A number that does not fit in an int becomes the nearest one: the limits are applied afterwards.</summary>
        public static bool TryReadWholeNumber(object? value, out int number)
        {
            if (value is long big)
            {
                number = big > int.MaxValue ? int.MaxValue : big < int.MinValue ? int.MinValue : (int)big;
                return true;
            }

            number = value is int small ? small : 0;
            return value is int;
        }

        /// <summary>Keeps every digit: the times of the sun depend on it.</summary>
        public static bool TryReadNumber(object? value, out double number)
        {
            number = 0;

            if (value is double real)
            {
                number = real;
                return true;
            }

            if (!TryReadWholeNumber(value, out int whole))
            {
                return false;
            }

            number = whole;
            return true;
        }

        public static string? FindNameError(string? name)
        {
            if (name == null || name.Trim().Length == 0)
            {
                return "nom absent ou vide";
            }

            int length = Encoding.UTF8.GetBytes(name).Length;

            return length <= MaxNameBytes
                ? null
                : "nom trop long : " + length.ToString() + " octets, " + MaxNameBytes.ToString()
                    + " au maximum (un accent compte pour 2)";
        }

        /// <summary>Two names that a person would take for the same one give the same text.</summary>
        public static string Normalize(string name)
        {
            return name.Trim().ToLower();
        }

        /// <summary>Tells which entries have the name of another one, even if that other entry is invalid.</summary>
        public static bool[] FindDuplicatedNames(ArrayList entries)
        {
            string[] names = new string[entries.Count];

            for (int i = 0; i < names.Length; i++)
            {
                names[i] = entries[i] is Hashtable fields && fields["name"] is string name ? Normalize(name) : "";
            }

            return FindDuplicates(names);
        }

        /// <summary>Tells the texts given more than once, the first one included. An empty text is a refused device.</summary>
        public static bool[] FindDuplicates(string[] texts)
        {
            bool[] isDuplicate = new bool[texts.Length];
            Hashtable places = [];

            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i].Length == 0)
                {
                    continue;
                }

                if (places.Contains(texts[i]))
                {
                    isDuplicate[(int)places[texts[i]]!] = true;
                    isDuplicate[i] = true;
                }
                else
                {
                    places.Add(texts[i], i);
                }
            }

            return isDuplicate;
        }
    }
}
