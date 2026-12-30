using System;
using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Infrastructure
{
    public class InMemoryShutterRepository : IShutterRepository
    {
        private readonly Shutter[] _shutters;

        public InMemoryShutterRepository(Shutter[] shutters)
        {
            _shutters = shutters ?? throw new ArgumentNullException(nameof(shutters));

            foreach (Shutter shutter in shutters)
            {
                if (FindById(shutter.Id) != shutter || FindByName(shutter.Name) != shutter)
                {
                    throw new ArgumentException("Le volet « " + shutter.Name + " » est en double.");
                }
            }
        }

        public Shutter[] GetAll()
        {
            return (Shutter[])_shutters.Clone();
        }

        public Shutter? FindById(ShutterId id)
        {
            foreach (Shutter shutter in _shutters)
            {
                if (shutter.Id.Equals(id))
                {
                    return shutter;
                }
            }

            return null;
        }

        public Shutter? FindByName(string name)
        {
            foreach (Shutter shutter in _shutters)
            {
                if (shutter.Name == name)
                {
                    return shutter;
                }
            }

            return null;
        }
    }
}
