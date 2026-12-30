using System;
using System.Collections;
using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Infrastructure
{
    /// <summary>
    /// Loads the groups from the same text as the shutters, once, at construction.
    /// An unreadable text is reported by <see cref="JsonShutterRepository"/>, not here.
    /// </summary>
    public class JsonShutterGroupRepository : IShutterGroupRepository
    {
        private readonly IShutterRepository _shutters;
        private readonly IStatusDisplay _display;
        private readonly ShutterGroup[] _groups;

        public JsonShutterGroupRepository(IConfigurationSource source, IShutterRepository shutters, IStatusDisplay display)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            _shutters = shutters ?? throw new ArgumentNullException(nameof(shutters));
            _display = display ?? throw new ArgumentNullException(nameof(display));
            _groups = Load(source.ReadText());
        }

        public ShutterGroup[] GetAll()
        {
            return (ShutterGroup[])_groups.Clone();
        }

        public ShutterGroup? FindByName(string name)
        {
            foreach (ShutterGroup group in _groups)
            {
                if (group.Name == name)
                {
                    return group;
                }
            }

            return null;
        }

        private ShutterGroup[] Load(string? text)
        {
            if (text == null || ConfigurationText.TryParse(text, out Hashtable? root) != null || !root!.Contains("groups"))
            {
                return new ShutterGroup[0];
            }

            if (!(root["groups"] is ArrayList entries))
            {
                _display.ShowMessage("Groupes ignorés : « groups » n'est pas une liste.");
                return new ShutterGroup[0];
            }

            ShutterGroup[] groups = new ShutterGroup[entries.Count];
            int count = 0;

            for (int i = 0; i < entries.Count; i++)
            {
                string? error = TryConvert(entries, i, out ShutterGroup? group);

                if (group == null)
                {
                    _display.ShowMessage("Groupe n° " + (i + 1).ToString() + " refusé : " + error + ".");
                    continue;
                }

                groups[count++] = group;
            }

            ShutterGroup[] loaded = new ShutterGroup[count];
            Array.Copy(groups, loaded, count);

            return loaded;
        }

        /// <summary>Returns the reason of the refusal, or null when the group is valid.</summary>
        private string? TryConvert(ArrayList entries, int index, out ShutterGroup? group)
        {
            group = null;

            if (!(entries[index] is Hashtable fields))
            {
                return "ce n'est pas un objet JSON";
            }

            string? name = fields["name"] as string;
            string? error = ConfigurationText.FindNameError(name) ?? FindConflict(name!);

            if (error != null)
            {
                return error;
            }

            if (ConfigurationText.IsNameDuplicated(entries, index))
            {
                return "nom en double";
            }

            if (!(fields["shutters"] is ArrayList names) || names.Count == 0)
            {
                return "la liste « shutters » est absente ou vide";
            }

            Shutter[] members = new Shutter[names.Count];

            for (int i = 0; i < members.Length; i++)
            {
                Shutter? shutter = names[i] is string shutterName ? _shutters.FindByName(shutterName) : null;

                if (shutter == null)
                {
                    return "volet inconnu « " + names[i] + " »";
                }

                if (Array.IndexOf(members, shutter) >= 0)
                {
                    return "volet cité deux fois « " + shutter.Name + " »";
                }

                members[i] = shutter;
            }

            group = new ShutterGroup(name!, members);
            return null;
        }

        private string? FindConflict(string name)
        {
            if (name.Trim() == "*")
            {
                return "« * » est réservé";
            }

            foreach (Shutter shutter in _shutters.GetAll())
            {
                if (ConfigurationText.AreSameNames(shutter.Name, name))
                {
                    return "ce nom est déjà celui d'un volet";
                }
            }

            return null;
        }
    }
}
