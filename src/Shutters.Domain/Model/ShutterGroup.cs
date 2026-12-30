using System;

namespace Shutters.Domain.Model
{
    public sealed class ShutterGroup
    {
        public ShutterGroup(string name, Shutter[] shutters)
        {
            if (name == null || name.Trim().Length == 0)
            {
                throw new ArgumentException("Le nom du groupe est vide.");
            }

            if (shutters == null || shutters.Length == 0)
            {
                throw new ArgumentException("Le groupe n'a aucun volet.");
            }

            Name = name;
            Shutters = shutters;
        }

        public string Name { get; }

        public Shutter[] Shutters { get; }
    }
}
