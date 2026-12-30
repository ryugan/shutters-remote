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
        private readonly int[] _signalCounts;

        public ShutterService(IShutterRepository repository, IShutterBus bus)
        {
            if (repository == null)
            {
                throw new ArgumentNullException(nameof(repository));
            }

            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
            _shutters = repository.GetAll();
            _knownStates = new ShutterState[_shutters.Length];
            _signalCounts = new int[_shutters.Length];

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
                throw new NoFavoritePositionException(shutter);
            }

            GoTo(shutter, shutter.FavoritePosition);
        }

        public void Raise(ShutterId id, MoveStep step)
        {
            Raise(GetShutter(id), step);
        }

        public void Lower(ShutterId id, MoveStep step)
        {
            Lower(GetShutter(id), step);
        }

        public GroupCommandResultDto OpenAll()
        {
            return GroupCommand.Send(_shutters, shutter => _bus.Open(shutter.Id));
        }

        public GroupCommandResultDto CloseAll()
        {
            return GroupCommand.Send(_shutters, shutter => _bus.Close(shutter.Id));
        }

        public GroupCommandResultDto StopAll()
        {
            return GroupCommand.Send(_shutters, shutter => _bus.Stop(shutter.Id));
        }

        public GroupCommandResultDto GoToAll(Position position)
        {
            return GroupCommand.Send(_shutters, shutter => GoTo(shutter, position));
        }

        public GroupCommandResultDto RaiseAll(MoveStep step)
        {
            return GroupCommand.Send(_shutters, shutter => Raise(shutter, step));
        }

        public GroupCommandResultDto LowerAll(MoveStep step)
        {
            return GroupCommand.Send(_shutters, shutter => Lower(shutter, step));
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

        private static Position GetPosition(Shutter shutter, ShutterState state)
        {
            return state.HasKnownPosition ? state.Position : throw new ShutterPositionUnknownException(shutter);
        }

        private void Raise(Shutter shutter, MoveStep step)
        {
            ShutterState state = ReadState(shutter);
            GoTo(shutter, state, GetPosition(shutter, state).Raise(step));
        }

        private void Lower(Shutter shutter, MoveStep step)
        {
            ShutterState state = ReadState(shutter);
            GoTo(shutter, state, GetPosition(shutter, state).Lower(step));
        }

        private void GoTo(Shutter shutter, Position position)
        {
            GoTo(shutter, ReadState(shutter), position);
        }

        private void GoTo(Shutter shutter, ShutterState state, Position position)
        {
            // Compared after calibration: two motor positions can share the same rounded real opening.
            if (state.Movement == ShutterMovement.Stopped && state.HasKnownPosition && state.Position.Equals(position))
            {
                return;
            }

            _bus.GoTo(shutter.Id, shutter.Calibration.ToMotor(position));
        }

        private ShutterState ReadState(Shutter shutter)
        {
            int index = GetIndex(shutter.Id);
            int signalCount;

            lock (_knownStatesLock)
            {
                signalCount = _signalCounts[index];
            }

            ShutterState state = ToActualState(shutter, _bus.ReadState(shutter.Id));

            lock (_knownStatesLock)
            {
                // A state signalled during the reading is at least as recent as the answer.
                if (_signalCounts[index] == signalCount)
                {
                    _knownStates[index] = state;
                }
            }

            return state;
        }

        private void OnStateChanged(object sender, ShutterStateChangedEventArgs e)
        {
            int index = FindIndex(e.ShutterId);

            if (index >= 0)
            {
                ShutterState state = ToActualState(_shutters[index], e.MotorState);

                lock (_knownStatesLock)
                {
                    _knownStates[index] = state;
                    _signalCounts[index]++;
                }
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
