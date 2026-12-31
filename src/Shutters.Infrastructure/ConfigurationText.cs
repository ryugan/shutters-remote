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

        public static bool AreSameNames(string first, string second)
        {
            return first.Trim().ToLower() == second.Trim().ToLower();
        }

        /// <summary>True when another entry of the list has the same name, even if that entry is invalid.</summary>
        public static bool IsNameDuplicated(ArrayList entries, int index)
        {
            string name = (string)((Hashtable)entries[index]!)["name"]!;

            for (int i = 0; i < entries.Count; i++)
            {
                if (i != index
                    && entries[i] is Hashtable other
                    && other["name"] is string otherName
                    && AreSameNames(name, otherName))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
