using System;
using System.Collections;
using System.Threading;
using Shutters.Domain;
using Shutters.Domain.Exceptions;
using Shutters.Domain.Model;

namespace Shutters.Infrastructure.ZigbeeModule
{
    /// <summary>
    /// Drives the devices through the Zigbee module. One thread reads the link and never sends a request, since it
    /// is the only one that can receive the answer. Another keeps the dialogue open and reads the devices again
    /// after a restart. A subscriber to <see cref="StateChanged"/> must not call the bus.
    /// </summary>
    public sealed class UartDeviceBus : IDeviceBus, IDeviceGroupBus, IDeviceNetwork, IDisposable
    {
        private const string ProtocolVersion = "1";
        private const int MaxRequestNumber = 255;
        private const int ScanStep = 200;

        private readonly IByteLink _link;
        private readonly IStatusDisplay _display;
        private readonly IErrorLog _errors;
        private readonly ZigbeeModuleLinkOptions _options;
        private readonly DeviceId[] _ids;
        private readonly DeviceIndex _index;
        private readonly DeviceState?[] _lastStates;

        // Devices that failed since the last word from any of them.
        private readonly bool[] _isUnreachable;
        private int _unreachableCount;

        // Null when the groups of the network are not used.
        private readonly ZigbeeGroups? _groups;

        // Each request keeps its slot from the sending to the answer. At each slot, its request and its signal.
        private readonly RequestWindow _window;
        private readonly ZigbeeModuleRequest?[] _pending;
        private readonly AutoResetEvent[] _replied;
        private readonly object _writeLock = new();
        private bool _isWriteErrorReported;
        private readonly AutoResetEvent _wake = new(false);

        // Protects the fields below, shared by the threads. Never held while waiting.
        private readonly object _stateLock = new();
        private NetworkScan? _scan;
        private bool _isReady;
        private bool _hasNetwork;
        private bool _mustReadAll = true;
        private bool _isDisposed;
        private int _lastNumber;
        private int _helloCount;

        // Once per silence: when the module is not there, opening again and again would change nothing.
        private bool _isLinkOpenedAgain;
        private string _lastReport = "";

        /// <param name="requestsAtOnce">Requests that wait for their answer together. Beyond 1, not tested on hardware.</param>
        /// <param name="groups">Null when the groups of the network are not used.</param>
        public UartDeviceBus(
            IByteLink link,
            IDeviceRepository devices,
            IStatusDisplay display,
            IErrorLog errors,
            ZigbeeModuleLinkOptions options,
            int requestsAtOnce = 1,
            ZigbeeGroups? groups = null)
        {
            if (devices == null)
            {
                throw new ArgumentNullException(nameof(devices));
            }

            _link = link ?? throw new ArgumentNullException(nameof(link));
            _display = display ?? throw new ArgumentNullException(nameof(display));
            _errors = errors ?? throw new ArgumentNullException(nameof(errors));
            _options = options ?? throw new ArgumentNullException(nameof(options));

            Device[] configured = devices.GetAll();
            _ids = new DeviceId[configured.Length];
            _lastStates = new DeviceState?[configured.Length];
            _isUnreachable = new bool[configured.Length];

            for (int i = 0; i < _ids.Length; i++)
            {
                _ids[i] = configured[i].Id;
            }

            _index = new DeviceIndex(_ids);
            _groups = groups;
            _window = new RequestWindow(requestsAtOnce);
            _pending = new ZigbeeModuleRequest?[requestsAtOnce];
            _replied = new AutoResetEvent[requestsAtOnce];

            for (int i = 0; i < _replied.Length; i++)
            {
                _replied[i] = new AutoResetEvent(false);
            }
        }

        public event DeviceStateChangedHandler? StateChanged;

        public event DevicesReadHandler? DevicesRead;

        /// <summary>Call it once, after subscribing to <see cref="StateChanged"/>.</summary>
        public void Start()
        {
            new Thread(ReadLink).Start();
            new Thread(KeepDialogueOpen).Start();
        }

        public void Dispose()
        {
            _isDisposed = true;
            _wake.Set();
        }

        public void Open(DeviceId id)
        {
            ExecuteForUser("OPEN", "OK", id);
        }

        public void Close(DeviceId id)
        {
            ExecuteForUser("CLOSE", "OK", id);
        }

        public void Stop(DeviceId id)
        {
            ExecuteForUser("STOP", "OK", id);
        }

        public void GoTo(DeviceId id, Position motorPosition)
        {
            ExecuteForUser("GOTO", "OK", id, " " + motorPosition.Percent.ToString());
        }

        public DeviceState ReadState(DeviceId id)
        {
            ExecuteForUser("READ", "VALUE", id);

            // Kept by the reading thread, which may already have received something newer than the answer.
            lock (_stateLock)
            {
                int index = _index.Find(id);
                DeviceState? state = index < 0 ? null : _lastStates[index];

                return state ?? DeviceState.WithUnknownPosition(DeviceMovement.Unknown);
            }
        }

        public int FindGroup(DeviceId[] ids)
        {
            ZigbeeGroup? group = _groups?.Find(ids);

            return group == null ? 0 : group.Number;
        }

        public bool IsGroupReady(int group)
        {
            ZigbeeGroup? found = _groups?.FindByNumber(group);

            return found != null && found.IsConfirmed;
        }

        public void SendToGroup(int group, DeviceOrderType type, Position? motorPosition)
        {
            ZigbeeGroup target = _groups?.FindByNumber(group) ?? throw new ArgumentOutOfRangeException(nameof(group));

            switch (type)
            {
                case DeviceOrderType.Open:
                    ExecuteForGroup("GOPEN", target);
                    break;
                case DeviceOrderType.Close:
                    ExecuteForGroup("GCLOSE", target);
                    break;
                case DeviceOrderType.Stop:
                    ExecuteForGroup("GSTOP", target);
                    break;
                case DeviceOrderType.GoTo:
                    ExecuteForGroup("GGOTO", target, " " + motorPosition!.Percent.ToString());
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(type));
            }
        }

        /// <summary>
        /// Orders still go through while the module searches. One caller at a time: a second one takes the place of the
        /// first, which then ends as incomplete.
        /// </summary>
        public ScanResult Scan()
        {
            NetworkScan scan = new();
            int slot = _window.Enter();

            try
            {
                _scan = scan;

                if (!_isReady)
                {
                    return scan.GetResult();
                }

                ZigbeeModuleRequest request = Send(slot, "SCAN", "OK", "", null, _options.ReplyTimeout);

                if (!request.HasReply || request.IsRefused)
                {
                    return scan.GetResult();
                }
            }
            finally
            {
                _window.Leave(slot);
            }

            for (int waited = 0; waited < _options.ScanTimeout && _isReady && !_isDisposed; waited += ScanStep)
            {
                if (scan.WaitEnd(ScanStep))
                {
                    break;
                }
            }

            return scan.GetResult();
        }

        /// <summary>
        /// Tells one silent device from a radio that reaches none. The first readings after a start do not come
        /// here: the module answers them before it knows the motors.
        /// </summary>
        private void ExecuteForUser(string type, string replyType, DeviceId id, string argument = "")
        {
            try
            {
                Execute(type, replyType, id, argument);
            }
            catch (DeviceCommandException error)
            {
                if (error.Code == ErrorCode.DeviceUnreachable && IsNoneReachableAfter(id))
                {
                    throw new DeviceCommandException(ErrorCode.NoDeviceReachable, id);
                }

                throw;
            }
        }

        private bool IsNoneReachableAfter(DeviceId id)
        {
            lock (_stateLock)
            {
                int index = _index.Find(id);

                if (index >= 0 && !_isUnreachable[index])
                {
                    _isUnreachable[index] = true;
                    _unreachableCount++;
                }

                // With a single device, nothing tells the radio from the device.
                return _unreachableCount == _isUnreachable.Length && _isUnreachable.Length > 1;
            }
        }

        /// <summary>A device was heard, so the radio works. Only with the state lock.</summary>
        private void ForgetUnreachable()
        {
            if (_unreachableCount > 0)
            {
                Array.Clear(_isUnreachable, 0, _isUnreachable.Length);
                _unreachableCount = 0;
            }
        }

        private void Execute(string type, string replyType, DeviceId id, string argument = "")
        {
            Execute(type, replyType, id.Digits + argument, id, id);
        }

        private void ExecuteForGroup(string type, ZigbeeGroup group, string argument = "")
        {
            try
            {
                Execute(type, "OK", group.Digits + argument, null, group.Members[0]);
            }
            catch (DeviceCommandException error)
            {
                // Said here, because the caller of a stop goes on with each device.
                _display.ShowMessage(
                    LogLevel.Warning,
                    nameof(UartDeviceBus),
                    "Message " + type + " au groupe Zigbee " + group.Digits + " non confirmé par le module : " + error.Message);
                throw;
            }
        }

        /// <param name="answering">The device whose word is the answer. Null when the module answers by itself.</param>
        /// <param name="named">The device that an error names.</param>
        private void Execute(string type, string replyType, string arguments, DeviceId? answering, DeviceId named)
        {
            ZigbeeModuleRequest request;
            int slot = _window.Enter();
            bool isAlone = false;

            try
            {
                if (!_isReady)
                {
                    throw new DeviceCommandException(ErrorCode.ModuleUnreachable, named);
                }

                int helloCount = _helloCount;
                request = Send(slot, type, replyType, arguments, answering, _options.ReplyTimeout);

                if (!request.HasReply)
                {
                    _window.BecomeAlone(slot);
                    isAlone = true;

                    // Never sent again: carried out late, it could contradict the wall remote. The module says
                    // whether it is still there, so that the next devices of a group do not wait for nothing. Once is
                    // enough for the requests lost together.
                    bool isModuleThere = _helloCount == helloCount ? TryHello() : _isReady;

                    // The module may have restarted without being heard. A lost reading does not ask for all of them
                    // again, or a bad link would never stop reading. Nor does a lost MEMBER, sent after the readings.
                    if (type != "READ" && type != "MEMBER")
                    {
                        AskToReadAll();
                    }

                    _wake.Set();

                    throw new DeviceCommandException(
                        isModuleThere ? ErrorCode.DeviceUnreachable : ErrorCode.ModuleUnreachable,
                        named);
                }
            }
            finally
            {
                if (isAlone)
                {
                    _window.LeaveAlone();
                }
                else
                {
                    _window.Leave(slot);
                }
            }

            if (request.IsRefused)
            {
                throw new DeviceCommandException(request.Error, named);
            }
        }

        /// <summary>Only alone in the window: a HELLO cancels every other request.</summary>
        private bool TryHello()
        {
            lock (_stateLock)
            {
                _isReady = false;
                _helloCount++;
            }

            ZigbeeModuleRequest request = Send(0, "HELLO", "READY", ProtocolVersion, null, _options.HelloTimeout);

            if (_isReady)
            {
                _isLinkOpenedAgain = false;
                return true;
            }

            if (!request.HasReply)
            {
                Report(LogLevel.Warning, "Module Zigbee : pas de réponse.");
                OpenLinkAgain();
            }

            AskToReadAll();
            return false;
        }

        /// <summary>
        /// The buffer of the serial port can lose count of its bytes, and everything is then late without end. Only a
        /// port opened again starts from nothing.
        /// </summary>
        private void OpenLinkAgain()
        {
            if (!_isLinkOpenedAgain)
            {
                _isLinkOpenedAgain = true;
                _link.Close();
            }
        }

        private void AskToReadAll()
        {
            lock (_stateLock)
            {
                _mustReadAll = true;
            }
        }

        /// <summary>Only by the owner of the slot.</summary>
        private ZigbeeModuleRequest Send(int slot, string type, string replyType, string arguments, DeviceId? id, int timeout)
        {
            ZigbeeModuleRequest request;

            lock (_stateLock)
            {
                request = new ZigbeeModuleRequest(TakeNumber(), replyType, id);
                _replied[slot].Reset();
                _pending[slot] = request;
            }

            string content = (type + " " + request.Number.ToString() + " " + arguments).TrimEnd(' ');
            ShowDetail("Envoyé : ", content);
            byte[] frame = ZigbeeModuleFrame.Encode(content);

            try
            {
                lock (_writeLock)
                {
                    _link.Write(frame);
                    _isWriteErrorReported = false;
                }

                _replied[slot].WaitOne(timeout, false);
            }
            catch (Exception error)
            {
                // A serial port throws several types when the cable or the module is missing: the caller sees a silence.
                ReportWriteError(error);
            }

            lock (_stateLock)
            {
                _pending[slot] = null;
            }

            return request;
        }

        /// <summary>Once, until a sending succeeds.</summary>
        private void ReportWriteError(Exception error)
        {
            lock (_writeLock)
            {
                if (_isWriteErrorReported)
                {
                    return;
                }

                _isWriteErrorReported = true;
            }

            _display.ShowMessage(LogLevel.Error, nameof(UartDeviceBus), "Envoi au module Zigbee en erreur : " + error.Message);
        }

        /// <summary>Skips the numbers that still wait for their answer. Only with the state lock.</summary>
        private int TakeNumber()
        {
            do
            {
                _lastNumber = _lastNumber == MaxRequestNumber ? 1 : _lastNumber + 1;
            }
            while (FindPending(_lastNumber) >= 0);

            return _lastNumber;
        }

        /// <summary>Returns the slot of the request, or -1 when it no longer waits. Only with the state lock.</summary>
        private int FindPending(int number)
        {
            for (int i = 0; i < _pending.Length; i++)
            {
                ZigbeeModuleRequest? request = _pending[i];

                if (request != null && request.Number == number)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>Wakes the thread that waits for this answer. Only with the state lock.</summary>
        private void EndPending(int slot)
        {
            _pending[slot] = null;
            _replied[slot].Set();
        }

        private void KeepDialogueOpen()
        {
            while (!_isDisposed)
            {
                try
                {
                    KeepDialogueOpenOnce();
                }
                catch (Exception error)
                {
                    // Without this thread, the module would never be found again.
                    _errors.Record(nameof(UartDeviceBus), error);
                    _wake.WaitOne(_options.RetryDelay, false);
                }
            }
        }

        private void KeepDialogueOpenOnce()
        {
            if (!_isReady)
            {
                _window.EnterAlone();

                try
                {
                    if (!_isReady)
                    {
                        TryHello();
                    }
                }
                finally
                {
                    _window.LeaveAlone();
                }
            }

            if (!_isReady)
            {
                _wake.WaitOne(_options.RetryDelay, false);
            }
            else if (TakeMustReadAll())
            {
                ReadAll();
                JoinGroups();
            }
            else
            {
                _wake.WaitOne();
            }
        }

        private bool TakeMustReadAll()
        {
            lock (_stateLock)
            {
                bool mustReadAll = _mustReadAll && _hasNetwork;

                if (mustReadAll)
                {
                    _mustReadAll = false;
                }

                return mustReadAll;
            }
        }

        private void ReadAll()
        {
            DeviceId[] silentIds = ReadEach(_ids);

            if (silentIds.Length > 0 && !IsReadingOutdated())
            {
                _wake.WaitOne(_options.SilentDeviceDelay, false);
                silentIds = ReadEach(silentIds);
            }

            if (!IsReadingOutdated())
            {
                DevicesRead?.Invoke(this, new DevicesReadEventArgs(silentIds));
            }
        }

        /// <summary>
        /// Asks each device to join its groups. A group that a device cannot join is not used: its devices are still
        /// driven one by one.
        /// </summary>
        private void JoinGroups()
        {
            if (_groups == null)
            {
                return;
            }

            foreach (ZigbeeGroup group in _groups.GetAll())
            {
                if (group.IsConfirmed)
                {
                    continue;
                }

                foreach (DeviceId id in group.Members)
                {
                    if (IsReadingOutdated())
                    {
                        return;
                    }

                    try
                    {
                        Execute("MEMBER", "OK", id, " " + group.Digits);
                    }
                    catch (DeviceCommandException error)
                    {
                        Report(LogLevel.Warning, "Groupe Zigbee " + group.Digits + " non utilisé : l'appareil " + id.ToString()
                            + " ne l'a pas rejoint, code " + ((int)error.Code).ToString() + ".");
                        break;
                    }

                    if (id == group.Members[group.Members.Length - 1])
                    {
                        ConfirmGroup(group);
                    }
                }

                if (group.IsConfirmed)
                {
                    Report(LogLevel.Information, "Groupe Zigbee " + group.Digits + " prêt : " + group.Members.Length.ToString() + " appareils.");
                }
            }
        }

        /// <summary>Not when the module or the network has just changed: the members are then asked again.</summary>
        private void ConfirmGroup(ZigbeeGroup group)
        {
            lock (_stateLock)
            {
                group.IsConfirmed = !IsReadingOutdated();
            }
        }

        /// <summary>The devices may have lost their groups. Only with the state lock.</summary>
        private void ForgetGroups()
        {
            if (_groups == null)
            {
                return;
            }

            foreach (ZigbeeGroup group in _groups.GetAll())
            {
                group.IsConfirmed = false;
            }
        }

        private bool IsReadingOutdated()
        {
            return _isDisposed || !_isReady || _mustReadAll;
        }

        /// <summary>Returns the devices that did not answer.</summary>
        private DeviceId[] ReadEach(DeviceId[] ids)
        {
            ArrayList silent = new();

            foreach (DeviceId id in ids)
            {
                if (IsReadingOutdated())
                {
                    break;
                }

                try
                {
                    Execute("READ", "VALUE", id);
                }
                catch (DeviceCommandException)
                {
                    // The module watches this device anyway, and will signal its state once it has it.
                    silent.Add(id);
                }
            }

            DeviceId[] silentIds = new DeviceId[silent.Count];

            for (int i = 0; i < silentIds.Length; i++)
            {
                silentIds[i] = (DeviceId)silent[i];
            }

            return silentIds;
        }

        private void ReadLink()
        {
            ZigbeeModuleFrameReader reader = new();
            byte[] buffer = new byte[ZigbeeModuleFrame.MaxLength];
            int meaninglessCount = 0;
            int reportedCount = 0;
            bool isErrorReported = false;

            while (!_isDisposed)
            {
                try
                {
                    int count = _link.Read(buffer);
                    isErrorReported = false;

                    for (int i = 0; i < count; i++)
                    {
                        string? content = reader.Add(buffer[i]);

                        if (content != null)
                        {
                            ShowDetail("Reçu : ", content);
                            meaninglessCount += TryHandleOrRecord(content.Split(' ')) ? 0 : 1;
                        }
                    }

                    int ignoredCount = reader.IgnoredCount + meaninglessCount;

                    if (ignoredCount != reportedCount)
                    {
                        reportedCount = ignoredCount;
                        _display.ShowMessage(LogLevel.Warning, nameof(UartDeviceBus), "Trames ignorées : " + ignoredCount.ToString() + ".");
                    }
                }
                catch (Exception error)
                {
                    // This thread has to survive an unplugged cable, or nothing would ever be received again.
                    if (!isErrorReported)
                    {
                        isErrorReported = true;
                        _display.ShowMessage(LogLevel.Error, nameof(UartDeviceBus), "Liaison avec le module Zigbee en erreur : " + error.Message);
                    }

                    Thread.Sleep(_options.RetryDelay);
                }
            }
        }

        /// <summary>A bug is recorded here, so that it is not taken for a problem of the wire.</summary>
        private bool TryHandleOrRecord(string[] fields)
        {
            try
            {
                return TryHandle(fields);
            }
            catch (Exception error)
            {
                _errors.Record(nameof(UartDeviceBus), error);
                return true;
            }
        }

        /// <summary>Returns false when the frame does not respect the protocol.</summary>
        private bool TryHandle(string[] fields)
        {
            switch (fields[0])
            {
                case "BOOT":
                    return fields.Length == 1 && HandleBoot();
                case "NET":
                    return fields.Length == 2 && ZigbeeModuleFields.IsNetwork(fields[1]) && HandleNetwork(fields[1]);
                case "STATE":
                    return fields.Length == 4 && TryHandleState(fields);
                case "FOUND":
                    return fields.Length == 3 && TryHandleFound(fields);
                case "READY":
                    return fields.Length == 4 && TryHandleReady(fields);
                case "OK":
                    return fields.Length == 2 && TryHandleReply(fields, null);
                case "VALUE":
                    return fields.Length == 4
                        && ZigbeeModuleFields.TryReadState(fields[2], fields[3], out DeviceState? state)
                        && TryHandleReply(fields, state);
                case "ERR":
                    return (fields.Length == 3 || fields.Length == 4) && TryHandleReply(fields, null);
                default:
                    // A later version may add types.
                    return true;
            }
        }

        private bool HandleBoot()
        {
            lock (_stateLock)
            {
                _isReady = false;
                _mustReadAll = true;
                ForgetUnreachable();
                ForgetGroups();

                // A module that has just started still has to read the HELLO that is waiting for it.
                for (int i = 0; i < _pending.Length; i++)
                {
                    ZigbeeModuleRequest? request = _pending[i];

                    if (request != null && request.ReplyType != "READY")
                    {
                        EndPending(i);
                    }
                }
            }

            _wake.Set();
            return true;
        }

        private bool HandleNetwork(string network)
        {
            lock (_stateLock)
            {
                _hasNetwork = network != ZigbeeModuleFields.NoNetwork;
                _mustReadAll = true;
                ForgetGroups();
            }

            Report(_hasNetwork ? LogLevel.Information : LogLevel.Warning, "Module Zigbee connecté, " + (_hasNetwork ? "réseau " + network : "aucun réseau") + ".");
            _wake.Set();
            return true;
        }

        private bool TryHandleState(string[] fields)
        {
            if (!ZigbeeModuleFields.TryReadAddress(fields[1], out DeviceId? id)
                || !ZigbeeModuleFields.TryReadState(fields[2], fields[3], out DeviceState? state))
            {
                return false;
            }

            KeepState(id!, state!);
            StateChanged?.Invoke(this, new DeviceStateChangedEventArgs(id!, state!));
            return true;
        }

        /// <summary>One line per device, then "-" with their number.</summary>
        private bool TryHandleFound(string[] fields)
        {
            if (fields[1] == "-")
            {
                if (!ZigbeeModuleFields.TryReadNumber(fields[2], out int count))
                {
                    return false;
                }

                _scan?.End(count);
                return true;
            }

            if (!ZigbeeModuleFields.TryReadAddress(fields[1], out DeviceId? id))
            {
                return false;
            }

            _scan?.Add(id!, fields[2]);
            return true;
        }

        private bool TryHandleReady(string[] fields)
        {
            if (!ZigbeeModuleFields.TryReadRequestNumber(fields[1], out int number) || !ZigbeeModuleFields.IsNetwork(fields[3]))
            {
                return false;
            }

            bool isSupported = fields[2] == ProtocolVersion;

            lock (_stateLock)
            {
                int slot = FindPending(number);

                if (slot < 0 || _pending[slot]!.ReplyType != "READY")
                {
                    return true;
                }

                _hasNetwork = fields[3] != ZigbeeModuleFields.NoNetwork;
                _isReady = isSupported;
                _pending[slot]!.HasReply = true;
                EndPending(slot);
            }

            Report(isSupported && _hasNetwork ? LogLevel.Information : LogLevel.Warning, isSupported
                ? "Module Zigbee connecté, " + (_hasNetwork ? "réseau " + fields[3] : "aucun réseau") + "."
                : "Module Zigbee : protocole " + fields[2] + " non pris en charge, attendu " + ProtocolVersion + ".");
            return true;
        }

        private bool TryHandleReply(string[] fields, DeviceState? state)
        {
            if (!ZigbeeModuleFields.TryReadRequestNumber(fields[1], out int number))
            {
                return false;
            }

            DeviceId? id;

            lock (_stateLock)
            {
                // The answer to a request that is no longer waiting for it.
                int slot = FindPending(number);

                if (slot < 0)
                {
                    return true;
                }

                ZigbeeModuleRequest request = _pending[slot]!;
                bool isRefused = fields[0] == "ERR";

                if (!isRefused && request.ReplyType != fields[0])
                {
                    return false;
                }

                id = request.DeviceId;

                if (state != null && id != null)
                {
                    KeepState(id, state);
                }

                // A refusal with a Zigbee status comes from the motor, without one from the module. Nobody confirms an
                // order for a group.
                if (id != null && (!isRefused || fields.Length == 4))
                {
                    ForgetUnreachable();
                }

                request.IsRefused = isRefused;
                request.Error = isRefused ? ZigbeeModuleFields.ReadError(fields) : ErrorCode.Unexpected;
                request.HasReply = true;
                EndPending(slot);
            }

            // Signalled by this thread, so that states always come in the order the module sent them.
            if (state != null && id != null)
            {
                StateChanged?.Invoke(this, new DeviceStateChangedEventArgs(id, state));
            }

            return true;
        }

        private void KeepState(DeviceId id, DeviceState state)
        {
            lock (_stateLock)
            {
                ForgetUnreachable();
                int index = _index.Find(id);

                if (index >= 0)
                {
                    _lastStates[index] = state;
                }
            }
        }

        /// <summary>Builds the text only when it is shown: it happens for every message.</summary>
        private void ShowDetail(string direction, string content)
        {
            if (_display.ShowsDetails)
            {
                _display.ShowMessage(LogLevel.Debug, nameof(UartDeviceBus), direction + content);
            }
        }

        /// <summary>Says something once, not at every try.</summary>
        private void Report(LogLevel level, string message)
        {
            lock (_stateLock)
            {
                if (message == _lastReport)
                {
                    return;
                }

                _lastReport = message;
            }

            _display.ShowMessage(level, nameof(UartDeviceBus), message);
        }
    }
}
