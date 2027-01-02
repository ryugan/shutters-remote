using System;
using System.Threading;
using Shutters.Application.Dto;
using Shutters.Domain;
using Shutters.Domain.Exceptions;
using Shutters.Domain.Model;

namespace Shutters.Application.Implementations
{
    public class DeviceService : IDeviceService, IDisposable
    {
        private static readonly GroupCommandResultDto s_nothingDone = new(0, []);

        private readonly IDeviceBus _bus;
        private readonly IClock _clock;

        // Null when each order waits for the previous one.
        private readonly OrderWorkers? _workers;

        // Null when the orders for several devices do not use the groups of the network.
        private readonly IDeviceGroupBus? _groups;
        private readonly object _knownStatesLock = new();
        private readonly Device[] _devices;
        private readonly DeviceIndex _index;
        private readonly DeviceState[] _knownStates;
        private readonly int[] _signalCounts;

        // What the last orders should lead to, under the lock of the known states. Null when nothing is expected.
        private readonly ShutterMove?[] _moves;

        // Tells the moves whose device was already asked, under the same lock.
        private readonly bool[] _isMoveRead;

        // One per device, held while an order is sent, so that the move kept is the one of the last order sent. Never
        // taken while a state is received. Several are always taken in the order of the devices.
        private readonly object[] _orderLocks;

        public DeviceService(IDeviceRepository repository, IDeviceBus bus, IClock clock, GroupSendingOptions? sending = null)
        {
            if (repository == null)
            {
                throw new ArgumentNullException(nameof(repository));
            }

            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            sending ??= new GroupSendingOptions();
            _workers = sending.OrdersAtOnce > 1 ? new OrderWorkers(sending.OrdersAtOnce - 1) : null;
            _groups = sending.UsesGroups ? bus as IDeviceGroupBus : null;
            _devices = repository.GetAll();
            _index = DeviceIndex.Of(_devices);
            _knownStates = new DeviceState[_devices.Length];
            _signalCounts = new int[_devices.Length];
            _moves = new ShutterMove?[_devices.Length];
            _isMoveRead = new bool[_devices.Length];
            _orderLocks = new object[_devices.Length];

            for (int i = 0; i < _knownStates.Length; i++)
            {
                _knownStates[i] = DeviceState.WithUnknownPosition(DeviceMovement.Unknown);
                _orderLocks[i] = new object();
            }

            _bus.StateChanged += OnStateChanged;
        }

        public event ShutterBlockedHandler? ShutterBlocked;

        public void Dispose()
        {
            _workers?.Dispose();
        }

        public void Open(DeviceId id)
        {
            Open(GetIndex(id));
        }

        public void Close(DeviceId id)
        {
            Close(GetIndex(id));
        }

        public void Stop(DeviceId id)
        {
            Stop(GetIndex(id));
        }

        public void GoTo(DeviceId id, Position position)
        {
            GoTo(GetIndex(id), position);
        }

        public void GoToFavorite(DeviceId id)
        {
            GoToFavorite(GetIndex(id));
        }

        public void Raise(DeviceId id, MoveStep step)
        {
            Raise(GetIndex(id), step);
        }

        public void Lower(DeviceId id, MoveStep step)
        {
            Lower(GetIndex(id), step);
        }

        public GroupCommandResultDto OpenAll()
        {
            return SendToEach(_devices, DeviceOrder.Open);
        }

        public GroupCommandResultDto CloseAll()
        {
            return SendToEach(_devices, DeviceOrder.Close);
        }

        public GroupCommandResultDto StopAll()
        {
            return SendToEach(_devices, DeviceOrder.Stop);
        }

        public GroupCommandResultDto GoToAll(Position position)
        {
            return SendToEach(_devices, DeviceOrder.GoTo(position));
        }

        public GroupCommandResultDto RaiseAll(MoveStep step)
        {
            return SendToEach(_devices, DeviceOrder.Raise(step));
        }

        public GroupCommandResultDto LowerAll(MoveStep step)
        {
            return SendToEach(_devices, DeviceOrder.Lower(step));
        }

        public GroupCommandResultDto SendToEach(Device[] devices, DeviceOrder order)
        {
            return Send(Prepare(devices, order));
        }

        public GroupCommandResultDto SendToEach(Device[] devices, DeviceOrder[] orders)
        {
            return Send(Prepare(devices, orders));
        }

        public PreparedCommand Prepare(Device[] devices, DeviceOrder order)
        {
            DeviceOrder[] orders = new DeviceOrder[devices.Length];

            for (int i = 0; i < orders.Length; i++)
            {
                orders[i] = order;
            }

            return Prepare(devices, orders);
        }

        public PreparedCommand Prepare(Device[] devices, DeviceOrder[] orders)
        {
            int[] indexes = new int[devices.Length];

            for (int i = 0; i < indexes.Length; i++)
            {
                indexes[i] = _index.Find(devices[i].Id);
            }

            return new PreparedCommand(devices, orders, indexes, _groups == null ? [] : PrepareGroups(_groups, orders, indexes));
        }

        public GroupCommandResultDto Send(PreparedCommand command)
        {
            bool[] isSent = new bool[command.Devices.Length];
            DeviceErrorException?[] groupErrors = new DeviceErrorException?[isSent.Length];

            foreach (PreparedGroup group in command.Groups)
            {
                // Otherwise its devices are left to be sent one by one.
                if (_groups!.IsGroupReady(group.Number))
                {
                    DeviceErrorException? error = TrySendToGroup(_groups, group);

                    // Nobody confirms the message, and a shutter that did not hear a stop would go on without a word.
                    // Each one is asked too. Stopping twice should change nothing: not tested on hardware.
                    if (group.Order.Type == DeviceOrderType.Stop)
                    {
                        continue;
                    }

                    foreach (int place in group.Places)
                    {
                        isSent[place] = true;
                        groupErrors[place] = error;
                    }
                }
            }

            return GroupCommand.Send(
                command.Devices,
                place =>
                {
                    if (!isSent[place])
                    {
                        int index = command.Indexes[place];
                        Carry(index >= 0 ? index : throw new DeviceNotFoundException(command.Devices[place].Id), command.Orders[place]);
                    }
                    else if (groupErrors[place] != null)
                    {
                        throw groupErrors[place]!;
                    }
                },
                _workers);
        }

        public DeviceState ReadState(DeviceId id)
        {
            return ReadState(GetIndex(id));
        }

        public GroupCommandResultDto ReadSilentDevices(TimeSpan silence)
        {
            Device[] silent = TakeSilentDevices(silence);

            return silent.Length == 0 ? s_nothingDone : GroupCommand.Send(silent, place => ReadState(silent[place].Id));
        }

        public DeviceState GetKnownState(DeviceId id)
        {
            int index = GetIndex(id);

            lock (_knownStatesLock)
            {
                return _knownStates[index];
            }
        }

        private static DeviceState ToActualState(Device device, DeviceState motorState)
        {
            if (!motorState.HasKnownPosition)
            {
                return motorState;
            }

            Position actual = device.ToActual(motorState.Position);

            return actual == motorState.Position ? motorState : DeviceState.At(actual, motorState.Movement);
        }

        private static Position GetPosition(Device device, DeviceState state)
        {
            return state.HasKnownPosition ? state.Position : throw new DevicePositionUnknownException(device);
        }

        private void Carry(int index, DeviceOrder order)
        {
            switch (order.Type)
            {
                case DeviceOrderType.Open:
                    Open(index);
                    break;
                case DeviceOrderType.Close:
                    Close(index);
                    break;
                case DeviceOrderType.Stop:
                    Stop(index);
                    break;
                case DeviceOrderType.GoTo:
                    GoTo(index, order.Position!);
                    break;
                case DeviceOrderType.Raise:
                    Raise(index, order.Step!);
                    break;
                case DeviceOrderType.Lower:
                    Lower(index, order.Step!);
                    break;
                default:
                    GoToFavorite(index);
                    break;
            }
        }

        /// <summary>Finds which devices share the same order and form a group of the network.</summary>
        private PreparedGroup[] PrepareGroups(IDeviceGroupBus groups, DeviceOrder[] orders, int[] indexes)
        {
            bool[] isSeen = new bool[orders.Length];
            PreparedGroup[] found = new PreparedGroup[orders.Length];
            int count = 0;

            for (int first = 0; first < orders.Length; first++)
            {
                if (isSeen[first])
                {
                    continue;
                }

                PreparedGroup? group = PrepareGroup(groups, orders, indexes, first, isSeen);

                if (group != null)
                {
                    found[count++] = group;
                }
            }

            PreparedGroup[] kept = new PreparedGroup[count];
            Array.Copy(found, kept, count);

            return kept;
        }

        /// <summary>Returns null when these devices cannot obey the same message.</summary>
        /// <param name="isSeen">Filled for each device that has the same order as the first one.</param>
        private PreparedGroup? PrepareGroup(IDeviceGroupBus groups, DeviceOrder[] orders, int[] indexes, int first, bool[] isSeen)
        {
            DeviceOrder order = orders[first];
            bool[] isTarget = new bool[_devices.Length];
            int[] places = new int[orders.Length];
            int count = 0;

            for (int place = first; place < orders.Length; place++)
            {
                if (orders[place] == order && indexes[place] >= 0)
                {
                    isSeen[place] = true;
                    isTarget[indexes[place]] = true;
                    places[count++] = place;
                }
            }

            if (count < 2 || order.Type == DeviceOrderType.GoToFavorite || order.Type == DeviceOrderType.Raise || order.Type == DeviceOrderType.Lower)
            {
                return null;
            }

            int[] targets = new int[count];
            DeviceId[] ids = new DeviceId[count];
            Position? motorPosition = null;
            int targetCount = 0;

            for (int i = 0; i < isTarget.Length; i++)
            {
                if (!isTarget[i])
                {
                    continue;
                }

                if (order.Position != null)
                {
                    // Two calibrations can need two motor positions for the same opening.
                    Position own = _devices[i].ToDevice(order.Position);

                    if (motorPosition != null && !own.Equals(motorPosition))
                    {
                        return null;
                    }

                    motorPosition = own;
                }

                ids[targetCount] = _devices[i].Id;
                targets[targetCount++] = i;
            }

            // A device cited twice leaves a hole.
            int number = targetCount == count ? groups.FindGroup(ids) : 0;

            if (number == 0)
            {
                return null;
            }

            int[] kept = new int[count];
            Array.Copy(places, kept, count);

            return new PreparedGroup(number, order, motorPosition, kept, targets);
        }

        /// <summary>
        /// Follows every move, as for a single device. Returns the error of the message, or null when it left. A move is
        /// never sent again one by one: some devices may have heard it.
        /// </summary>
        private DeviceErrorException? TrySendToGroup(IDeviceGroupBus groups, PreparedGroup group)
        {
            DeviceOrder order = group.Order;
            Position?[] starts = new Position?[group.Indexes.Length];
            Position? target = order.Type == DeviceOrderType.Open ? Position.Open
                : order.Type == DeviceOrderType.Close ? Position.Closed : order.Position;
            int lockedCount = 0;

            try
            {
                foreach (int index in group.Indexes)
                {
                    Monitor.Enter(_orderLocks[index]);
                    starts[lockedCount++] = ForgetMove(index);
                }

                groups.SendToGroup(group.Number, order.Type, group.MotorPosition);

                for (int i = 0; i < starts.Length && target != null; i++)
                {
                    FollowMove(group.Indexes[i], starts[i], target);
                }

                return null;
            }
            catch (DeviceErrorException error)
            {
                return error;
            }
            finally
            {
                for (int i = 0; i < lockedCount; i++)
                {
                    Monitor.Exit(_orderLocks[group.Indexes[i]]);
                }
            }
        }

        private void Open(int index)
        {
            Send(index, Position.Open, () => _bus.Open(_devices[index].Id));
        }

        private void Close(int index)
        {
            Send(index, Position.Closed, () => _bus.Close(_devices[index].Id));
        }

        private void Stop(int index)
        {
            Send(index, null, () => _bus.Stop(_devices[index].Id));
        }

        /// <summary>
        /// Follows the move once the order is accepted. An order that fails is not followed, and ends the previous one
        /// too: it may have been carried out.
        /// </summary>
        /// <param name="target">Null when the device has to stop where it is.</param>
        private void Send(int index, Position? target, BusOrder order)
        {
            lock (_orderLocks[index])
            {
                Position? start = ForgetMove(index);

                order();

                if (target != null)
                {
                    FollowMove(index, start, target);
                }
            }
        }

        /// <summary>Ends the previous move, and returns the position known before the new one.</summary>
        private Position? ForgetMove(int index)
        {
            lock (_knownStatesLock)
            {
                _moves[index] = null;

                return _knownStates[index].HasKnownPosition ? _knownStates[index].Position : null;
            }
        }

        private void FollowMove(int index, Position? start, Position target)
        {
            lock (_knownStatesLock)
            {
                _moves[index] = new ShutterMove(start, target, _clock.Uptime);
                _isMoveRead[index] = false;
            }
        }

        private void GoToFavorite(int index)
        {
            Position? favorite = _devices[index].FavoritePosition;

            GoTo(index, favorite ?? throw new NoFavoritePositionException(_devices[index]));
        }

        private void Raise(int index, MoveStep step)
        {
            DeviceState state = ReadState(index);
            GoTo(index, state, GetPosition(_devices[index], state).Raise(step));
        }

        private void Lower(int index, MoveStep step)
        {
            DeviceState state = ReadState(index);
            GoTo(index, state, GetPosition(_devices[index], state).Lower(step));
        }

        private void GoTo(int index, Position position)
        {
            GoTo(index, ReadState(index), position);
        }

        private void GoTo(int index, DeviceState state, Position position)
        {
            // Compared after calibration: two motor positions can share the same rounded real opening.
            if (state.Movement == DeviceMovement.Stopped && state.HasKnownPosition && state.Position.Equals(position))
            {
                return;
            }

            Device device = _devices[index];
            Send(index, position, () => _bus.GoTo(device.Id, device.ToDevice(position)));
        }

        private DeviceState ReadState(int index)
        {
            Device device = _devices[index];
            int signalCount;

            lock (_knownStatesLock)
            {
                signalCount = _signalCounts[index];
            }

            DeviceState state = ToActualState(device, _bus.ReadState(device.Id));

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

        private void OnStateChanged(object sender, DeviceStateChangedEventArgs e)
        {
            int index = _index.Find(e.DeviceId);

            if (index >= 0)
            {
                DeviceState state = ToActualState(_devices[index], e.MotorState);
                ShutterBlockedEventArgs? blocked;

                lock (_knownStatesLock)
                {
                    _knownStates[index] = state;
                    _signalCounts[index]++;
                    blocked = CheckMove(index, state);
                }

                if (blocked != null)
                {
                    ShutterBlocked?.Invoke(this, blocked);
                }
            }
        }

        /// <summary>Each move is given once.</summary>
        private Device[] TakeSilentDevices(TimeSpan silence)
        {
            // Made only when needed: this runs every few seconds, nearly always for nothing.
            Device[]? silent = null;
            int count = 0;

            lock (_knownStatesLock)
            {
                for (int i = 0; i < _devices.Length; i++)
                {
                    ShutterMove? move = _moves[i];

                    if (move != null && !_isMoveRead[i] && move.HasLasted(silence, _clock.Uptime))
                    {
                        _isMoveRead[i] = true;
                        silent = silent == null ? new Device[_devices.Length] : silent;
                        silent[count++] = _devices[i];
                    }
                }
            }

            if (silent == null)
            {
                return [];
            }

            Device[] taken = new Device[count];
            Array.Copy(silent, taken, count);

            return taken;
        }

        /// <summary>Returns null when there is nothing to report. Only with the lock of the known states.</summary>
        private ShutterBlockedEventArgs? CheckMove(int index, DeviceState state)
        {
            ShutterMove? move = _moves[index];

            if (move == null)
            {
                return null;
            }

            ShutterMoveResult result = move.Check(state, _clock.Uptime);

            if (result == ShutterMoveResult.InProgress)
            {
                return null;
            }

            _moves[index] = null;

            // Nothing can hold a light: someone else changed it.
            if (_devices[index] is not Shutter shutter)
            {
                return null;
            }

            return result == ShutterMoveResult.NeverMoved || result == ShutterMoveResult.StoppedEarly
                ? new ShutterBlockedEventArgs(shutter, move.Target, state.Position, result == ShutterMoveResult.StoppedEarly)
                : null;
        }

        private int GetIndex(DeviceId id)
        {
            int index = _index.Find(id);

            if (index < 0)
            {
                throw new DeviceNotFoundException(id);
            }

            return index;
        }

        private delegate void BusOrder();
    }
}
