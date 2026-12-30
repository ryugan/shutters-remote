using System;
using Shutters.Application.Dto;
using Shutters.Domain;
using Shutters.Domain.Exceptions;
using Shutters.Domain.Model;

namespace Shutters.Application.Implementations
{
    public class ShutterService : IShutterService
    {
        private readonly IShutterBus _bus;
        private readonly object _knownStatesLock = new object();
        private readonly Shutter[] _shutters;
        private readonly ShutterState[] _knownStates;

        private delegate void ShutterOrder(Shutter shutter);

        public ShutterService(IShutterRepository repository, IShutterBus bus)
        {
            if (repository == null)
            {
                throw new ArgumentNullException(nameof(repository));
            }

            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
            _shutters = repository.GetAll();
            _knownStates = new ShutterState[_shutters.Length];

            for (int i = 0; i < _knownStates.Length; i++)
            {
                _knownStates[i] = ShutterState.WithUnknownPosition(ShutterMovement.Unknown);
            }

            _bus.StateChanged += OnStateChanged;
        }

        public void Open(ShutterId id)
        {
            _bus.Open(GetShutter(id).Id);
        }

        public void Close(ShutterId id)
        {
            _bus.Close(GetShutter(id).Id);
        }

        public void Stop(ShutterId id)
        {
            _bus.Stop(GetShutter(id).Id);
        }

        public void GoTo(ShutterId id, Position position)
        {
            GoTo(GetShutter(id), position);
        }

        public void GoToFavorite(ShutterId id)
        {
            Shutter shutter = GetShutter(id);

            if (shutter.FavoritePosition == null)
            {
                throw new InvalidOperationException("Le volet « " + shutter.Name + " » n'a pas de position favorite.");
            }

            GoTo(shutter, shutter.FavoritePosition);
        }

        public GroupCommandResultDto OpenAll()
        {
            return SendToAll(shutter => _bus.Open(shutter.Id));
        }

        public GroupCommandResultDto CloseAll()
        {
            return SendToAll(shutter => _bus.Close(shutter.Id));
        }

        public GroupCommandResultDto StopAll()
        {
            return SendToAll(shutter => _bus.Stop(shutter.Id));
        }

        public GroupCommandResultDto GoToAll(Position position)
        {
            return SendToAll(shutter => GoTo(shutter, position));
        }

        public ShutterState ReadState(ShutterId id)
        {
            return ReadState(GetShutter(id));
        }

        public ShutterState GetKnownState(ShutterId id)
        {
            int index = GetIndex(id);

            lock (_knownStatesLock)
            {
                return _knownStates[index];
            }
        }

        private static ShutterState ToActualState(Shutter shutter, ShutterState motorState)
        {
            return motorState.HasKnownPosition
                ? ShutterState.At(shutter.Calibration.ToActual(motorState.Position), motorState.Movement)
                : motorState;
        }

        private GroupCommandResultDto SendToAll(ShutterOrder order)
        {
            Shutter[] unreachable = new Shutter[_shutters.Length];
            int unreachableCount = 0;

            foreach (Shutter shutter in _shutters)
            {
                try
                {
                    order(shutter);
                }
                catch (ShutterUnreachableException)
                {
                    unreachable[unreachableCount++] = shutter;
                }
            }

            Shutter[] reported = new Shutter[unreachableCount];
            Array.Copy(unreachable, reported, unreachableCount);

            return new GroupCommandResultDto(_shutters.Length, reported);
        }

        private void GoTo(Shutter shutter, Position position)
        {
            // Compared after calibration: two motor positions can share the same rounded real opening.
            ShutterState state = ReadState(shutter);

            if (state.Movement == ShutterMovement.Stopped && state.HasKnownPosition && state.Position.Equals(position))
            {
                return;
            }

            _bus.GoTo(shutter.Id, shutter.Calibration.ToMotor(position));
        }

        private ShutterState ReadState(Shutter shutter)
        {
            return KeepKnownState(shutter, _bus.ReadState(shutter.Id));
        }

        private ShutterState KeepKnownState(Shutter shutter, ShutterState motorState)
        {
            ShutterState state = ToActualState(shutter, motorState);

            lock (_knownStatesLock)
            {
                _knownStates[GetIndex(shutter.Id)] = state;
            }

            return state;
        }

        private void OnStateChanged(object sender, ShutterStateChangedEventArgs e)
        {
            int index = FindIndex(e.ShutterId);

            if (index >= 0)
            {
                KeepKnownState(_shutters[index], e.MotorState);
            }
        }

        private Shutter GetShutter(ShutterId id)
        {
            return _shutters[GetIndex(id)];
        }

        private int GetIndex(ShutterId id)
        {
            int index = FindIndex(id);

            if (index < 0)
            {
                throw new ShutterNotFoundException(id);
            }

            return index;
        }

        private int FindIndex(ShutterId id)
        {
            for (int i = 0; i < _shutters.Length; i++)
            {
                if (_shutters[i].Id.Equals(id))
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
