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
        private readonly IClock _clock;
        private readonly object _knownStatesLock = new();
        private readonly Shutter[] _shutters;
        private readonly ShutterState[] _knownStates;
        private readonly int[] _signalCounts;

        // What the last orders should lead to, under the lock of the known states. Null when nothing is expected.
        private readonly ShutterMove?[] _moves;

        // Tells the moves whose shutter was already asked, under the same lock.
        private readonly bool[] _isMoveRead;

        // Held while an order is sent, so that the move kept is the one of the last order sent. Never taken while a
        // state is received.
        private readonly object _orderLock = new();

        public ShutterService(IShutterRepository repository, IShutterBus bus, IClock clock)
        {
            if (repository == null)
            {
                throw new ArgumentNullException(nameof(repository));
            }

            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _shutters = repository.GetAll();
            _knownStates = new ShutterState[_shutters.Length];
            _signalCounts = new int[_shutters.Length];
            _moves = new ShutterMove?[_shutters.Length];
            _isMoveRead = new bool[_shutters.Length];

            for (int i = 0; i < _knownStates.Length; i++)
            {
                _knownStates[i] = ShutterState.WithUnknownPosition(ShutterMovement.Unknown);
            }

            _bus.StateChanged += OnStateChanged;
        }

        public event ShutterBlockedHandler? ShutterBlocked;

        public void Open(ShutterId id)
        {
            Open(GetShutter(id));
        }

        public void Close(ShutterId id)
        {
            Close(GetShutter(id));
        }

        public void Stop(ShutterId id)
        {
            Stop(GetShutter(id));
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
            return GroupCommand.Send(_shutters, Open);
        }

        public GroupCommandResultDto CloseAll()
        {
            return GroupCommand.Send(_shutters, Close);
        }

        public GroupCommandResultDto StopAll()
        {
            return GroupCommand.Send(_shutters, Stop);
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

        public GroupCommandResultDto ReadSilentShutters(int silenceSeconds)
        {
            return GroupCommand.Send(TakeSilentShutters(silenceSeconds), shutter => ReadState(shutter));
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

        private void Open(Shutter shutter)
        {
            Send(shutter, Position.Open, () => _bus.Open(shutter.Id));
        }

        private void Close(Shutter shutter)
        {
            Send(shutter, Position.Closed, () => _bus.Close(shutter.Id));
        }

        private void Stop(Shutter shutter)
        {
            Send(shutter, null, () => _bus.Stop(shutter.Id));
        }

        /// <summary>
        /// Follows the move once the order is accepted. An order that fails is not followed, and ends the previous one
        /// too: it may have been carried out.
        /// </summary>
        /// <param name="target">Null when the shutter has to stop where it is.</param>
        private void Send(Shutter shutter, Position? target, BusOrder order)
        {
            int index = GetIndex(shutter.Id);

            lock (_orderLock)
            {
                Position? start;

                lock (_knownStatesLock)
                {
                    _moves[index] = null;
                    start = _knownStates[index].HasKnownPosition ? _knownStates[index].Position : null;
                }

                order();

                if (target != null)
                {
                    lock (_knownStatesLock)
                    {
                        _moves[index] = new ShutterMove(start, target, _clock.UtcNow);
                        _isMoveRead[index] = false;
                    }
                }
            }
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

            Send(shutter, position, () => _bus.GoTo(shutter.Id, shutter.Calibration.ToMotor(position)));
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
                ShutterBlockedEventArgs? blocked;

                lock (_knownStatesLock)
                {
                    _knownStates[index] = state;
                    _signalCounts[index]++;
                    blocked = FollowMove(index, state);
                }

                if (blocked != null)
                {
                    ShutterBlocked?.Invoke(this, blocked);
                }
            }
        }

        /// <summary>Each move is given once.</summary>
        private Shutter[] TakeSilentShutters(int silenceSeconds)
        {
            Shutter[] silent = new Shutter[_shutters.Length];
            int count = 0;

            lock (_knownStatesLock)
            {
                for (int i = 0; i < _shutters.Length; i++)
                {
                    ShutterMove? move = _moves[i];

                    if (move != null && !_isMoveRead[i] && move.HasLasted(silenceSeconds, _clock.UtcNow))
                    {
                        _isMoveRead[i] = true;
                        silent[count++] = _shutters[i];
                    }
                }
            }

            Shutter[] taken = new Shutter[count];
            Array.Copy(silent, taken, count);

            return taken;
        }

        /// <summary>Returns null when there is nothing to report. Only with the lock of the known states.</summary>
        private ShutterBlockedEventArgs? FollowMove(int index, ShutterState state)
        {
            ShutterMove? move = _moves[index];

            if (move == null)
            {
                return null;
            }

            ShutterMoveResult result = move.Check(state, _clock.UtcNow);

            if (result == ShutterMoveResult.InProgress)
            {
                return null;
            }

            _moves[index] = null;

            return result == ShutterMoveResult.NeverMoved || result == ShutterMoveResult.StoppedEarly
                ? new ShutterBlockedEventArgs(_shutters[index], move.Target, state.Position, result == ShutterMoveResult.StoppedEarly)
                : null;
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

        private delegate void BusOrder();
    }
}
