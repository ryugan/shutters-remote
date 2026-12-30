using System;
using System.Collections;
using Shutters.Domain;
using Shutters.Domain.Model;
using Shutters.Infrastructure.Dto;

namespace Shutters.Infrastructure
{
    /// <summary>Loads the shutters from a JSON text once, at construction.</summary>
    public class JsonShutterRepository : IShutterRepository
    {
        private readonly IStatusDisplay _display;
        private readonly InMemoryShutterRepository _shutters;

        public JsonShutterRepository(IConfigurationSource source, IStatusDisplay display)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            _display = display ?? throw new ArgumentNullException(nameof(display));
            _shutters = new InMemoryShutterRepository(Load(source.ReadText()));
        }

        public Shutter[] GetAll()
        {
            return _shutters.GetAll();
        }

        public Shutter? FindById(ShutterId id)
        {
            return _shutters.FindById(id);
        }

        public Shutter? FindByName(string name)
        {
            return _shutters.FindByName(name);
        }

        private Shutter[] Load(string? text)
        {
            if (text == null)
            {
                _display.ShowMessage("Configuration absente : aucun volet chargé.");
                return new Shutter[0];
            }

            string? error = TryReadEntries(text, out ArrayList? entries);

            if (entries == null)
            {
                _display.ShowMessage("Configuration illisible, aucun volet chargé : " + error + ".");
                return new Shutter[0];
            }

            return LoadEntries(entries);
        }

        /// <summary>Returns the reason of the failure, or null when the list was read.</summary>
        private static string? TryReadEntries(string text, out ArrayList? entries)
        {
            entries = null;
            string? error = ConfigurationText.TryParse(text, out Hashtable? root);

            if (root == null)
            {
                return error;
            }

            entries = root["shutters"] as ArrayList;

            return entries == null ? "la liste « shutters » est absente" : null;
        }

        private Shutter[] LoadEntries(ArrayList entries)
        {
            Shutter?[] shutters = new Shutter?[entries.Count];

            for (int i = 0; i < shutters.Length; i++)
            {
                string? error = TryConvert(entries[i], out shutters[i]);

                if (error != null)
                {
                    _display.ShowMessage("Volet n° " + (i + 1).ToString() + " refusé : " + error + ".");
                }
            }

            Shutter[] unique = new Shutter[shutters.Length];
            int count = 0;

            for (int i = 0; i < shutters.Length; i++)
            {
                Shutter? shutter = shutters[i];

                if (shutter == null)
                {
                    continue;
                }

                string? error = FindDuplicate(shutter, shutters);

                if (error != null)
                {
                    _display.ShowMessage("Volet n° " + (i + 1).ToString() + " « " + shutter.Name + " » refusé : " + error + ".");
                    continue;
                }

                unique[count++] = shutter;
            }

            Shutter[] loaded = new Shutter[count];
            Array.Copy(unique, loaded, count);

            return loaded;
        }

        private static string? FindDuplicate(Shutter shutter, Shutter?[] shutters)
        {
            foreach (Shutter? other in shutters)
            {
                if (other == null || other == shutter)
                {
                    continue;
                }

                if (other.Id.Equals(shutter.Id))
                {
                    return "adresse en double";
                }

                if (ConfigurationText.AreSameNames(other.Name, shutter.Name))
                {
                    return "nom en double";
                }
            }

            return null;
        }

        /// <summary>Returns the reason of the refusal, or null when the shutter is valid.</summary>
        private static string? TryConvert(object? item, out Shutter? shutter)
        {
            shutter = null;

            if (!(item is Hashtable fields))
            {
                return "ce n'est pas un objet JSON";
            }

            ShutterEntryDto entry = new ShutterEntryDto(fields);

            if (!ShutterId.TryParse(entry.Address, out ShutterId? id))
            {
                return "adresse invalide, attendu 0x suivi de 16 chiffres hexadécimaux non tous nuls, entre guillemets";
            }

            string? nameError = ConfigurationText.FindNameError(entry.Name);

            if (nameError != null)
            {
                return nameError;
            }

            if (entry.HasDescription && !(entry.Description is string))
            {
                return "description invalide, texte attendu";
            }

            Position? favoritePosition = null;

            if (entry.HasFavoritePosition)
            {
                if (!(entry.FavoritePosition is int percent) || percent < Position.MinPercent || percent > Position.MaxPercent)
                {
                    return "favoritePosition invalide, nombre entier de 0 à 100 attendu";
                }

                favoritePosition = new Position(percent);
            }

            shutter = new Shutter(id!, entry.Name!, entry.Description as string ?? "", favoritePosition);
            return null;
        }
    }
}
